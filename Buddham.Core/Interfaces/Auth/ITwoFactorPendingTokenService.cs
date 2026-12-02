using Buddham.Core.Entities.Auth;

namespace Buddham.Core.Interfaces.Auth;

/// <summary>
/// 비밀번호 검증 직후 2단계 입력 단계로 넘길 때 쓰는 단기(5분) 토큰.
/// JWT 가 아니므로 액세스 토큰으로 오용될 수 없다.
/// </summary>
public interface ITwoFactorPendingTokenService
{
    string Create(ApplicationUser user);
    bool TryParse(string token, out Guid userId, out string securityStamp);
}
