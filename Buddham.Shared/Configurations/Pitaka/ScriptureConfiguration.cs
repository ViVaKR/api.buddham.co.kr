using Buddham.Core.Entities.Pitaka;
using Buddham.Shared.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Buddham.Shared.Configurations.Pitaka;

public class ScriptureConfiguration : IEntityTypeConfiguration<Scripture>, IPitakaConfiguration
{
    public void Configure(EntityTypeBuilder<Scripture> builder)
    {
        builder.ToTable("scriptures", SchemaTypes.Pitaka);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityByDefaultColumn();
        builder.Property(x => x.Title).IsRequired().HasMaxLength(500);
        builder.Property(x => x.TitleOriginal).HasMaxLength(500);
        builder.Property(x => x.Attribution).HasMaxLength(200);
        builder.HasIndex(x => new { x.Basket, x.Title }).HasFilter("deleted_at IS NULL");
    }
}
