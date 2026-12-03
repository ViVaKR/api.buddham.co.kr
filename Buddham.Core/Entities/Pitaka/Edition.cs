using Buddham.Core.Common.Primitives;
using Buddham.Core.EnumTypes;
using Buddham.Core.Interfaces.Common;

namespace Buddham.Core.Entities.Pitaka;

/// <summary>판본 (원전·한역·현대 번역)</summary>
public class Edition : EntityBase, IOwnedEntity
{
    public long ScriptureId { get; set; }
    public required string Language { get; set; }   // BCP 47: sa-Latn, lzh, ko, pi-Latn
    public EditionKind Kind { get; set; }
    public required string Title { get; set; }
    public string? Contributor { get; set; }
    public string? Source { get; set; }
    public string? License { get; set; }
    public long? BaseEditionId { get; set; }        // 번역의 저본
    public Guid UserId { get; set; }

    public virtual Scripture Scripture { get; set; } = null!;
    public virtual Edition? BaseEdition { get; set; }
}
