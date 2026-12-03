using Buddham.Core.Common.Primitives;
using Buddham.Core.EnumTypes;
using Buddham.Core.Interfaces.Common;

namespace Buddham.Core.Entities.Pitaka;

/// <summary>품·장·분. 깊이 자유</summary>
public class Section : EntityBase, IOwnedEntity
{
    public long ScriptureId { get; set; }
    public long? ParentId { get; set; }
    public SectionKind Kind { get; set; }
    public required string Title { get; set; }
    public int SortOrder { get; set; }
    public Guid UserId { get; set; }

    public virtual Scripture Scripture { get; set; } = null!;
    public virtual Section? Parent { get; set; }
    public virtual ICollection<Section> Children { get; set; } = [];
}
