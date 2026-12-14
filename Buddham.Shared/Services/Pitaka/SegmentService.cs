using Buddham.Core.Common;
using Buddham.Core.Common.Results;
using Buddham.Core.Entities.Pitaka;
using Buddham.Core.Interfaces.Cache;
using Buddham.Core.Interfaces.Common;
using Buddham.Shared.Data;
using Buddham.Shared.Extensions.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Buddham.Shared.Services.Pitaka;

/// <summary>구절 + 판본별 글. SaveChanges 한 번 = 트랜잭션 하나. 임베딩은 만들지 않는다.</summary>
public class SegmentService(
    PitakaDbContext db,
    IEntityCacheFactory cacheFactory,
    ICurrentUserService current,
    IHttpContextAccessor accessor,
    ILogger<SegmentService> logger)
{
    private const int Gap = 1000;
    private const int MaxSegmentChars = 4000;
    private readonly IEntityCache _cache = cacheFactory.Create(PitakaPolicy.Cache);

    internal static IQueryable<SegmentView> Project(IQueryable<Segment> query) =>
        query.Select(s => new SegmentView(
            s.Id,
            s.ScriptureId,
            s.SectionId,
            s.SortOrder,
            s.Texts.OrderBy(t => t.EditionId)
                .Select(t => new TextView(
                    t.Id,
                    t.EditionId,
                    t.Content,
                    t.IsAiDraft,
                    t.Revision)).ToList()));

    public async Task<Result> GetPageAsync(
        long scriptureId,
        int? afterSortOrder,
        long? afterId,
        int take,
        CancellationToken ct)
    {
        take = Math.Clamp(take, 1, 100);
        var order = afterSortOrder ?? int.MinValue;
        var id = afterId ?? 0;

        var page = await _cache.GetOrCreateAsync(

            _cache.Key("segments", scriptureId, order, id, take),

            async token =>
            {
                var items = await Project(db.Segments.AsNoTracking()
                        .Where(s => s.ScriptureId == scriptureId && s.Scripture.DeletedAt == null)
                        .Where(s => s.SortOrder > order || (s.SortOrder == order && s.Id > id))
                        .OrderBy(s => s.SortOrder).ThenBy(s => s.Id)
                        .Take(take + 1)).ToListAsync(token);

                var hasMore = items.Count > take;
                if (hasMore) items.RemoveAt(take);
                var last = hasMore ? items[^1] : null;
                return new SegmentPage(items, last?.SortOrder, last?.Id);
            }, ct);

        return Result<SegmentPage>.Success(page, null, "OK");
    }

    /// <summary>편찬실용. Revision 이 낡으면 안 되므로 캐시하지 않는다.</summary>
    public async Task<Result> GetForEditAsync(long id, CancellationToken ct)
    {
        var item = await Project(db.Segments.AsNoTracking().Where(s => s.Id == id)).FirstOrDefaultAsync(ct);
        return item is null ? Result.NotFound() : Result<SegmentView>.Success(item, null, "OK");
    }

    public async Task<Result> CreateAsync(long scriptureId, SegmentRequest request, CancellationToken ct)
    {
        if (current.UserId is not { } userId) return Result.Failure(RsCode.Unauthorized, "로그인이 필요합니다.");
        if (!await db.Scriptures.AnyAsync(x => x.Id == scriptureId, ct)) return Result.NotFound();
        if (await ValidateAsync(scriptureId, request, ct) is { } invalid) return invalid;

        var sortOrder = await NextSortOrderAsync(scriptureId, request.AfterSegmentId, ct);
        if (sortOrder is null) return Bad("끼워 넣을 위치의 구절이 없습니다.");

        var now = DateTime.UtcNow;
        var segment = new Segment
        {
            ScriptureId = scriptureId,
            SectionId = request.SectionId,
            SortOrder = sortOrder.Value,
            UserId = userId,
            CreatedAt = now
        };
        foreach (var text in request.Texts)
        {
            segment.Texts.Add(NewText(text, userId, now));
        }

        db.Segments.Add(segment);

        return await SaveAsync(ct) ?? Result<long>.Created(segment.Id);
    }

    /// <summary>요청에 없는 판본의 글은 건드리지 않는다.</summary>
    public async Task<Result> UpdateAsync(long id, SegmentRequest request, CancellationToken ct)
    {
        if (current.UserId is not { } userId)
            return Result.Failure(RsCode.Unauthorized, "로그인이 필요합니다.");

        var segment = await db.Segments.Include(x => x.Texts).FirstOrDefaultAsync(x => x.Id == id, ct);

        if (segment is null)
            return Result.NotFound();

        if (await ValidateAsync(segment.ScriptureId, request, ct) is { } invalid)
            return invalid;

        var now = DateTime.UtcNow;

        var sectionChanged = segment.SectionId != request.SectionId;

        if (sectionChanged)
        {
            segment.SectionId = request.SectionId;
            segment.UpdatedAt = now;
            foreach (var text in segment.Texts) text.Embedding = null;
        }

        foreach (var input in request.Texts)
        {
            var text = segment.Texts.FirstOrDefault(x => x.EditionId == input.EditionId);
            if (text is null)
            {
                if (input.Revision is not null) return Stale();
                segment.Texts.Add(NewText(input, userId, now));
                continue;
            }

            if (input.Revision != text.Revision) return Stale();
            if (text.Content == input.Content && text.IsAiDraft == input.IsAiDraft) continue;

            if (text.Content != input.Content)
            {
                db.TextRevisions.Add(new TextRevision
                {
                    SegmentTextId = text.Id,
                    Content = text.Content,     // 수정 전 본문
                    UserId = userId,            // 수정한 사람
                    CreatedAt = now
                });
                text.Content = input.Content;
                text.Embedding = null;
                text.EmbeddingModel = null;
                text.EmbeddingHash = null;
            }

            text.IsAiDraft = input.IsAiDraft;
            text.Revision++;
            text.UpdatedAt = now;
        }

        return await SaveAsync(ct) ?? Result.Updated();
    }

    private const int MaxBulkLines = 500;

    /// <summary>모양 A: 한 판본의 줄들로 새 구절을 한꺼번에 만든다. 한 트랜잭션.</summary>
    public async Task<Result> BulkCreateAsync(long scriptureId, BulkCreateRequest request, CancellationToken ct)
    {
        if (current.UserId is not { } userId) return Result.Failure(RsCode.Unauthorized, "로그인이 필요합니다.");
        if (!await db.Scriptures.AnyAsync(x => x.Id == scriptureId, ct)) return Result.NotFound();
        if (await ValidateBulkAsync(scriptureId, request.EditionId, request.SectionId, request.Lines, ct) is { } invalid)
            return invalid;

        var orders = await AllocateSortOrdersAsync(scriptureId, request.AfterSegmentId, request.Lines.Count, ct);
        if (orders is null) return Bad("끼워 넣을 위치의 구절이 없습니다.");

        var now = DateTime.UtcNow;
        var created = new List<Segment>(request.Lines.Count);
        for (var i = 0; i < request.Lines.Count; i++)
        {
            var segment = new Segment
            {
                ScriptureId = scriptureId,
                SectionId = request.SectionId,
                SortOrder = orders[i],
                UserId = userId,
                CreatedAt = now
            };
            segment.Texts.Add(NewText(
                new SegmentTextRequest(request.EditionId, request.Lines[i], request.IsAiDraft, null), userId, now));
            created.Add(segment);
        }

        db.Segments.AddRange(created);
        return await SaveAsync(ct)
            ?? Result<BulkResult>.Created(new BulkResult(created.Count, created.Select(s => s.Id).ToList()));
    }

    /// <summary>모양 B: 이 판본의 글이 없는 구절을 순서대로 채운다. 줄 수와 빈 칸 수가 다르면 하나도 저장하지 않는다.</summary>
    public async Task<Result> BulkFillAsync(long scriptureId, BulkFillRequest request, CancellationToken ct)
    {
        if (current.UserId is not { } userId) return Result.Failure(RsCode.Unauthorized, "로그인이 필요합니다.");
        if (!await db.Scriptures.AnyAsync(x => x.Id == scriptureId, ct)) return Result.NotFound();
        if (await ValidateBulkAsync(scriptureId, request.EditionId, request.SectionId, request.Lines, ct) is { } invalid)
            return invalid;

        var query = db.Segments.Where(s => s.ScriptureId == scriptureId);
        if (request.SectionId is { } sectionId) query = query.Where(s => s.SectionId == sectionId);

        var targets = await query
            .Where(s => !s.Texts.Any(t => t.EditionId == request.EditionId))
            .OrderBy(s => s.SortOrder).ThenBy(s => s.Id)
            .ToListAsync(ct);

        if (targets.Count != request.Lines.Count)
            return Bad($"붙여넣은 줄은 {request.Lines.Count}개인데, 채울 빈 구절은 {targets.Count}개입니다. 개수를 맞춰 주세요.");

        var now = DateTime.UtcNow;
        for (var i = 0; i < targets.Count; i++)
            targets[i].Texts.Add(NewText(
                new SegmentTextRequest(request.EditionId, request.Lines[i], request.IsAiDraft, null), userId, now));

        return await SaveAsync(ct) ?? Result<BulkResult>.Created(
            new BulkResult(targets.Count, targets.Select(s => s.Id).ToList()));
    }

    private async Task<Result?> ValidateBulkAsync(
        long scriptureId, long editionId, long? sectionId, List<string>? lines, CancellationToken ct)
    {
        if (lines is not { Count: > 0 }) return Bad("붙여넣은 내용이 없습니다.");
        if (lines.Count > MaxBulkLines) return Bad($"한 번에 {MaxBulkLines}줄까지 넣을 수 있습니다.");
        var bad = lines.FindIndex(l => string.IsNullOrWhiteSpace(l) || l.Length > MaxSegmentChars);
        if (bad >= 0) return Bad($"{bad + 1}번째 줄이 비었거나 {MaxSegmentChars}자를 넘습니다.");

        if (!await db.Editions.AnyAsync(e => e.Id == editionId && e.ScriptureId == scriptureId, ct))
            return Bad("이 경전에 속하지 않는 판본입니다.");
        if (sectionId is { } sid && !await db.Sections.AnyAsync(s => s.Id == sid && s.ScriptureId == scriptureId, ct))
            return Bad("이 경전에 속하지 않는 품입니다.");
        return null;
    }

    /// <summary>끼워 넣을 구절 N개의 SortOrder. 틈이 모자라면 전체를 1000 간격으로 다시 매긴다.</summary>
    private async Task<List<int>?> AllocateSortOrdersAsync(long scriptureId, long? afterId, int count, CancellationToken ct)
    {
        var all = await db.Segments.Where(s => s.ScriptureId == scriptureId)
            .OrderBy(s => s.SortOrder).ThenBy(s => s.Id).ToListAsync(ct);

        var index = afterId is null ? all.Count - 1 : all.FindIndex(s => s.Id == afterId);
        if (afterId is not null && index < 0) return null;

        if (index == all.Count - 1)
        {
            var start = all.Count == 0 ? 0 : all[index].SortOrder;
            return Enumerable.Range(1, count).Select(i => start + i * Gap).ToList();
        }

        if (all[index + 1].SortOrder - (index < 0 ? 0 : all[index].SortOrder) <= count)
            for (var i = 0; i < all.Count; i++)
                all[i].SortOrder = (i + 1) * Gap * (count + 1);   // 앞뒤 모두 넉넉하게

        var lo = index < 0 ? 0 : all[index].SortOrder;
        var step = (all[index + 1].SortOrder - lo) / (count + 1);
        return Enumerable.Range(1, count).Select(i => lo + i * step).ToList();
    }

    public async Task<Result> DeleteAsync(long id, CancellationToken ct)
    {
        var segment = await db.Segments.Include(x => x.Texts).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (segment is null) return Result.NotFound();
        if (!PitakaPolicy.CanDelete(accessor, current, segment.UserId)) return Result.Forbidden();

        var now = DateTime.UtcNow;
        segment.DeletedAt = now;
        foreach (var text in segment.Texts) text.DeletedAt = now;

        return await SaveAsync(ct) ?? Result.Success();
    }

    private async Task<Result?> ValidateAsync(long scriptureId, SegmentRequest request, CancellationToken ct)
    {
        if (request.Texts is not { Count: > 0 } ||
            request.Texts.Any(t => string.IsNullOrWhiteSpace(t.Content) || t.Content.Length > MaxSegmentChars))
            return Bad($"본문은 비울 수 없고 {MaxSegmentChars}자 이하여야 합니다.");

        var ids = request.Texts.Select(t => t.EditionId).Distinct().ToList();
        if (ids.Count != request.Texts.Count) return Bad("같은 판본이 두 번 들어 있습니다.");
        if (await db.Editions.CountAsync(e => e.ScriptureId == scriptureId && ids.Contains(e.Id), ct) != ids.Count)
            return Bad("이 경전에 속하지 않는 판본이 있습니다.");
        if (request.SectionId is { } sectionId &&
            !await db.Sections.AnyAsync(s => s.Id == sectionId && s.ScriptureId == scriptureId, ct))
            return Bad("이 경전에 속하지 않는 품입니다.");

        return null;
    }

    private async Task<int?> NextSortOrderAsync(long scriptureId, long? afterId, CancellationToken ct)
    {
        var query = db.Segments.Where(s => s.ScriptureId == scriptureId);
        if (afterId is null)
            return (await query.MaxAsync(s => (int?)s.SortOrder, ct) ?? 0) + Gap;

        var all = await query.OrderBy(s => s.SortOrder).ThenBy(s => s.Id).ToListAsync(ct);
        var index = all.FindIndex(s => s.Id == afterId);
        if (index < 0) return null;
        if (index == all.Count - 1) return all[index].SortOrder + Gap;

        // 틈이 없으면 번호를 다시 매긴다 (ID 는 그대로)
        if (all[index + 1].SortOrder - all[index].SortOrder < 2)
        {
            for (var i = 0; i < all.Count; i++)
            {
                all[i].SortOrder = (i + 1) * Gap;
            }
        }

        return all[index].SortOrder + (all[index + 1].SortOrder - all[index].SortOrder) / 2;
    }

    private static SegmentText NewText(SegmentTextRequest input, Guid userId, DateTime now) => new()
    {
        EditionId = input.EditionId,
        Content = input.Content,        // Trim·정규화 없이 그대로
        IsAiDraft = input.IsAiDraft,
        UserId = userId,
        CreatedAt = now
    };

    private async Task<Result?> SaveAsync(CancellationToken ct)
    {
        if (await db.TrySaveChangeAsync(logger, "구절", ct) is { } failure) return failure;
        await _cache.InvalidateAsync();
        return null;
    }

    private static Result Bad(string message) => Result.Failure(RsCode.BadRequest, message);
    private static Result Stale() => Result.Conflict("그 사이 다른 분이 수정했습니다. 다시 불러와 주세요.");
}
