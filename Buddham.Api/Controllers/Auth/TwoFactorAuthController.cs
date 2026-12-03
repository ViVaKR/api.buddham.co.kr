using Buddham.Core.Common;
using Buddham.Core.Common.Results;
using Buddham.Core.Entities.Auth;
using Buddham.Core.Interfaces.Auth;
using Buddham.Core.Schemas;
using Buddham.Shared.Extensions;
using Buddham.Shared.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Buddham.Api.Controllers.Auth
{
    [ApiController]
    [Route("[controller]")]
    public class TwoFactorAuthController(
        ITwoFactorService twoFactorService,
        UserManager<ApplicationUser> userManager
    ) : BaseController
    {
        // ── 설정 (로그인 상태) ─────────────────────────────

        [Authorize]
        [HttpPost("Enable2fa")]
        public async Task<ActionResult<Result<TwoFactorSchema.Setup>>> EnableTwoFactor()
        {
            var user = await CurrentUserAsync();
            if (user is null) return Unauthenticated<TwoFactorSchema.Setup>();
            return (await twoFactorService.EnableTwoFactorAsync(user)).ToActionResult(this);
        }

        [Authorize]
        [HttpPost("Verify2fa")]
        public async Task<ActionResult<Result<TwoFactorSchema.VerifyResponse>>> VerifyTwoFactor(
            [FromBody] TwoFactorSchema.Verify dto)
        {
            var user = await CurrentUserAsync();
            if (user is null) return Unauthenticated<TwoFactorSchema.VerifyResponse>();
            return (await twoFactorService.VerifyTwoFactorAsync(dto, user)).ToActionResult(this);
        }

        [Authorize]
        [HttpPost("Disable2fa")]
        public async Task<ActionResult<Result>> DisableTwoFactor(
            [FromBody] TwoFactorSchema.Disable dto
        )
        {
            var user = await CurrentUserAsync();
            if (user is null) return Unauthenticated<AuthSchema.Identity>();
            return (await twoFactorService.DisableTwoFactorAsync(dto, user)).ToActionResult(this);
        }

        // ── 로그인 (비로그인 상태, 대기 토큰으로 사용자 식별) ──

        /// <summary>
        /// 2FA 로그인
        /// </summary>
        [EnableRateLimiting("auth")]
        [AllowAnonymous]
        [HttpPost("Login2fa")]
        public async Task<ActionResult<Result<AuthSchema.Identity>>> LoginWithTwoFactor(
            [FromBody] TwoFactorSchema.Login dto)
            => (await twoFactorService.LoginWithTwoFactorAsync(dto)).ToActionResult(this);

        /// <summary>
        /// 복구코드를 사용한 로그인
        /// </summary>
        [EnableRateLimiting("auth")]
        [AllowAnonymous]
        [HttpPost("LoginRecoveryCode")]
        public async Task<ActionResult<Result<AuthSchema.Identity>>> LoginWithRecoveryCode(
            [FromBody] TwoFactorSchema.RecoveryCodeLogin dto)
            => (await twoFactorService.LoginWithRecoveryCodeAsync(dto)).ToActionResult(this);

        /// <summary>
        /// 기기분실시 재설정
        /// 복구 코드로 기존 인증 앱을 해제하고 로그인
        /// </summary>
        [AllowAnonymous]
        [EnableRateLimiting("auth")]
        [HttpPost("ResetAuthenticator")]
        public async Task<IActionResult> ResetAuthenticator([FromBody] TwoFactorSchema.RecoveryCodeLogin dto)
            => (await twoFactorService.ResetAuthenticatorWithRecoveryCodeAsync(dto)).ToActionResult(this);

        // ── 헬퍼 ───────────────────────────────────────

        private Task<ApplicationUser?> CurrentUserAsync() => userManager.GetUserAsync(User);

        /// <summary>Failure 를 그대로 return 하면 HTTP 200 으로 나가므로, 항상 ToActionResult 를 거친다.</summary>
        private ActionResult Unauthenticated<T>()
            => Result<T>.Failure(RsCode.Unauthorized, "인증되지 않은 요청입니다.").ToActionResult(this);
    }
}
