using Buddham.Core.Interfaces.Common;

namespace Buddham.Core.Schemas;

public static class DailySutraSchema
{
    public record Response : ICursorKeyed
    {
        public long Id { get; set; }
        public required string Title { get; set; }
        public required string Content { get; set; }
        public string? Book { get; set; }
        public int Order { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
        public bool IsDelete { get; set; }
        public Guid UserId { get; set; }
    }

    public record Request
    {
        public long? Id { get; set; }
        public required string Title { get; set; }
        public required string Content { get; set; }
        public string? Book { get; set; }
        public int Order { get; set; }
    }
}
