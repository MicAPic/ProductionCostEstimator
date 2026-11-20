namespace ProductionCostEstimator.Domain;

/// <summary> Тарифная сетка профсоюза. </summary>
/// <remarks> Действует с <see cref="EffectiveFrom" /> до следующей сетки. </remarks>
public class RateCard
{
    /// <summary> Идентификатор сетки. </summary>
    public int Id { get; set; }

    /// <summary> Название сетки. </summary>
    public required string Name { get; set; }

    /// <summary> Дата вступления сетки в силу (включительно). </summary>
    public DateOnly EffectiveFrom { get; set; }

    /// <summary> Ставка «разрыва», руб/час. </summary>
    /// <remarks> Одинакова для всех членов технической группы. </remarks>
    public decimal BreakRatePerHour { get; set; }

    /// <summary> Стоимость представителя на погрузке и разгрузке, руб. </summary>
    /// <remarks> 50% — погрузка, 50% — разгрузка. </remarks>
    public decimal LoadingRepresentativeFee { get; set; }

    /// <summary> Фиксированная ставка на доставку грип-оборудования, руб. </summary>
    /// <remarks> Только погрузка/разгрузка, транспорт отдельно. </remarks>
    public decimal GripDeliveryFee { get; set; }

    /// <summary> Ставки ролей в рамках сетки. </summary>
    public List<RoleRate> RoleRates { get; set; } = [];
}
