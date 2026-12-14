using System.Linq.Expressions;
using Buddham.Core.Common.Results;
using Buddham.Core.Entities.Pitaka;
using Buddham.Shared.Constants;
using Buddham.Shared.Data;
using Buddham.Shared.Services.Crud;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace Buddham.Shared.Services.Pitaka;

/// <summary>경전(한 편) CRUD. 목록·상세·캐시는 CrudService 가 처리한다.</summary>
public class ScriptureService(
    PitakaDbContext db,
    CrudDependencies deps,
    IHttpContextAccessor accessor)
    : CrudService<Scripture, ScriptureRequest, ScriptureResponse>(db, deps, PitakaPolicy.Cache)
{
    public override async Task<Result> UpdateAsync(long id, ScriptureRequest request, CancellationToken ct)
    {
        var oldTitle = await db.Scriptures.Where(x => x.Id == id)
            .Select(x => x.Title)
            .FirstOrDefaultAsync(ct);

        var result = await base.UpdateAsync(id, request, ct);

        // 제목은 임베딩 입력에 들어가므로, 바뀌면 다시 만들게 비운다
        if (result.IsSuccess && oldTitle != request.Title.Trim())
        {
            await db.SegmentTexts
                .Where(x => x.Segment.ScriptureId == id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Embedding, (float[]?)null), ct);
        }

        return result;
    }

    public override async Task<Result> DeleteAsync(long id, CancellationToken ct)
    {
        var owner = await db.Scriptures.Where(x => x.Id == id)
            .Select(x => (Guid?)x.UserId).FirstOrDefaultAsync(ct);
        if (owner is null) return Result.NotFound();
        if (!PitakaPolicy.CanDelete(accessor, Deps.CurrentUser, owner.Value)) return Result.Forbidden();

        // 판본·품·구절이 하나라도 남아 있으면 지우지 않는다 (먼저 비우게 한다)
        if (await db.Editions.AnyAsync(x => x.ScriptureId == id && x.DeletedAt == null, ct) ||
            await db.Sections.AnyAsync(x => x.ScriptureId == id && x.DeletedAt == null, ct) ||
            await db.Segments.AnyAsync(x => x.ScriptureId == id && x.DeletedAt == null, ct))
            return Result.Conflict("판본이나 품·구절이 남아 있어 삭제할 수 없습니다. 먼저 정리해 주세요.");

        return await base.DeleteAsync(id, ct);
    }

    protected override IQueryable<ScriptureResponse> Project(IQueryable<Scripture> query)
        => query.Select(x => new ScriptureResponse(
            x.Id,
            x.Basket,
            x.Title,
            x.TitleOriginal,
            x.Attribution,
            x.UserId,
            x.CreatedAt));

    protected override Scripture ToEntity(ScriptureRequest r, Guid userId, DateTime now)
        => new()
        {
            Basket = r.Basket,
            Title = r.Title.Trim(),
            TitleOriginal = r.TitleOriginal,
            Attribution = r.Attribution,
            UserId = userId,
            CreatedAt = now
        };

    protected override void ApplyUpdate(Scripture e, ScriptureRequest r, DateTime now)
    {
        e.Basket = r.Basket;
        e.Title = r.Title.Trim();
        e.TitleOriginal = r.TitleOriginal;
        e.Attribution = r.Attribution;
        e.UpdatedAt = now;
    }

    protected override Result? Validate(ScriptureRequest r) => new Validator()
        .Text("title", r.Title, "제목", AppInfrastructure.MaxTitleLength)
        .EnumDefined("basket", r.Basket, "분류")
        .ToResult();

    // 자기 경전만 고친다 (관리자는 모두)
    protected override bool CanModify(Scripture entity)
        => PitakaPolicy.CanEdit(accessor, Deps.CurrentUser, entity.UserId);

    protected override IReadOnlyList<Expression<Func<Scripture, string?>>> SearchFields
        => [x => x.Title, x => x.TitleOriginal];
}
