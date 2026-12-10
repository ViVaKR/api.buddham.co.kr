using System.ComponentModel.DataAnnotations.Schema;
using Buddham.Core.EnumTypes;
using Buddham.Core.Interfaces.Common;

namespace Buddham.Shared.Services.Pitaka;

public record ScriptureRequest(Basket Basket, string Title, string? TitleOriginal, string? Attribution);

public record ScriptureResponse(
    long Id, Basket Basket, string Title, string? TitleOriginal, string? Attribution,
    DateTime CreatedAt) : ICursorKeyed;

public record SectionRequest(long? ParentId, SectionKind Kind, string Title, int SortOrder);

public record EditionRequest(
    string Language, EditionKind Kind, string Title,
    string? Contributor, string? Source, string? License, long? BaseEditionId);

public record SectionView(long Id, long? ParentId, SectionKind Kind, string Title, int SortOrder);

public record EditionView(
    long Id, string Language, EditionKind Kind, string Title,
    string? Contributor, string? Source, string? License, long? BaseEditionId);

public record OutlineView(List<SectionView> Sections, List<EditionView> Editions);

/// <param name="Revision">수정할 때 읽어 온 값. 새 글이면 null</param>
public record SegmentTextRequest(long EditionId, string Content, bool IsAiDraft, int? Revision);

/// <param name="AfterSegmentId">새 구절을 넣을 위치(그 구절 뒤). null 이면 맨 끝. 수정 때는 무시</param>
public record SegmentRequest(long? SectionId, long? AfterSegmentId, List<SegmentTextRequest> Texts);

// public record BulkCreateRequest(
//     long EditionId,
//     long? SectionId,
//     long? AfterSegmentId,
//     bool IsAiDraft,
//     List<string> Lines
// );

// public record BulkFillRequest(
//     long EditionId,
//     long? SectionId,
//     bool IsAiDraft,
//     List<string> Lines
// );

/// <summary>붙여넣은 한 판본의 줄들로 새 구절 여러 개를 만든다. 줄 하나 = 구절 하나</summary>
public record BulkCreateRequest(
    long EditionId, long? SectionId, long? AfterSegmentId, bool IsAiDraft, List<string> Lines);

/// <summary>이미 있는 구절 중 이 판본의 글이 없는 칸을 순서대로 채운다</summary>
public record BulkFillRequest(long EditionId, long? SectionId, bool IsAiDraft, List<string> Lines);

public record BulkResult(int Count, List<long> SegmentIds);


public record TextView(long Id, long EditionId, string Content, bool IsAiDraft, int Revision);

public record SegmentView(long Id, long ScriptureId, long? SectionId, int SortOrder, List<TextView> Texts);

/// <summary>다음 쪽은 NextSortOrder, NextId 를 그대로 다시 보낸다</summary>
public record SegmentPage(List<SegmentView> Items, int? NextSortOrder, long? NextId);

public class SearchRow
{
    [Column("segment_id")] public long SegmentId { get; set; }
    [Column("scripture_title")] public string ScriptureTitle { get; set; } = "";
    [Column("score")] public double Score { get; set; }
}

public record SearchHit(string ScriptureTitle, double Score, SegmentView Segment);
