using Buddham.Core.Common.Primitives;
using Buddham.Core.EnumTypes;
using Buddham.Core.Interfaces.Common;

namespace Buddham.Core.Entities.Pitaka;


/// <summary>경전 한 편</summary>
public class Scripture : EntityBase, IOwnedEntity
{
    public Basket Basket { get; set; }
    public required string Title { get; set; }
    public string? TitleOriginal { get; set; }
    public string? Attribution { get; set; }   // 전통적 귀속 (예: 불설)
    public Guid UserId { get; set; }

    public virtual ICollection<Section> Sections { get; set; } = [];
    public virtual ICollection<Edition> Editions { get; set; } = [];
    public virtual ICollection<Segment> Segments { get; set; } = [];
}
