using System.Reflection;
using Buddham.Core.Entities.Pitaka;
using Buddham.Shared.Configurations;
using Buddham.Shared.Constants;
using Buddham.Shared.Extensions;
using Microsoft.EntityFrameworkCore;

namespace Buddham.Shared.Data;

public class PitakaDbContext(DbContextOptions<PitakaDbContext> options) : DbContext(options)
{
    public DbSet<Scripture> Scriptures => Set<Scripture>();
    public DbSet<Section> Sections => Set<Section>();
    public DbSet<Edition> Editions => Set<Edition>();
    public DbSet<Segment> Segments => Set<Segment>();
    public DbSet<SegmentText> SegmentTexts => Set<SegmentText>();
    public DbSet<TextRevision> TextRevisions => Set<TextRevision>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // 기존 DbContext 들과 같은 순서
        builder.RegisterModelCreating(SchemaTypes.Pitaka);

        builder.ApplyConfigurationsFromAssembly(
            Assembly.GetExecutingAssembly(),
            type => type is { IsInterface: false, IsAbstract: false } &&
                    typeof(IPitakaConfiguration).IsAssignableFrom(type));
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        builder.Properties<Pgvector.Vector>().HaveColumnType(PgTypes.Vector);
        builder.Properties<DateTime>().HaveColumnType(PgTypes.TimestampTz);
        builder.Properties<DateTime?>().HaveColumnType(PgTypes.TimestampTz);
    }
}
