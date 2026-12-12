using Buddham.Core.Common.Primitives;
using Buddham.Core.Interfaces.Common;

namespace Buddham.Core.Entities.Public;

public class DailySutra : EntityBase, IOwnedEntity, IEmbeddable
{
    public required string Title { get; set; }
    public required string Content { get; set; }
    public string? Book { get; set; }
    public int Order { get; set; }
    public Guid UserId { get; set; }
    public float[]? Embedding { get; set; }
    public string? SearchVector { get; set; }
}
