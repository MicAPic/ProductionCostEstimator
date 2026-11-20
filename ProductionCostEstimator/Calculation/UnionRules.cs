namespace ProductionCostEstimator.Calculation;

/// <summary> Константы из «Условий работ технических специалистов съёмочных групп». </summary>
public static class UnionRules
{
    /// <summary> Начало интервала старта дневной смены (включительно). </summary>
    public static readonly TimeSpan DayShiftStartFrom = new(4, 0, 0);

    /// <summary> Конец интервала старта дневной смены (не включительно). </summary>
    public static readonly TimeSpan DayShiftStartTo = new(16, 0, 0);

    /// <summary> Норма дневной смены в часах, включая обед. </summary>
    public const decimal DayShiftNormHours = 10m;

    /// <summary> Норма ночной смены в часах, включая обед. </summary>
    public const decimal NightShiftNormHours = 9m;

    /// <summary> Сокращение нормы при «текущем» обеде, ч. </summary>
    public const decimal RunningLunchReductionHours = 1m;

    /// <summary> Сокращение нормы при необъявленном обеде, ч. </summary>
    public const decimal NoLunchReductionHours = 2m;

    /// <summary> Последний час первого диапазона переработки. </summary>
    public const decimal Overtime1MaxHours = 8m;

    /// <summary> Последний час второго диапазона переработки. </summary>
    public const decimal Overtime2MaxHours = 14m;

    /// <summary> Номер рабочего дня подряд, с которого действует двойной тариф. </summary>
    public const int DoubleTariffFromConsecutiveDay = 7;

    /// <summary> Минимальный перерыв между сменами без оплаты «разрыва». </summary>
    public static readonly TimeSpan MinRestBetweenShifts = TimeSpan.FromHours(10);

    /// <summary> Абсолютный минимум перерыва между сменами. </summary>
    public static readonly TimeSpan AbsoluteMinRestBetweenShifts = TimeSpan.FromHours(5);

    /// <summary> Максимальная длительность погрузки, оплачиваемой как половина смены. </summary>
    public static readonly TimeSpan LoadingHalfShiftMaxDuration = TimeSpan.FromHours(4);

    /// <summary> Доля базовой ставки за короткую погрузку. </summary>
    public const decimal LoadingHalfShiftShare = 0.5m;

    /// <summary> Бесплатная отмена из-за погоды: уведомление не позже, ч. </summary>
    public const decimal WeatherCancellationFreeNoticeHours = 2m;

    /// <summary> Бесплатная отмена по иной причине: уведомление раньше, ч. </summary>
    public const decimal OtherCancellationFreeNoticeHours = 6m;

    /// <summary> Начало смены не позже этого времени даёт право на такси. </summary>
    public static readonly TimeSpan TaxiIfStartAtOrBefore = new(6, 30, 0);

    /// <summary> Окончание смены не раньше этого времени даёт право на такси. </summary>
    public static readonly TimeSpan TaxiIfEndAtOrAfter = new(23, 30, 0);

    /// <summary> Смена длиннее этого интервала даёт право на такси. </summary>
    public static readonly TimeSpan TaxiIfLongerThan = TimeSpan.FromHours(20);
}
