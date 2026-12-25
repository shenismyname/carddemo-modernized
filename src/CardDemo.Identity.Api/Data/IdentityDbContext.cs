using CardDemo.BuildingBlocks.Inbox;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Identity.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Identity.Api.Data;

public sealed class IdentityDbContext(DbContextOptions<IdentityDbContext> options)
    : DbContext(options), IMessagingDbContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var isPostgres = Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true;
        modelBuilder.ConfigureOutboxAndInbox(usePostgresJsonb: isPostgres);

        modelBuilder.Entity<User>(b =>
        {
            b.ToTable("users");
            b.HasKey(x => x.UserId);
            b.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(8).IsRequired();
            b.Property(x => x.FirstName).HasColumnName("first_name").HasMaxLength(20).IsRequired();
            b.Property(x => x.LastName).HasColumnName("last_name").HasMaxLength(20).IsRequired();
            b.Property(x => x.PasswordHash).HasColumnName("password_hash").HasMaxLength(256).IsRequired();
            var userTypeProp = b.Property(x => x.UserType).HasColumnName("user_type").IsRequired();
            if (isPostgres)
            {
                userTypeProp.HasColumnType("char(1)");
            }
            b.Property(x => x.FailedLoginAttempts).HasColumnName("failed_login_attempts").HasDefaultValue(0).IsConcurrencyToken();
            b.Property(x => x.LockoutStage).HasColumnName("lockout_stage").HasDefaultValue(0);
            b.Property(x => x.LockoutUntil).HasColumnName("lockout_until");
            b.Property(x => x.IsLocked).HasColumnName("is_locked").HasDefaultValue(false);
        });

        modelBuilder.Entity<RefreshToken>(b =>
        {
            b.ToTable("refresh_tokens");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(8).IsRequired();
            b.Property(x => x.TokenHash).HasColumnName("token_hash").HasMaxLength(128).IsRequired();
            b.Property(x => x.CreatedAt).HasColumnName("created_at");
            b.Property(x => x.ExpiresAt).HasColumnName("expires_at");
            b.Property(x => x.RevokedAt).HasColumnName("revoked_at").IsConcurrencyToken();
            b.Property(x => x.ReplacedByTokenHash).HasColumnName("replaced_by_token_hash").HasMaxLength(128);
            b.HasIndex(x => x.TokenHash).IsUnique();
            b.HasIndex(x => x.UserId);
            b.HasOne(x => x.User)
                .WithMany()
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
