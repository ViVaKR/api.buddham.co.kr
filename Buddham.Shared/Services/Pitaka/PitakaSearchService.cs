using System.Globalization;
using Buddham.Core.Common;
using Buddham.Core.Common.Results;
using Buddham.Core.Interfaces.Common;
using Buddham.Shared.Constants;
using Buddham.Shared.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Buddham.Shared.Services.Pitaka;

/// <summary>의미(벡터) + 단어 검색을 순위 결합(RRF). 임베딩이 실패하면 오류를 돌려준다.</summary>
public class PitakaSearchService(PitakaDbContext db, IEmbeddingService embedding)
{
    private const string Sql = """
        WITH semantic AS (
            SELECT segment_id, row_number() OVER (ORDER BY distance) AS rank
            FROM (
                SELECT segment_id, embedding <=> @embedding::vector AS distance
                FROM pitaka.segment_texts
                WHERE deleted_at IS NULL AND embedding IS NOT NULL
                ORDER BY embedding <=> @embedding::vector
                LIMIT 50
            ) s
        ),
        lexical AS (
            SELECT segment_id, row_number() OVER (ORDER BY score DESC, segment_id) AS rank
            FROM (
                SELECT segment_id, word_similarity(@query, content) AS score
                FROM pitaka.segment_texts
                WHERE deleted_at IS NULL AND content ILIKE @pattern
                ORDER BY score DESC, segment_id
                LIMIT 50
            ) l
        ),
        -- 한 구절의 여러 판본이 걸려도 방식별 최고 순위 하나만 반영
        ranked AS (
            SELECT segment_id, MIN(rank) AS rank FROM semantic GROUP BY segment_id
            UNION ALL
            SELECT segment_id, MIN(rank) AS rank FROM lexical GROUP BY segment_id
        ),
        fused AS (
            SELECT segment_id, SUM(1.0 / (60 + rank)) AS score
            FROM ranked
            GROUP BY segment_id
        )
        SELECT f.segment_id, c.title AS scripture_title, f.score::double precision AS score
        FROM fused f
        JOIN pitaka.segments   s ON s.id = f.segment_id   AND s.deleted_at IS NULL
        JOIN pitaka.scriptures c ON c.id = s.scripture_id AND c.deleted_at IS NULL
        ORDER BY f.score DESC, f.segment_id
        LIMIT @limit
        """;

    public async Task<Result> SearchAsync(string? keyword, int take, CancellationToken ct)
    {
        var query = keyword?.Trim();
        if (string.IsNullOrEmpty(query) || query.Length > AppInfrastructure.MaxKeywordLength)
            return Result.Failure(RsCode.BadRequest, "검색어를 확인하세요.");

        var (vector, failure) = await embedding.GenerateAsync(query, ct);
        if (vector is null)
            return failure ?? Result.Failure(RsCode.Error, "검색 서비스를 사용할 수 없습니다.");

        var literal = "[" + string.Join(',', vector.Select(v => v.ToString(CultureInfo.InvariantCulture))) + "]";
        var escaped = query.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

        var rows = await db.Database.SqlQueryRaw<SearchRow>(Sql,
                new NpgsqlParameter("embedding", literal),
                new NpgsqlParameter("pattern", $"%{escaped}%"),
                new NpgsqlParameter("query", query),
                new NpgsqlParameter("limit", Math.Clamp(take, 1, 50)))
            .ToListAsync(ct);

        var ids = rows.Select(r => r.SegmentId).ToList();
        var segments = await SegmentService.Project(db.Segments.AsNoTracking().Where(s => ids.Contains(s.Id)))
            .ToDictionaryAsync(s => s.Id, ct);

        var hits = rows.Where(r => segments.ContainsKey(r.SegmentId))
            .Select(r => new SearchHit(r.ScriptureTitle, r.Score, segments[r.SegmentId]))
            .ToList();

        return Result<List<SearchHit>>.Success(hits, null, "OK");
    }
}
