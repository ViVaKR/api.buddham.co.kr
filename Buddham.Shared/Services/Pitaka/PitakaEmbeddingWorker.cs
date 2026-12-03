using System.Security.Cryptography;
using System.Text;
using Buddham.Core.Interfaces.Common;
using Buddham.Shared.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Buddham.Shared.Services.Pitaka;

/// <summary>
/// 대기열은 DB 자체: embedding 이 빈 한글·한역 글을 채운다.
/// 재시작해도 작업이 남고, 파드가 여럿이면 같은 일을 두 번 할 수 있으나 결과는 같다.
/// </summary>
public class PitakaEmbeddingWorker(
    IServiceScopeFactory scopes,
    IConfiguration config,
    ILogger<PitakaEmbeddingWorker> logger) : BackgroundService
{
    private static readonly string[] Languages = ["ko", "lzh"];
    private long _lastId;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await ProcessBatchAsync(stoppingToken)) continue;
                await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "경전 임베딩 작업 실패");
                try { await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }
    }

    /// <returns>바로 이어서 처리할 것이 있으면 true</returns>
    private async Task<bool> ProcessBatchAsync(CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PitakaDbContext>();
        var embedding = scope.ServiceProvider.GetRequiredService<IEmbeddingService>();
        var model = config["Ollama:Model"] ?? "bge-m3";

        var jobs = await db.SegmentTexts.AsNoTracking()
            .Where(x => x.Id > _lastId && x.Embedding == null && Languages.Contains(x.Edition.Language)
                        && x.Segment.Scripture.DeletedAt == null)
            .OrderBy(x => x.Id)
            .Take(20)
            .Select(x => new
            {
                x.Id,
                x.Revision,
                x.Content,
                Title = x.Segment.Scripture.Title,
                Section = x.Segment.Section!.Title
            })
            .ToListAsync(ct);

        if (jobs.Count == 0)
        {
            _lastId = 0;    // 다음 바퀴에서 실패했던 것을 다시 시도
            return false;
        }

        foreach (var job in jobs)
        {
            _lastId = job.Id;   // 한 건이 실패해도 뒤가 막히지 않게 먼저 전진
            var input = $"{job.Title} > {job.Section}\n{job.Content}";
            var (vector, _) = await embedding.GenerateAsync(input, ct);
            if (vector is null) continue;

            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input)));

            // 그 사이 본문·제목이 바뀌었으면 저장하지 않는다
            await db.SegmentTexts
                .Where(x => x.Id == job.Id && x.Revision == job.Revision
                            && x.Segment.Scripture.Title == job.Title
                            && x.Segment.Section!.Title == job.Section)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.Embedding, vector)
                    .SetProperty(x => x.EmbeddingModel, model)
                    .SetProperty(x => x.EmbeddingHash, hash), ct);
        }

        return true;
    }
}
