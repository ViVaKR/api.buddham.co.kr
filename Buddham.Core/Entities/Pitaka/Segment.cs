using Buddham.Core.Common.Primitives;
using Buddham.Core.Interfaces.Common;

namespace Buddham.Core.Entities.Pitaka;

/// <summary>판본끼리 맞추는 대응 단위. ID는 순서와 무관한 영구 번호</summary>
public class Segment : EntityBase, IOwnedEntity
{
    public long ScriptureId { get; set; }
    public long? SectionId { get; set; }
    public int SortOrder { get; set; }              // 경전 전체 기준, 1000 간격
    public Guid UserId { get; set; }

    public virtual Scripture Scripture { get; set; } = null!;
    public virtual Section? Section { get; set; }
    public virtual ICollection<SegmentText> Texts { get; set; } = [];
}
