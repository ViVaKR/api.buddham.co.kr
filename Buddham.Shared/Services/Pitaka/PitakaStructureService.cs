using Buddham.Core.Common;
using Buddham.Core.Common.Results;
using Buddham.Core.Entities.Pitaka;
using Buddham.Core.Interfaces.Cache;
using Buddham.Core.Interfaces.Common;
using Buddham.Shared.Constants;
using Buddham.Shared.Data;
using Buddham.Shared.Extensions.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Buddham.Shared.Services.Pitaka;

/// <summary>품·장 과 판본. 편찬 자격 검사는 컨트롤러의 [Authorize] 가 맡는다.</summary>
public class PitakaStructureService(
    PitakaDbContext db,
    IEntityCacheFactory cacheFactory,
    ICurrentUserService current,
    IHttpContextAccessor accessor,
    ILogger<PitakaStructureService> logger)
{
    private readonly IEntityCache _cache = cacheFactory.Create(PitakaPolicy.Cache);

    public async Task<Result> GetOutlineAsync(long scriptureId, CancellationToken ct)
    {
        var outline = await _cache.GetOrCreateNullableAsync(

            _cache.Key("outline", scriptureId),

            async token =>
            {
                if (!await db.Scriptures.AnyAsync(x => x.Id == scriptureId, token)) return null;

                var sections = await db.Sections.AsNoTracking()
                    .Where(x => x.ScriptureId == scriptureId)
                    .OrderBy(x => x.SortOrder).ThenBy(x => x.Id)
                    .Select(x => new SectionView(x.Id, x.ParentId, x.Kind, x.Title, x.SortOrder))
                    .ToListAsync(token);

                var editions = await db.Editions.AsNoTracking()
                    .Where(x => x.ScriptureId == scriptureId)
                    .OrderBy(x => x.Kind).ThenBy(x => x.Id)
                    .Select(x => new EditionView(
                        x.Id,
                        x.Language,
                        x.Kind,
                        x.Title,
                        x.Contributor,
                        x.Source,
                        x.License,
                        x.BaseEditionId)).ToListAsync(token);

                return new OutlineView(sections, editions);

            }, ct);

        return outline is null ? Result.NotFound() : Result<OutlineView>.Success(outline, null, "OK");
    }

    // ── 품·장 ────────────────────────────────────────

    /// <param name="id">null 이면 생성</param>
    public async Task<Result> SaveSectionAsync(long scriptureId, long? id, SectionRequest r, CancellationToken ct)
    {
        if (current.UserId is not { } userId) return Result.Failure(RsCode.Unauthorized, "로그인이 필요합니다.");
        if (!Enum.IsDefined(r.Kind) || !ValidTitle(r.Title)) return Bad("구분과 제목을 확인하세요.");
        if (!await db.Scriptures.AnyAsync(x => x.Id == scriptureId, ct)) return Result.NotFound();

        var parents = await db.Sections.Where(x => x.ScriptureId == scriptureId)
            .ToDictionaryAsync(x => x.Id, x => x.ParentId, ct);

        // 상위 품은 같은 경전이어야 하고, 자기 자신이나 하위 품이면 안 된다
        var seen = new HashSet<long>();
        for (var p = r.ParentId; p is { } pid; p = parents[pid])
            if (pid == id || !parents.ContainsKey(pid) || !seen.Add(pid))
                return Bad("상위 품을 확인하세요.");

        Section? entity;
        var titleChanged = false;
        if (id is null)
        {
            entity = new Section
            {
                ScriptureId = scriptureId,
                Title = r.Title.Trim(),
                UserId = userId,
                CreatedAt = DateTime.UtcNow
            };
            db.Sections.Add(entity);
        }
        else
        {
            entity = await db.Sections.FirstOrDefaultAsync(x => x.Id == id && x.ScriptureId == scriptureId, ct);
            if (entity is null) return Result.NotFound();
            titleChanged = entity.Title != r.Title.Trim();
            entity.UpdatedAt = DateTime.UtcNow;
        }

        entity.ParentId = r.ParentId;
        entity.Kind = r.Kind;
        entity.Title = r.Title.Trim();
        entity.SortOrder = r.SortOrder;

        if (await SaveAsync("품", ct) is { } failure) return failure;

        if (titleChanged)
            await db.SegmentTexts.Where(x => x.Segment.SectionId == entity.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Embedding, (float[]?)null), ct);

        return id is null ? Result<long>.Created(entity.Id) : Result.Updated();
    }

    public async Task<Result> DeleteSectionAsync(long id, CancellationToken ct)
    {
        var entity = await db.Sections.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return Result.NotFound();
        if (!PitakaPolicy.CanDelete(accessor, current, entity.UserId)) return Result.Forbidden();
        if (await db.Sections.AnyAsync(x => x.ParentId == id, ct) ||
            await db.Segments.AnyAsync(x => x.SectionId == id, ct))
            return Result.Conflict("하위 품이나 구절이 있어 삭제할 수 없습니다.");

        entity.DeletedAt = DateTime.UtcNow;
        return await SaveAsync("품", ct) ?? Result.Success();
    }

    // ── 판본 ─────────────────────────────────────────

    public async Task<Result> SaveEditionAsync(
        long scriptureId,
        long? id,
        EditionRequest r,
        CancellationToken ct)
    {
        if (current.UserId is not { } userId)
            return Result.Failure(RsCode.Unauthorized, "로그인이 필요합니다.");

        if (!Enum.IsDefined(r.Kind) || !ValidTitle(r.Title) ||
            string.IsNullOrWhiteSpace(r.Language) || r.Language.Length > 35 ||
            r.Contributor?.Length > 300 || r.License?.Length > 300)
            return Bad("언어, 종류, 제목, 길이를 확인하세요.");

        var owner = await PitakaPolicy.OwnerOfAsync(db, scriptureId, ct);
        if (owner is null) return Result.NotFound();

        if (!PitakaPolicy.CanEdit(accessor, current, owner.Value))
            return Result.Forbidden();

        if (r.BaseEditionId is { } baseId &&
            (baseId == id || !await db.Editions.AnyAsync(x => x.Id == baseId && x.ScriptureId == scriptureId, ct)))
            return Bad("저본을 확인하세요.");

        Edition? entity;
        var languageChanged = false;

        if (id is null)
        {
            entity = new Edition
            {
                ScriptureId = scriptureId,
                Language = r.Language,
                Title = r.Title.Trim(),
                UserId = userId,
                CreatedAt = DateTime.UtcNow
            };
            db.Editions.Add(entity);
        }
        else
        {
            entity = await db.Editions.FirstOrDefaultAsync(x => x.Id == id && x.ScriptureId == scriptureId, ct);
            if (entity is null) return Result.NotFound();
            languageChanged = entity.Language != r.Language.Trim();
            entity.UpdatedAt = DateTime.UtcNow;
        }

        entity.Language = r.Language.Trim();
        entity.Kind = r.Kind;
        entity.Title = r.Title.Trim();
        entity.Contributor = r.Contributor;
        entity.Source = r.Source;
        entity.License = r.License;
        entity.BaseEditionId = r.BaseEditionId;

        if (await SaveAsync("판본", ct) is { } failure) return failure;

        if (languageChanged)
            await db.SegmentTexts.Where(x => x.EditionId == entity.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Embedding, (float[]?)null), ct);

        return id is null ? Result<long>.Created(entity.Id) : Result.Updated();
    }

    public async Task<Result> DeleteEditionAsync(long id, CancellationToken ct)
    {
        var entity = await db.Editions.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (entity is null) return Result.NotFound();

        var owner = await PitakaPolicy.OwnerOfAsync(db, entity.ScriptureId, ct);
        if (owner is null || !PitakaPolicy.CanEdit(accessor, current, owner.Value))
            return Result.Forbidden();

        if (await db.SegmentTexts.AnyAsync(x => x.EditionId == id, ct) ||
            await db.Editions.AnyAsync(x => x.BaseEditionId == id, ct))
            return Result.Conflict("이 판본의 글이나 번역본이 있어 삭제할 수 없습니다.");

        entity.DeletedAt = DateTime.UtcNow;
        return await SaveAsync("판본", ct) ?? Result.Success();
    }

    private async Task<Result?> SaveAsync(string name, CancellationToken ct)
    {
        if (await db.TrySaveChangeAsync(logger, name, ct) is { } failure) return failure;
        await _cache.InvalidateAsync();
        return null;
    }

    private static bool ValidTitle(string? title)
        => !string.IsNullOrWhiteSpace(title) && title.Length <= AppInfrastructure.MaxTitleLength;

    private static Result Bad(string message) => Result.Failure(RsCode.BadRequest, message);
}
