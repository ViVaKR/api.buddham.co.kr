using System.Linq.Expressions;
using Buddham.Core.Common.Options;
using Buddham.Core.Common.Queries;
using Buddham.Core.Common.Results;
using Buddham.Core.Entities.Public;
using Buddham.Core.Interfaces;
using Buddham.Core.Interfaces.Common;
using Buddham.Core.Interfaces.Public;
using Buddham.Core.Schemas;
using Buddham.Shared.Caching;
using Buddham.Shared.Constants;
using Buddham.Shared.Data;
using Buddham.Shared.Extensions.Public;
using Buddham.Shared.Services.Crud;

namespace Buddham.Shared.Services.Public;

public class DailySutraService(
    PublicDbContext context,
    CrudDependencies deps,
    IEmbeddingService embeddingService
) : EmbeddingCrudService<DailySutra, DailySutraSchema.Request, DailySutraSchema.Response>(
        context,
        deps,
        embeddingService,
        DailySutraCacheOptions), IDailySutraService
{
    protected override IQueryable<DailySutraSchema.Response> Project(IQueryable<DailySutra> query)
        => query.AsSummary();

    protected override DailySutra ToEntity(DailySutraSchema.Request request, Guid userId, DateTime now)
        => request.ToEntity(userId, now);

    protected override void ApplyUpdate(DailySutra entity, DailySutraSchema.Request request, DateTime now)
        => entity.ApplyUpdate(request, now);

    protected override string EmbeddingText(DailySutraSchema.Request request)
        => BuildEmbeddingText(request.Title, request.Content);

    protected override string EmbeddingText(DailySutra entity)
        => BuildEmbeddingText(entity.Title, entity.Content);

    protected override SortMap<DailySutra> Sorts => DailySutraSorts;

    protected override IReadOnlyList<Expression<Func<DailySutra, string?>>> SearchFields
        => DailySutraSearchFields;

    protected override Result? Validate(DailySutraSchema.Request request)
        => new Validator()
            .Text("title", request.Title, "제목", AppInfrastructure.MaxTitleLength)
            .Text("content", request.Content, "경전본문", AppInfrastructure.MaxContentLength, trimForLength: false)
            .ToResult();

    private static readonly EntityCacheOptions DailySutraCacheOptions
        = EntityCacheOptionsFactory.For<DailySutra>("매일 경전", version: 1);

    private static readonly SortMap<DailySutra> DailySutraSorts
        = new SortMap<DailySutra>().Add("id", x => x.Id).Add("title", x => x.Title);

    private static readonly Expression<Func<DailySutra, string?>>[] DailySutraSearchFields
        = [x => x.Title, x => x.Content];
}
