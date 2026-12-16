using Buddham.Core.Common.Queries;
using Buddham.Shared.Extensions;
using Buddham.Shared.Infrastructure;
using Buddham.Shared.Services.Pitaka;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Buddham.Api.Controllers.Pitaka;

[ApiController]
[Route("[controller]")]
public class PitakaController(
    ScriptureService scriptures,
    PitakaStructureService structure,
    SegmentService segments,
    PitakaSearchService search) : BaseController
{
    // ── 읽기 (모두) ──────────────────────────────

    [AllowAnonymous, HttpGet("GetListALL")]
    public async Task<ActionResult> GetAll(CancellationToken ct) =>
        (await scriptures.GetAsync(ct)).ToActionResult(this);

    [AllowAnonymous, HttpGet("GetCursorPagedList")]
    public async Task<ActionResult> GetCursor([FromQuery] CursorPagedQuery query, CancellationToken ct) =>
        (await scriptures.GetCursorListAsync(query, ct)).ToActionResult(this);

    [AllowAnonymous, HttpGet("Read/{id:long}")]
    public async Task<ActionResult> Read(long id, CancellationToken ct) =>
        (await scriptures.GetByIdAsync(id, ct)).ToActionResult(this);

    [AllowAnonymous, HttpGet("{scriptureId:long}/Outline")]
    public async Task<ActionResult> Outline(long scriptureId, CancellationToken ct) =>
        (await structure.GetOutlineAsync(scriptureId, ct)).ToActionResult(this);

    [AllowAnonymous, HttpGet("{scriptureId:long}/Segments")]
    public async Task<ActionResult> Segments(
        long scriptureId, [FromQuery] int? afterSortOrder, [FromQuery] long? afterId,
        [FromQuery] int take = 30, CancellationToken ct = default) =>
        (await segments.GetPageAsync(scriptureId, afterSortOrder, afterId, take, ct)).ToActionResult(this);

    [AllowAnonymous, HttpGet("Search")]
    public async Task<ActionResult> Search(
        [FromQuery] string? keyword,
        [FromQuery] int take = 20,
        CancellationToken ct = default) =>
        (await search.SearchAsync(keyword, take, ct)).ToActionResult(this);

    // ── 편찬 (자격자) ────────────────────────────

    [Authorize(Roles = PitakaPolicy.Editors), HttpPost("Create")]
    public async Task<ActionResult> Create([FromBody] ScriptureRequest request, CancellationToken ct) =>
        (await scriptures.CreateAsync(request, ct)).ToActionResult(this);

    [Authorize(Roles = PitakaPolicy.Editors), HttpPut("Update/{id:long}")]
    public async Task<ActionResult> Update(long id, [FromBody] ScriptureRequest request, CancellationToken ct) =>
        (await scriptures.UpdateAsync(id, request, ct)).ToActionResult(this);

    [Authorize(Roles = PitakaPolicy.Editors), HttpDelete("Delete/{id:long}")]
    public async Task<ActionResult> Delete(long id, CancellationToken ct) =>
        (await scriptures.DeleteAsync(id, ct)).ToActionResult(this);

    [Authorize(Roles = PitakaPolicy.Editors), HttpPost("{scriptureId:long}/Section")]
    public async Task<ActionResult> CreateSection(
        long scriptureId, [FromBody] SectionRequest request, CancellationToken ct) =>
        (await structure.SaveSectionAsync(scriptureId, null, request, ct)).ToActionResult(this);

    [Authorize(Roles = PitakaPolicy.Editors), HttpPut("{scriptureId:long}/Section/{id:long}")]
    public async Task<ActionResult> UpdateSection(
        long scriptureId, long id, [FromBody] SectionRequest request, CancellationToken ct) =>
        (await structure.SaveSectionAsync(scriptureId, id, request, ct)).ToActionResult(this);

    [Authorize(Roles = PitakaPolicy.Editors), HttpDelete("Section/{id:long}")]
    public async Task<ActionResult> DeleteSection(long id, CancellationToken ct) =>
        (await structure.DeleteSectionAsync(id, ct)).ToActionResult(this);

    [Authorize(Roles = PitakaPolicy.Editors), HttpPost("{scriptureId:long}/Edition")]
    public async Task<ActionResult> CreateEdition(
        long scriptureId, [FromBody] EditionRequest request, CancellationToken ct) =>
        (await structure.SaveEditionAsync(scriptureId, null, request, ct)).ToActionResult(this);

    [Authorize(Roles = PitakaPolicy.Editors), HttpPut("{scriptureId:long}/Edition/{id:long}")]
    public async Task<ActionResult> UpdateEdition(
        long scriptureId, long id, [FromBody] EditionRequest request, CancellationToken ct) =>
        (await structure.SaveEditionAsync(scriptureId, id, request, ct)).ToActionResult(this);

    [Authorize(Roles = PitakaPolicy.Editors), HttpDelete("Edition/{id:long}")]
    public async Task<ActionResult> DeleteEdition(long id, CancellationToken ct) =>
        (await structure.DeleteEditionAsync(id, ct)).ToActionResult(this);

    [Authorize(Roles = PitakaPolicy.Editors), HttpGet("Segment/{id:long}")]
    public async Task<ActionResult> SegmentForEdit(long id, CancellationToken ct) =>
        (await segments.GetForEditAsync(id, ct)).ToActionResult(this);

    [Authorize(Roles = PitakaPolicy.Editors), HttpPost("{scriptureId:long}/Segment")]
    public async Task<ActionResult> CreateSegment(
        long scriptureId, [FromBody] SegmentRequest request, CancellationToken ct) =>
        (await segments.CreateAsync(scriptureId, request, ct)).ToActionResult(this);

    [Authorize(Roles = PitakaPolicy.Editors), HttpPost("{scriptureId:long}/Segments/Bulk")]
    public async Task<ActionResult> BulkCreate(
        long scriptureId, [FromBody] BulkCreateRequest request, CancellationToken ct) =>
        (await segments.BulkCreateAsync(scriptureId, request, ct)).ToActionResult(this);

    [Authorize(Roles = PitakaPolicy.Editors), HttpPut("{scriptureId:long}/Segments/Fill")]
    public async Task<ActionResult> BulkFill(
        long scriptureId, [FromBody] BulkFillRequest request, CancellationToken ct) =>
        (await segments.BulkFillAsync(scriptureId, request, ct)).ToActionResult(this);

    [Authorize(Roles = PitakaPolicy.Editors), HttpPut("Segment/{id:long}")]
    public async Task<ActionResult> UpdateSegment(
    long id, [FromBody] SegmentRequest request, CancellationToken ct) =>
    (await segments.UpdateAsync(id, request, ct)).ToActionResult(this);

    [Authorize(Roles = PitakaPolicy.Editors), HttpDelete("Segment/{id:long}")]
    public async Task<ActionResult> DeleteSegment(long id, CancellationToken ct) =>
        (await segments.DeleteAsync(id, ct)).ToActionResult(this);
}
