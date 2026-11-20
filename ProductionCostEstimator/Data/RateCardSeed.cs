using Microsoft.EntityFrameworkCore;
using ProductionCostEstimator.Domain;

namespace ProductionCostEstimator.Data;

/// <summary> Seed: роли цеха и сетка профсоюза от 01.05.2026. </summary>
/// <remarks> Новая сетка — новая запись и миграция; старые не меняются. </remarks>
public static class RateCardSeed
{
    /// <summary> Идентификатор сетки от 01.05.2026. </summary>
    private const int RateCard2026Id = 1;

    /// <summary> Регистрирует начальные данные в модели. </summary>
    /// <param name="modelBuilder"> Построитель модели. </param>
    public static void Apply(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Role>().HasData(
            new Role { Id = 1, Code = "Gaffer", Name = "Gaffer", SortOrder = 1 },
            new Role { Id = 2, Code = "KeyGrip", Name = "Key Grip", SortOrder = 2 },
            new Role { Id = 3, Code = "BestBoy", Name = "Best Boy", SortOrder = 3 },
            new Role { Id = 4, Code = "Programmer", Name = "Programmer", SortOrder = 4 },
            new Role { Id = 5, Code = "Grip", Name = "Grip", SortOrder = 5 },
            new Role { Id = 6, Code = "LightingTechnician", Name = "Осветитель", SortOrder = 6 });

        modelBuilder.Entity<RateCard>().HasData(new RateCard
        {
            Id = RateCard2026Id,
            Name = "Профсоюз осветителей, ставки с 01.05.2026",
            EffectiveFrom = new DateOnly(2026, 5, 1),
            BreakRatePerHour = 5_000m,
            LoadingRepresentativeFee = 16_800m,
            GripDeliveryFee = 32_000m,
        });

        modelBuilder.Entity<RoleRate>().HasData(
            CreateRate(1, roleId: 1, 24_000m, 4_800m, 9_600m, 19_200m),
            CreateRate(2, roleId: 2, 16_800m, 3_800m, 7_600m, 15_200m),
            CreateRate(3, roleId: 3, 16_800m, 3_800m, 7_600m, 15_200m),
            CreateRate(4, roleId: 4, 18_600m, 3_800m, 7_600m, 15_200m),
            CreateRate(5, roleId: 5, 14_400m, 3_200m, 6_400m, 12_800m),
            CreateRate(6, roleId: 6, 14_400m, 3_200m, 6_400m, 12_800m));
    }

    /// <summary> Создаёт ставки роли для сетки от 01.05.2026. </summary>
    /// <param name="id"> Идентификатор записи. </param>
    /// <param name="roleId"> Идентификатор роли. </param>
    /// <param name="baseShift"> Стоимость базовой смены. </param>
    /// <param name="overtime1"> Стоимость часа переработки с 1-го по 8-й час. </param>
    /// <param name="overtime2"> Стоимость часа переработки с 9-го по 14-й час. </param>
    /// <param name="overtime3"> Стоимость часа переработки после 14-го часа. </param>
    /// <returns> Ставки роли. </returns>
    private static RoleRate CreateRate(int id, int roleId, decimal baseShift, decimal overtime1,
        decimal overtime2, decimal overtime3) => new()
    {
        Id = id,
        RateCardId = RateCard2026Id,
        RoleId = roleId,
        BaseShift = baseShift,
        Overtime1 = overtime1,
        Overtime2 = overtime2,
        Overtime3 = overtime3,
    };
}
