using Microsoft.EntityFrameworkCore;
using ProductionCostEstimator.Domain;

namespace ProductionCostEstimator.Data;

/// <summary> Контекст базы данных приложения. </summary>
/// <param name="options"> Параметры контекста. </param>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    /// <summary> Роли технической группы. </summary>
    public DbSet<Role> Roles => Set<Role>();

    /// <summary> Тарифные сетки профсоюза. </summary>
    public DbSet<RateCard> RateCards => Set<RateCard>();

    /// <summary> Ставки ролей в тарифных сетках. </summary>
    public DbSet<RoleRate> RoleRates => Set<RoleRate>();

    /// <summary> Настраивает модель и заполняет начальные данные. </summary>
    /// <param name="modelBuilder"> Построитель модели. </param>
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Role>(e =>
        {
            e.Property(r => r.Code).HasMaxLength(64);
            e.Property(r => r.Name).HasMaxLength(128);
            e.HasIndex(r => r.Code).IsUnique();
        });

        modelBuilder.Entity<RateCard>(e =>
        {
            e.Property(c => c.Name).HasMaxLength(256);
            e.HasIndex(c => c.EffectiveFrom).IsUnique();
            e.HasMany(c => c.RoleRates)
                .WithOne(r => r.RateCard)
                .HasForeignKey(r => r.RateCardId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RoleRate>(e =>
        {
            e.HasIndex(r => new { r.RateCardId, r.RoleId }).IsUnique();
            e.HasOne(r => r.Role)
                .WithMany()
                .HasForeignKey(r => r.RoleId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        RateCardSeed.Apply(modelBuilder);
    }
}
