using Buddham.Core.Entities.Auth;
using Buddham.Shared.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Buddham.Shared.Configurations.Auth;

public class UserTrustedDeviceConfiguration : IEntityTypeConfiguration<UserTrustedDevice>, IAuthConfiguration
{
    public void Configure(EntityTypeBuilder<UserTrustedDevice> builder)
    {
        builder.ToTable(TableNames.UserTrustedDevices, SchemaTypes.Auth);

        builder.HasKey(x => x.Id);

        // ── 기본 컬럼 ────────────────────────────────
        builder.Property(x => x.Id).UseIdentityByDefaultColumn();
        builder.Property(x => x.UserId).HasColumnType(PgTypes.Uuid);

        // 토큰 원문은 저장하지 않는다. SHA-256 hex(64자)만 저장.
        builder.Property(x => x.TokenHash).IsRequired().HasColumnType(PgTypes.Text);

        builder.Property(x => x.DeviceName).HasMaxLength(200).HasColumnType(PgTypes.Text).IsRequired(false);

        builder.Property(x => x.CreatedAt).IsRequired().HasDefaultValueSql("NOW()");
        builder.Property(x => x.ExpiresAt).IsRequired();
        builder.Property(x => x.LastUsedAt).IsRequired(false);

        // ── 관계 ─────────────────────────────────────
        // 사용자 행이 실제로 삭제되면 신뢰 기기도 함께 삭제 (고아 행 방지)
        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // ── 인덱스 ───────────────────────────────────
        // 랜덤 256bit 토큰이라 충돌은 사실상 없지만, 중복 저장 버그를 DB 가 막아 준다
        builder.HasIndex(x => x.TokenHash)
            .IsUnique()
            .HasDatabaseName("ux_user_trusted_devices_token_hash");

        // 조회(user_id + token_hash 필터), 만료 정리(user_id + expires_at), 사용자별 목록을 모두 커버.
        // user_id 단독 인덱스는 이 복합 인덱스의 접두사라 따로 둘 필요가 없다.
        builder.HasIndex(x => new { x.UserId, x.ExpiresAt })
            .HasDatabaseName("ix_user_trusted_devices_user_expires");

        // (created_at, id) DESC 인덱스는 제거: 사용자당 최대 5건이라 페이징/정렬용 인덱스가 필요 없다.
    }
}
