namespace Buddham.Core.Schemas;

public static class AuthSchema
{
    public record SignIn(
        string Email,
        string Password,
        string? TrustedDeviceToken = null
    );

    public record SignUp(
        string FullName,
        string Pseudonym,
        string Email,
        string Password
    );

    public record CheckPassword(string Password);

    public record UpdateUser(
        string? FullName,
        string? Pseudonym,
        string? Avatar,
        string? Introduction,
        string? Provider,
        string? TimeZone,
        string? Locale
    );

    public record UpdateUserRoles(
        Guid Id,
        string[] Roles
    );

    public record UpdatePseudonym(string Id, string Pseudonym);

    public record UpdateFullName(string Id, string FullName);

    public record ResetPassword(string Email, string Token, string NewPassword);

    public record CheckPseudonym(string Pseudonym);

    public record CheckEmail(string Email);

    public record UserDetail
    {
        public Guid Id { get; init; } // 1
        public required string FullName { get; init; } // 2
        public required string Pseudonym { get; init; } // 3
        public required string Email { get; init; } // 4
        public bool EmailConfirmed { get; init; } // 5
        public int AccessFailedCount { get; init; } // 6
        public bool TwoFactorEnabled { get; init; } // 7
        public string? Avatar { get; init; } // 8
        public string? Provider { get; init; } // 9
        public DateTime CreatedAt { get; init; } // 10
        public DateTime? UpdatedAt { get; init; } // 11
        public string? TimeZone { get; set; } // 12
        public string? Locale { get; set; } // 13
        public bool IsActive { get; set; } // 14
        public DateTime? LastLoginAt { get; set; } // 15
        public string? LastLoginIP { get; set; } // 16
        public string? Introduction { get; init; } // 17
        public IEnumerable<UserRoleInfo>? Roles { get; init; } // 18
    }

    public record UserRoleInfo
    {
        public string? En { get; init; }
        public string? Ko { get; init; }
    }

    public record ChangePassword(
        string Email,
        string OldPassword,
        string NewPassword
    );

    public record Withdraw(string Password);

    public record DeleteAccountByAdmin(Guid UserId);

    public record TokenRefresh(string AccessToken, string RefreshToken);

    public record Identity
    {
        public Guid? UserId { get; init; }
        public string? Email { get; set; }
        public string? Token { get; init; }
        public string? RefreshToken { get; init; }
        public DateTime? RefreshTokenExpiry { get; init; }
        public bool EmailConfirmed { get; init; }
        public bool ShowEmailWarning { get; init; }
        public bool RequiresTwoFactor { get; init; }
        public bool? HasTwoFactorEnabled { get; init; }
        public string? TwoFactorToken { get; set; } // 2단계 대기 토큰 (RequiresTwoFactor=true 일 때만)
        public string? TrustedDeviceToken { get; set; } // 2FA 성공 + RememberDevice
    }
}
