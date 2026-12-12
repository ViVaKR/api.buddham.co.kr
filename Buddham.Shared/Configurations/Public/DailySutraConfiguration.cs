using Buddham.Core.Entities.Public;
using Buddham.Shared.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Buddham.Shared.Configurations.Public;

public class DailySutraConfiguration : IEntityTypeConfiguration<DailySutra>, IPublicConfiguration
{
    public void Configure(EntityTypeBuilder<DailySutra> builder)
    {
        builder.ToTable("daily_sutras", SchemaTypes.Public);
        builder.HasKey(x => x.Id);

        // ── 기본 컬럼 ────────────────────────────────
        builder.Property(x => x.Id).UseIdentityByDefaultColumn();
        builder.Property(x => x.Title).IsRequired().HasMaxLength(500).HasColumnType(PgTypes.Text);
        builder.Property(x => x.Content).HasColumnType(PgTypes.Text);
        builder.Property(x => x.UserId).IsRequired().HasColumnType(PgTypes.Uuid);
        builder.Property(x => x.Book).IsRequired(false).HasMaxLength(500).HasColumnType(PgTypes.Text);
        builder.Property(x => x.Order).HasColumnType(PgTypes.Integer);
        builder.Property(x => x.CreatedAt).IsRequired().HasDefaultValueSql("NOW()");
        builder.Property(x => x.UpdatedAt).IsRequired(false);
        builder.Property(x => x.DeletedAt).IsRequired(false);

        // ── Full-Text Search용 tsvector (계산된 컬럼) ──
        builder.Property(x => x.SearchVector)
            .HasColumnType(PgTypes.TsVector)
            .HasConversion(EfConverters.TsVectorConverter) // 읽기 방향만 진짜로 의미 있음
            .HasComputedColumnSql(
                "setweight(to_tsvector('simple', coalesce(title, '')), 'A') || " +
                "setweight(to_tsvector('simple', coalesce(content, '')), 'B')",
                stored: true)
            // 핵심: "이 값은 DB가 Add/Update 시점마다 재계산"
            .ValueGeneratedOnAddOrUpdate()
            // EF가 이 프로퍼티를 저장 페이로드에서 아예 제외
            .Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);

        // vector
        builder.Property(x => x.Embedding)
            .HasColumnType("vector(1024)")
            .HasConversion(EfConverters.VectorConverter);


        // ── index ───────────────────────────────────
        builder.HasIndex(x => new { x.CreatedAt, x.Id })
            .IsDescending(true, true)
            .HasDatabaseName("ix_daily_sutras_created_at_id_desc");

        // GIN
        builder.HasIndex(x => x.SearchVector)
            .HasMethod(PgMethods.GIN)
            .HasDatabaseName("ix_daily_sutras_search_vector");

        // HNSW 인덱스: 벡터 유사도 검색용 (코사인 유사도)
        builder.HasIndex(x => x.Embedding)
            .HasMethod(PgMethods.HNSW)
            .HasOperators("vector_cosine_ops")
            .HasDatabaseName("ix_daily_sutras_embedding");

        // UserId 인덱스 (유저별 조회 최적화용)
        builder.HasIndex(x => x.UserId).HasDatabaseName("ix_daily_sutras_user_id");

        // 소프트 삭제 필터
        builder.HasIndex(x => x.DeletedAt).HasDatabaseName("ix_daily_sutras_deleted_at").HasFilter("deleted_at IS NULL");
    }
}
