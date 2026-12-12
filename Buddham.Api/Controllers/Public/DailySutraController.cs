using Buddham.Core.Common.Queries;
using Buddham.Core.Common.Results;
using Buddham.Core.Interfaces.Public;
using Buddham.Core.Schemas;
using Buddham.Shared.Extensions;
using Buddham.Shared.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Buddham.Api.Controllers.Public;

[ApiController]
[Route("[controller]")]
public class DailySutraController(IDailySutraService dailySutraService) : BaseController
{

    /// <summary>
    /// GET LIST ALL (상한: MaxPageSize)
    /// --> DailySutra/GetListALL
    /// </summary>
    [AllowAnonymous]
    [HttpGet("GetListALL")]
    public async Task<ActionResult<Result<IEnumerable<DailySutraSchema.Response>>>> GetAllAsync(CancellationToken ct)
    {
        var result = await dailySutraService.GetAsync(ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// GET Semantic List
    /// --> DailySutra/GetSemanticList
    [AllowAnonymous]
    [HttpGet("GetSemanticList")]
    public async Task<ActionResult<CursorPagedResult<DailySutraSchema.Response>>> GetSemanticList(
        [FromQuery] SemanticSearchQuery query,
        CancellationToken ct
    )
    {
        var result = await dailySutraService.GetSemanticListAsync(query, ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// GET Offset Paged List
    /// --> DailySutra/GetOffsetList
    /// </summary>
    [AllowAnonymous]
    [HttpGet("GetOffsetList")]
    public async Task<ActionResult<OffsetPagedResult<DailySutraSchema.Response>>> GetOffsetList(
        [FromQuery] OffsetPagedQuery query,
        CancellationToken ct
    )
    {
        var result = await dailySutraService.GetOffsetListAsync(query, ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// READ
    /// --> DailySutra/Read/{id}
    /// </summary>
    [AllowAnonymous]
    [HttpGet("Read/{id:long}")]
    public async Task<ActionResult<Result<DailySutraSchema.Response>>> ReadAsync(
        long id,
        CancellationToken ct
    )
    {
        var result = await dailySutraService.GetByIdAsync(id, ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// POST, CREATE
    /// --> DailySutra/Create
    /// </summary>
    [Authorize(Roles = "Admin, Monk, Editor")]
    [HttpPost("Create")]
    public async Task<ActionResult<Result>> CreateAsync(
        [FromBody] DailySutraSchema.Request request,
        CancellationToken ct
    )
    {
        var result = await dailySutraService.CreateAsync(request, ct);
        return result.ToActionResult(this);
    }


    /// <summary>
    /// PUT, UPDATE
    /// --> DailSutra/Update/{id}
    /// </summary>
    [Authorize(Roles = "Admin, Monk, Editor")]
    [HttpPut("Update/{id:long}")]
    public async Task<ActionResult<Result>> UpdateAsync(
        long id,
        [FromBody] DailySutraSchema.Request request,
        CancellationToken ct
    )
    {
        var result = await dailySutraService.UpdateAsync(id, request, ct);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// DELETE (소프트 삭제)
    /// --> DailyStura/Delete/{id}
    /// </summary>
    [Authorize(Roles = "Admin, Monk, Editor")]
    [HttpDelete("Delete/{id:long}")]
    public async Task<ActionResult<Result>> DeleteAsync(
        long id,
        CancellationToken ct
    )
    {
        var result = await dailySutraService.DeleteAsync(id, ct);
        return result.ToActionResult(this);
    }
}
