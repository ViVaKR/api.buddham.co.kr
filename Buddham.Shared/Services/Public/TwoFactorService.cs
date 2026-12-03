using System.Text;
using Buddham.Core.Common;
using Buddham.Core.Common.Results;
using Buddham.Core.Entities.Auth;
using Buddham.Core.Interfaces.Auth;
using Buddham.Core.Schemas;
using Microsoft.AspNetCore.Identity;
using QRCoder;

namespace Buddham.Shared.Services.Public;

public class TwoFactorService(
    UserManager<ApplicationUser> userManager,
    ISessionIssuer sessionIssuer,
    ITwoFactorPendingTokenService pendingTokens,
    ITrustedDeviceService trustedDevices,
    ITokenService tokenService
) : ITwoFactorService
{
    private const string SessionExpired = "인증 세션이 만료되었습니다. 처음부터 다시 로그인해 주세요.";
    private const string LockedOut = "계정이 잠겼습니다. 잠시 후 다시 시도하여 주세요";
    private const string EmailWarning = "이메일인증이 완료되지 않았습니다. 일부기능에 제한이 있을 수 있습니다.";
    private string AuthenticatorProvider => userManager.Options.Tokens.AuthenticatorTokenProvider;

    // ══════════════════════════════════════════
    // 설정 (로그인 상태에서 호출)
    // ══════════════════════════════════════════
    public async Task<Result<TwoFactorSchema.Setup>> EnableTwoFactorAsync(ApplicationUser user)
    {
        // 이미 활성화된 계정에 공유 키를 다시 내려주지 않는다
        if (user.TwoFactorEnabled)
        {
            return Result<TwoFactorSchema.Setup>.Failure(RsCode.Conflict, "이미 2단계 인증이 활성화 되어 있습니다.");
        }

        var key = await userManager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            await userManager.ResetAuthenticatorKeyAsync(user);
            key = await userManager.GetAuthenticatorKeyAsync(user);
        }

        var email = await userManager.GetEmailAsync(user) ?? user.UserName ?? "user";
        var uri = BuildAuthenticatorUri(email, key!);

        var setup = new TwoFactorSchema.Setup
        {
            SharedKey = FormatKey(key!),
            QrCodeImageUrl = $"data:image/png;base64,{GenerateQrCodeBase64(uri)}",
            AuthenticatorUri = uri
        };

        return Result<TwoFactorSchema.Setup>.Success(setup, "QR 코드가 생성되었습니다.");
    }

    public async Task<Result<TwoFactorSchema.VerifyResponse>> VerifyTwoFactorAsync(
        TwoFactorSchema.Verify dto,
        ApplicationUser user)
    {
        // 재호출로 복구 코드가 교체되는 것을 방지
        if (user.TwoFactorEnabled)
            return Result<TwoFactorSchema.VerifyResponse>.Failure(RsCode.Conflict, "이미 2단계 인증이 활성화되어 있습니다.");

        if (await userManager.IsLockedOutAsync(user))
            return Result<TwoFactorSchema.VerifyResponse>.Failure(RsCode.Forbidden, LockedOut);

        var valid = await userManager.VerifyTwoFactorTokenAsync(user,
            AuthenticatorProvider,
            Normalize(dto.Code));

        if (!valid)
        {
            await userManager.AccessFailedAsync(user);
            return Result<TwoFactorSchema.VerifyResponse>.Failure(RsCode.BadRequest, "인증 코드가 올바르지 않습니다.");
        }

        var enabled = await userManager.SetTwoFactorEnabledAsync(user, true);

        if (!enabled.Succeeded)
            return Result<TwoFactorSchema.VerifyResponse>.Failure(RsCode.Error, "2단계 인증 활성화에 실패하였습니다.");

        var recoveryCodes = await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10);
        await userManager.ResetAccessFailedCountAsync(user);

        // SetTwoFactorEnabledAsync 가 SecurityStamp 를 갱신하므로, 기존 토큰은 다음 리프레시에서 거부된다.
        // 현재 세션을 이어가도록 새 세션을 함께 내려준다.
        var session = await sessionIssuer.IssueAsync(user);

        var response = new TwoFactorSchema.VerifyResponse
        {
            RecoveryCodes = recoveryCodes?.OfType<string>().ToList() ?? [],
            Message = "2단계 인증이 활성화되었습니다.",
            Session = session
        };
        return Result<TwoFactorSchema.VerifyResponse>.Success(response, "2단계 인증 설정 완료");
    }

    /// <summary>
    /// 로그인 (비밀번호 단계 통과 후 발급된 대기 토큰 필요)
    /// </summary>
    public async Task<Result<AuthSchema.Identity>> LoginWithTwoFactorAsync(
        TwoFactorSchema.Login dto)
    {
        var (user, failure) = await ResolvePendingUserAsync(dto.TwoFactorToken);
        if (user is null) return failure!;

        var valid = await userManager.VerifyTwoFactorTokenAsync(user,
            AuthenticatorProvider,
            Normalize(dto.Code));

        if (!valid)
        {
            await userManager.AccessFailedAsync(user);
            return Result<AuthSchema.Identity>.Failure(RsCode.BadRequest, "인증 코드가 올바르지 않습니다.");
        }

        await userManager.ResetAccessFailedCountAsync(user);

        var identity = await sessionIssuer.IssueAsync(user);

        if (dto.RememberDevice)
        {
            identity.TrustedDeviceToken = await trustedDevices.CreateAsync(user.Id, dto.DeviceName);

        }

        var message = "로그인에 성공하였습니다.";
        if (!user.EmailConfirmed) message += $"\n{EmailWarning}";
        return Result<AuthSchema.Identity>.Success(identity, message);
    }

    /// <summary>
    /// 복구코드를 사용한 로그인
    /// </summary>
    public async Task<Result<AuthSchema.Identity>> LoginWithRecoveryCodeAsync(
        TwoFactorSchema.RecoveryCodeLogin dto)
    {
        var (user, failure) = await ResolvePendingUserAsync(dto.TwoFactorToken);
        if (user is null) return failure!;

        if (!await TryRedeemRecoveryCodeAsync(user, dto.RecoveryCode))
        {
            await userManager.AccessFailedAsync(user);
            return Result<AuthSchema.Identity>.Failure(RsCode.BadRequest, "복구 코드가 올바르지 않거나 이미 사용되었습니다.");
        }

        await userManager.ResetAccessFailedCountAsync(user);

        // 복구 코드 사용은 기기 분실 상황일 수 있으므로 신뢰 기기와 다른 세션을 모두 폐기한다.
        await trustedDevices.RevokeAllAsync(user.Id);
        await userManager.UpdateSecurityStampAsync(user);

        // ※ 스탬프 갱신 후에 발급해야 새 토큰이 새 스탬프를 담는다
        var identity = await sessionIssuer.IssueAsync(user);

        var remaining = await userManager.CountRecoveryCodesAsync(user);
        var message = remaining > 0
            ? $"복구 코드로 로그인에 성공하였습니다. 남은 복구 코드: {remaining}개"
            : "복구 코드로 로그인에 성공하였습니다. 남은 복구 코드가 없습니다. 2단계 인증을 껐다가 다시 설정하여 새 복구 코드를 발급받아 주세요.";
        if (!user.EmailConfirmed) message += $"\n{EmailWarning}";

        return Result<AuthSchema.Identity>.Success(identity, message);
    }

    /// <summary>
    /// 기기 분실/교체: 복구 코드로 기존 인증 앱을 해제하고 로그인한다.
    /// 대기 토큰이 있어야 하므로 비밀번호 확인을 이미 통과한 요청이다.
    /// </summary>
    public async Task<Result<AuthSchema.Identity>> ResetAuthenticatorWithRecoveryCodeAsync(
        TwoFactorSchema.RecoveryCodeLogin dto
    )
    {
        var (user, failure) = await ResolvePendingUserAsync(dto.TwoFactorToken);
        if (user is null) return failure!;

        if (!await TryRedeemRecoveryCodeAsync(user, dto.RecoveryCode))
        {
            await userManager.AccessFailedAsync(user);
            return Result<AuthSchema.Identity>.Failure(RsCode.BadRequest, "복구 코드가 올바르지 않거나 이미 사용되었습니다.");
        }

        await userManager.ResetAccessFailedCountAsync(user);
        var disabled = await userManager.SetTwoFactorEnabledAsync(user, false);

        if (!disabled.Succeeded)
            return Result<AuthSchema.Identity>.Failure(RsCode.Error, "2단계 인증 해제에 실패 하였습니다.");

        var reset = await userManager.ResetAuthenticatorKeyAsync(user); // 옛 기기의 키 폐기
        if (!reset.Succeeded)
            return Result<AuthSchema.Identity>.Failure(RsCode.Error, "인증 키 초기화에 실패하였습니다.");

        await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 0); // 남은 코드 폐기
        await trustedDevices.RevokeAllAsync(user.Id);

        // 스탬프가 바뀐 뒤에 발급 (다른 세션은 다음 리프레시에서 거부됨)
        var identity = await sessionIssuer.IssueAsync(user);

        return Result<AuthSchema.Identity>.Success(identity, "기존 인증 앱을 해제했습니다. 새 기기를 바로 등록해 주세요.");
    }

    // ══════════════════════════════════════════
    // 비활성화 (재인증: 비밀번호 + 현재 코드)
    // ══════════════════════════════════════════
    public async Task<Result<AuthSchema.Identity>> DisableTwoFactorAsync(
        TwoFactorSchema.Disable dto,
        ApplicationUser user)
    {
        if (!user.TwoFactorEnabled)
            return Result<AuthSchema.Identity>.Failure(RsCode.BadRequest, "2단계 인증이 활성화되어 있지 않습니다.");

        if (await userManager.IsLockedOutAsync(user))
            return Result<AuthSchema.Identity>.Failure(RsCode.Forbidden, LockedOut);

        var passwordOk = await userManager.CheckPasswordAsync(user, dto.Password);
        var codeOk = passwordOk &&
            await userManager.VerifyTwoFactorTokenAsync(user, AuthenticatorProvider,
            Normalize(dto.Code));

        if (!passwordOk || !codeOk)
        {
            await userManager.AccessFailedAsync(user);
            return Result<AuthSchema.Identity>.Failure(
                RsCode.BadRequest,
                "비밀번호 또는 인증 코드가 올바르지 않습니다.");
        }

        await userManager.ResetAccessFailedCountAsync(user);

        var disabled = await userManager.SetTwoFactorEnabledAsync(user, false);

        if (!disabled.Succeeded)
        {
            return Result<AuthSchema.Identity>.Failure(
                RsCode.Error,
                "2단계 인증 비활성화에 실패하였습니다.");
        }

        await userManager.ResetAuthenticatorKeyAsync(user);
        await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 0); // 남은 복구 코드 폐기
        await trustedDevices.RevokeAllAsync(user.Id);

        // 스탬프가 바뀌었으므로 현재 세션을 이어가도록 재발급
        var identity = await sessionIssuer.IssueAsync(user);
        return Result<AuthSchema.Identity>.Success(identity, "2단계 인증이 비활성화되었습니다.");
    }

    // ══════════════════════════════════════════
    // 내부 헬퍼
    // ══════════════════════════════════════════

    /// <summary>
    /// 대기 토큰 검증 + 사용자 상태 확인(활성/탈퇴/2FA/스탬프/잠금).
    /// 두 로그인 경로가 같은 관문을 지나도록 한 곳에 모았다.
    /// </summary>
    private async Task<(ApplicationUser? User, Result<AuthSchema.Identity>? Failure)> ResolvePendingUserAsync(string token)
    {

        if (!pendingTokens.TryParse(token, out var userId, out var stamp))
        {
            return (null, Result<AuthSchema.Identity>.Failure(RsCode.Unauthorized, SessionExpired));
        }

        var user = await userManager.FindByIdAsync(userId.ToString());

        // 탈퇴(IsActive=false / DeletedAt) 계정, 2FA 해제된 계정, 그 사이 스탬프가 바뀐 계정은 모두 동일 메시지
        if (user is not { IsActive: true, DeletedAt: null, TwoFactorEnabled: true } ||
            !string.Equals(user.SecurityStamp, stamp, StringComparison.Ordinal))
        {
            return (null, Result<AuthSchema.Identity>.Failure(RsCode.Unauthorized, SessionExpired));
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return (null, Result<AuthSchema.Identity>.Failure(RsCode.Forbidden, LockedOut));
        }
        return (user, null);
    }

    /// <summary>
    /// 입력 정규화 후 복구 코드 사용. 실패해도 코드는 소모되지 않는다.
    /// Identity 기본 포맷(8자리 소문자 hex)과 입력 대소문자가 달라도 통과하도록 두 번 시도한다.
    /// </summary>
    private async Task<bool> TryRedeemRecoveryCodeAsync(ApplicationUser user, string input)
    {
        var cleaned = new string([.. (input ?? "").Where(c => !char.IsWhiteSpace(c) && c != '-')])
        .ToUpperInvariant();

        if (cleaned.Length != 10) return false;

        var code = $"{cleaned[..5]}-{cleaned[5..]}";
        var result = await userManager.RedeemTwoFactorRecoveryCodeAsync(user, code);
        return result.Succeeded;
    }

    private static string Normalize(string code) => code.Replace(" ", "").Replace("-", "");

    // 인증 앱에 표시되는 이름 (JWT Issuer 와 별개)
    private const string AuthenticatorIssuer = "BUDDHAM";

    private static string BuildAuthenticatorUri(string email, string unformattedKey)
    {
        const string format = "otpauth://totp/{0}:{1}?secret={2}&issuer={0}&digits=6";
        return string.Format(format, Uri.EscapeDataString(AuthenticatorIssuer), Uri.EscapeDataString(email), unformattedKey);
    }

    private static string GenerateQrCodeBase64(string text)
    {
        using var qrGenerator = new QRCodeGenerator();
        using var data = qrGenerator.CreateQrCode(text, QRCodeGenerator.ECCLevel.Q);
        using var qr = new PngByteQRCode(data);
        return Convert.ToBase64String(qr.GetGraphic(20));
    }

    private static string FormatKey(string unformattedKey)
    {
        var result = new StringBuilder();
        int currentPosition = 0;
        while (currentPosition + 4 < unformattedKey.Length)
        {
            result.Append(unformattedKey.AsSpan(currentPosition, 4)).Append(' ');
            currentPosition += 4;
        }

        if (currentPosition < unformattedKey.Length)
            result.Append(unformattedKey.AsSpan(currentPosition));
        return result.ToString().ToLowerInvariant();
    }
}
