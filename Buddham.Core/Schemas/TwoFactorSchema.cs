namespace Buddham.Core.Schemas;

public static class TwoFactorSchema
{

    /// <summary>2단계 로그인 (인증 앱 6자리 코드)</summary>
    public record Login
    {
        /// <summary>비밀번호 로그인 성공 시 발급된 5분짜리 대기 토큰 (SignIn 응답의 TwoFactorToken)</summary>
        public required string TwoFactorToken { get; init; }
        public required string Code { get; init; }

        /// <summary>이 기기를 30일간 기억</summary>
        public bool RememberDevice { get; init; }

        /// <summary>신뢰 기기 목록에 표시할 이름 (선택)</summary>
        public string? DeviceName { get; init; }
    }

    /// <summary>복구 코드 로그인</summary>
    public record RecoveryCodeLogin
    {
        public required string TwoFactorToken { get; init; }
        public required string RecoveryCode { get; init; }
    }

    public record Setup
    {
        public string? SharedKey { get; set; }
        public string? QrCodeImageUrl { get; set; }
        public string? AuthenticatorUri { get; set; }
    }

    public record Verify
    {
        public required string Code { get; set; }
    }

    public record VerifyResponse
    {
        public List<string> RecoveryCodes { get; set; } = [];
        public string? Message { get; set; }

        /// <summary>
        /// 2FA 활성화로 SecurityStamp 가 바뀌므로, 현재 세션을 이어가도록 재발급한 토큰
        /// </summary>
        public AuthSchema.Identity? Session { get; init; }
    }

    public record Disable
    {
        public required string Password { get; init; }
        public required string Code { get; init; }
    }
}
