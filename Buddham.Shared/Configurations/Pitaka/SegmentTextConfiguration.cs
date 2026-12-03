using Buddham.Core.Entities.Pitaka;
using Buddham.Shared.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Buddham.Shared.Configurations.Pitaka;

public class SegmentTextConfiguration : IEntityTypeConfiguration<SegmentText>, IPitakaConfiguration
{
    public void Configure(EntityTypeBuilder<SegmentText> builder)
    {
        builder.ToTable("segment_texts", SchemaTypes.Pitaka);
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Id).UseIdentityByDefaultColumn();
        builder.Property(x => x.Content).IsRequired().HasColumnType(PgTypes.Text);
        builder.Property(x => x.EmbeddingModel).HasMaxLength(100);
        builder.Property(x => x.EmbeddingHash).HasMaxLength(64);

        // 동시 수정 감지
        builder.Property(x => x.Version)
            .HasColumnName("xmin").HasColumnType("xid").IsRowVersion();

        builder.Property(x => x.SearchVector)
            .HasColumnType(PgTypes.TsVector)
            .HasConversion(EfConverters.TsVectorConverter)
            .HasComputedColumnSql("to_tsvector('simple', content)", stored: true)
            .ValueGeneratedOnAddOrUpdate()
            .Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);

        builder.Property(x => x.Embedding)
            .HasColumnType("vector(1024)")
            .HasConversion(EfConverters.VectorConverter);

        builder.HasOne(x => x.Segment).WithMany(x => x.Texts)
            .HasForeignKey(x => x.SegmentId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(x => x.Edition).WithMany()
            .HasForeignKey(x => x.EditionId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.SegmentId, x.EditionId })
            .IsUnique().HasFilter("deleted_at IS NULL");
        builder.HasIndex(x => x.EditionId);

        // 단어 검색 (부분 일치)
        builder.HasIndex(x => x.Content)
            .HasMethod(PgMethods.GIN)
            .HasOperators("gin_trgm_ops")
            .HasDatabaseName("ix_segment_texts_content_trgm");

        builder.HasIndex(x => x.SearchVector)
            .HasMethod(PgMethods.GIN)
            .HasDatabaseName("ix_segment_texts_search_vector");

        // 의미 검색
        builder.HasIndex(x => x.Embedding)
            .HasMethod(PgMethods.HNSW)
            .HasOperators("vector_cosine_ops")
            .HasDatabaseName("ix_segment_texts_embedding");
    }
}
