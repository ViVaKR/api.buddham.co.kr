using Buddham.Core.Common.Primitives;
using Buddham.Core.Interfaces.Common;

namespace Buddham.Core.Entities.Pitaka;


/// <summary>실제 글</summary>
public class SegmentText : EntityBase, IOwnedEntity, IEmbeddable
{
    public long SegmentId { get; set; }
    public long EditionId { get; set; }
    public required string Content { get; set; }    // 입력 그대로 보존 (정규화 금지)
    public bool IsAiDraft { get; set; }
    public Guid UserId { get; set; }

    public float[]? Embedding { get; set; }
    public string? EmbeddingModel { get; set; }     // 예: bge-m3
    public string? EmbeddingHash { get; set; }      // 임베딩에 넣은 문자열의 SHA-256
    public string? SearchVector { get; set; }

    public int Revision { get; set; } = 1;          // 본문·AI 표시가 바뀔 때만 증가

    public virtual Segment Segment { get; set; } = null!;
    public virtual Edition Edition { get; set; } = null!;
    public virtual ICollection<TextRevision> Revisions { get; set; } = [];
}
