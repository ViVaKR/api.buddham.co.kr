using Buddham.Core.Entities.Auth;
using Buddham.Core.Schemas;

namespace Buddham.Core.Interfaces.Auth;

/// <summary>
/// 로그인 성공 시 세션(액세스/리프레시 토큰)을 발급하는 단일 경로.
/// 비밀번호 로그인 / TOTP / 복구코드 / 2FA 설정 변경 후 재발급이 모두 이 메서드를 쓴다.
/// </summary>
public interface ISessionIssuer
{
    Task<AuthSchema.Identity> IssueAsync(ApplicationUser user);
}
