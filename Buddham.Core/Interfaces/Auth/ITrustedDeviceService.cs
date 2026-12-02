namespace Buddham.Core.Interfaces.Auth;

/// <summary>서버가 발급한 랜덤 토큰 기반 신뢰 기기 (fingerprint 대체)</summary>
public interface ITrustedDeviceService
{
    /// <returns>평문 토큰 (이 응답에서만 노출, DB 에는 SHA-256 해시만 저장)</returns>
    Task<string> CreateAsync(Guid userId, string? deviceName);

    Task<bool> IsTrustedAsync(Guid userId, string? deviceToken);

    Task RevokeAllAsync(Guid userId);
}
