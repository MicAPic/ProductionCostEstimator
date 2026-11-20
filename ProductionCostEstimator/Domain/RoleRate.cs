namespace ProductionCostEstimator.Domain;

/// <summary> Ставки одной роли в рамках тарифной сетки. </summary>
public class RoleRate
{
    /// <summary> Идентификатор записи. </summary>
    public int Id { get; set; }

    /// <summary> Идентификатор тарифной сетки. </summary>
    public int RateCardId { get; set; }

    /// <summary> Тарифная сетка. </summary>
    public RateCard? RateCard { get; set; }

    /// <summary> Идентификатор роли. </summary>
    public int RoleId { get; set; }

    /// <summary> Роль. </summary>
    public Role? Role { get; set; }

    /// <summary> Стоимость базовой смены, руб. </summary>
    public decimal BaseShift { get; set; }

    /// <summary> Стоимость часа переработки с 1-го по 8-й час, руб/час. </summary>
    public decimal Overtime1 { get; set; }

    /// <summary> Стоимость часа переработки с 9-го по 14-й час, руб/час. </summary>
    public decimal Overtime2 { get; set; }

    /// <summary> Стоимость часа переработки после 14-го часа, руб/час. </summary>
    public decimal Overtime3 { get; set; }
}
