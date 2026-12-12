using Buddham.Core.Schemas;

namespace Buddham.Core.Interfaces.Public;

public interface IDailySutraService : IBaseService<long, DailySutraSchema.Request, DailySutraSchema.Response>,
    IDetailQueryableService<long, DailySutraSchema.Response>,
    ICursorQueryable<DailySutraSchema.Response>,
    IOffsetQueryable<DailySutraSchema.Response>,
    ISemanticQueryable<DailySutraSchema.Response>
{
}
