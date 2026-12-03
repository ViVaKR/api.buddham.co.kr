namespace Buddham.Core.Entities.Pitaka;

/// <summary>수정 전 본문 보관. 추가만 하고 고치지 않음</summary>
public class TextRevision
{
    public long Id { get; set; }
    public long SegmentTextId { get; set; }
    public required string Content { get; set; }
    public Guid UserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public virtual SegmentText SegmentText { get; set; } = null!;
}
