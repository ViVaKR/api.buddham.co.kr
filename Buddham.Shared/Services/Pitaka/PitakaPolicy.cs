using Buddham.Core.Common.Options;
using Buddham.Core.Entities.Pitaka;
using Buddham.Core.Interfaces.Common;
using Buddham.Shared.Caching;
using Buddham.Shared.Data;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Buddham.Shared.Services.Pitaka;

public class PitakaPolicy
{
    /// <summary>편찬 자격 역할. SeedApplication 의 이름과 같아야 한다.</summary>
    public const string Editors = "Admin,Monk,Editor";

    public static readonly EntityCacheOptions Cache
        = EntityCacheOptionsFactory.For<Scripture>("경전", version: 2);

    public static bool IsEditor(IHttpContextAccessor accessor)
        => accessor.HttpContext?.User is { } user && Editors.Split(',').Any(user.IsInRole);

    /// <summary>
    /// 경전과 그 아래(품·판본·구절·글)를 고치거나 지우는 권한.
    /// 관리자, 또는 그 경전을 등록한 편찬 자격자 본인. 남의 경전은 건드리지 않는다.
    /// </summary>
    public static bool CanEdit(
        IHttpContextAccessor accessor,
        ICurrentUserService current,
        Guid scriptureOwnerId)
        => current.IsAdmin || (IsEditor(accessor) && current.UserId == scriptureOwnerId);

    /// <summary>삭제: 관리자, 또는 아직 편찬 자격이 있는 입력자 본인</summary>
    public static bool CanDelete(IHttpContextAccessor accessor, ICurrentUserService current, Guid ownerId)
        => CanEdit(accessor, current, ownerId);

    /// <summary>경전의 등록자. 경전이 없으면 null</summary>
    public static Task<Guid?> OwnerOfAsync(PitakaDbContext db, long scriptureId, CancellationToken ct)
        => db.Scriptures.Where(x => x.Id == scriptureId).Select(x => (Guid?)x.UserId).FirstOrDefaultAsync(ct);

}
