using System.Security.Cryptography;
using System.Text;
using Buddham.Core.Entities.Auth;
using Buddham.Core.Interfaces.Auth;
using Buddham.Core.Schemas;
using Buddham.Shared.Data;
using Buddham.Shared.Extensions.Auth;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace Buddham.Shared.Services.Auth;

// ──────────────────────────────────────────────────────────────
// 1. 세션 발급 (모든 로그인 경로의 단일 출구)
// ──────────────────────────────────────────────────────────────
public sealed class SessionIssuer(
    UserManager<ApplicationUser> userManager,
    ITokenService tokenService,
    IHttpContextAccessor httpContextAccessor) : ISessionIssuer
{
    private static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(7);

    /// <remarks>
    /// SecurityStamp 를 바꿔야 하는 경우(복구코드 로그인, 2FA 설정 변경)에는
    /// 반드시 이 메서드를 호출하기 "전에" 끝내야 한다. 토큰에 스탬프 클레임이 들어가기 때문.
    /// </remarks>
    public async Task<AuthSchema.Identity> IssueAsync(ApplicationUser user)
    {
        var accessToken = await tokenService.GenerateAccessTokenAsync(user);
        var refreshToken = tokenService.GenerateRefreshToken();

        user.LastLoginAt = DateTime.UtcNow;
        // 클라이언트가 보낸 값이 아니라 서버가 본 접속 IP (K8s Ingress 뒤라면 ForwardedHeaders 설정 필요)
        user.LastLoginIp = httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();
        user.RefreshToken = refreshToken;
        user.RefreshTokenExpiryTime = DateTime.UtcNow.Add(RefreshLifetime);
        await userManager.UpdateAsync(user);

        return user.ToIdentity(
            accessToken,
            refreshToken,
            user.RefreshTokenExpiryTime,
            await userManager.IsEmailConfirmedAsync(user),
            user.TwoFactorEnabled);
    }
}

// ──────────────────────────────────────────────────────────────
// 2. 2단계 대기 토큰 (Data Protection 시간제한 토큰)
//    - 사용자 Id + SecurityStamp 를 암호화해 5분간만 유효
//    - 비밀번호/2FA 설정이 바뀌면 스탬프가 달라져 자동 무효화
//    - 레플리카가 여러 개면 Data Protection 키 링이 공유 저장소여야 함
// ──────────────────────────────────────────────────────────────
public sealed class TwoFactorPendingTokenService(IDataProtectionProvider dataProtectionProvider)
    : ITwoFactorPendingTokenService
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    private readonly ITimeLimitedDataProtector _protector = dataProtectionProvider
        .CreateProtector("Buddham.Auth.TwoFactorPending.v1")
        .ToTimeLimitedDataProtector();

    public string Create(ApplicationUser user)
        => _protector.Protect($"{user.Id:N}|{user.SecurityStamp}", Lifetime);

    public bool TryParse(string token, out Guid userId, out string securityStamp)
    {
        userId = Guid.Empty;
        securityStamp = string.Empty;

        if (string.IsNullOrWhiteSpace(token) || token.Length > 2048)
            return false;

        try
        {
            var parts = _protector.Unprotect(token).Split('|', 2);
            if (parts.Length != 2 || !Guid.TryParseExact(parts[0], "N", out userId))
                return false;

            securityStamp = parts[1];
            return true;
        }
        catch (CryptographicException) // 만료 / 변조 / 다른 목적의 토큰
        {
            return false;
        }
    }
}

// ──────────────────────────────────────────────────────────────
// 3. 신뢰 기기 (랜덤 토큰 + 해시 저장, 사용자당 최대 5대, 30일)
// ──────────────────────────────────────────────────────────────
public sealed class TrustedDeviceService(BuddhamDbContext db) : ITrustedDeviceService
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);
    private const int MaxDevicesPerUser = 5;

    public async Task<string> CreateAsync(Guid userId, string? deviceName)
    {
        var now = DateTime.UtcNow;

        // 만료분 정리
        await db.TrustedDevices
            .Where(d => d.UserId == userId && d.ExpiresAt <= now)
            .ExecuteDeleteAsync();

        // 새 기기 1대를 넣어도 MaxDevicesPerUser 를 넘지 않도록 오래된 것부터 제거
        var temp = await db.TrustedDevices
            .Where(d => d.UserId == userId)
            .OrderByDescending(d => d.CreatedAt).ToListAsync();
        // .Skip(MaxDevicesPerUser - 1);
        IEnumerable<UserTrustedDevice> overflow = temp.Skip(MaxDevicesPerUser - 1);

        if (overflow.Any())
            db.TrustedDevices.RemoveRange(overflow);

        var rawToken = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

        db.TrustedDevices.Add(new UserTrustedDevice
        {
            UserId = userId,
            TokenHash = Hash(rawToken),
            DeviceName = deviceName?.Length > 200 ? deviceName[..200] : deviceName,
            CreatedAt = now,
            ExpiresAt = now.Add(Lifetime)
        });
        await db.SaveChangesAsync();

        return rawToken;
    }

    public async Task<bool> IsTrustedAsync(Guid userId, string? deviceToken)
    {
        if (string.IsNullOrWhiteSpace(deviceToken) || deviceToken.Length is < 20 or > 128)
            return false;

        var hash = Hash(deviceToken);
        var now = DateTime.UtcNow;

        var device = await db.TrustedDevices.FirstOrDefaultAsync(d => d.UserId == userId && d.TokenHash == hash && d.ExpiresAt > now);
        if (device is null)
            return false;

        device.LastUsedAt = now;
        await db.SaveChangesAsync();
        return true;
    }

    public Task RevokeAllAsync(Guid userId)
        => db.TrustedDevices.Where(d => d.UserId == userId).ExecuteDeleteAsync();

    private static string Hash(string token)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
