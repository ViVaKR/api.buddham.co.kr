using Buddham.Core.Common.Options;
using Buddham.Core.Entities.Pitaka;
using Buddham.Core.Interfaces.Common;
using Buddham.Shared.Caching;
using Microsoft.AspNetCore.Http;

namespace Buddham.Shared.Services.Pitaka;

public class PitakaPolicy
{
    /// <summary>편찬 자격 역할. SeedApplication 의 이름과 같아야 한다.</summary>
    public const string Editors = "Admin,Monk,Editor";

    public static readonly EntityCacheOptions Cache =
        EntityCacheOptionsFactory.For<Scripture>("경전", version: 1);

    public static bool IsEditor(IHttpContextAccessor accessor) =>
        accessor.HttpContext?.User is { } user && Editors.Split(',').Any(user.IsInRole);

    /// <summary>삭제: 관리자, 또는 아직 편찬 자격이 있는 입력자 본인</summary>
    public static bool CanDelete(IHttpContextAccessor accessor, ICurrentUserService current, Guid ownerId) =>
        current.IsAdmin || (IsEditor(accessor) && current.UserId == ownerId);
}
