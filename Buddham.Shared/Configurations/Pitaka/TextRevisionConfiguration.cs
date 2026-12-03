using Buddham.Core.Entities.Pitaka;
using Buddham.Shared.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Buddham.Shared.Configurations.Pitaka;

public class TextRevisionConfiguration : IEntityTypeConfiguration<TextRevision>, IPitakaConfiguration
{
    public void Configure(EntityTypeBuilder<TextRevision> builder)
    {
        builder.ToTable("text_revisions", SchemaTypes.Pitaka);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityByDefaultColumn();
        builder.Property(x => x.Content).IsRequired().HasColumnType(PgTypes.Text);

        builder.HasOne(x => x.SegmentText).WithMany(x => x.Revisions)
            .HasForeignKey(x => x.SegmentTextId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.SegmentTextId, x.CreatedAt });
    }
}
