using System.ComponentModel.DataAnnotations;
using ProductionCostEstimator.Calculation;
using ProductionCostEstimator.Domain;

namespace ProductionCostEstimator.Contracts;

/// <summary> Запрос расчёта стоимости одной смены одного специалиста. </summary>
public sealed class CalculateRequest
{
    /// <summary> Код роли (см. <c>GET /api/roles</c>). </summary>
    [Required]
    public string RoleCode { get; set; } = "";

    /// <summary> Источник ставок: профсоюз или свои. </summary>
    public RateSource RateSource { get; set; } = RateSource.Union;

    /// <summary> Свои ставки. </summary>
    /// <remarks> Обязательны при <see cref="RateSource.Custom" />. </remarks>
    public CustomRatesDto? CustomRates { get; set; }

    /// <summary> Параметры смены. </summary>
    [Required]
    public ShiftDto? Shift { get; set; }

    /// <summary> Параметры отмены. </summary>
    /// <remarks> Если задано — смена отменена, считается только компенсация за отмену. </remarks>
    public CancellationDto? Cancellation { get; set; }

    /// <summary> Фиксированные дополнительные выплаты. </summary>
    public ExtrasDto? Extras { get; set; }
}

/// <summary> Свои ставки: база за смену и 3 прогрессива. </summary>
public sealed class CustomRatesDto
{
    /// <summary> Стоимость базовой смены, руб. </summary>
    [Range(typeof(decimal), "0.01", "100000000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal BaseShift { get; set; }

    /// <summary> Стоимость часа переработки с 1-го по 8-й час, руб/час. </summary>
    [Range(typeof(decimal), "0", "100000000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal Overtime1 { get; set; }

    /// <summary> Стоимость часа переработки с 9-го по 14-й час, руб/час. </summary>
    [Range(typeof(decimal), "0", "100000000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal Overtime2 { get; set; }

    /// <summary> Стоимость часа переработки после 14-го часа, руб/час. </summary>
    [Range(typeof(decimal), "0", "100000000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal Overtime3 { get; set; }

    /// <summary> Своя ставка «разрыва», руб/час. </summary>
    /// <remarks> Если не задана — берётся из сетки профсоюза. </remarks>
    [Range(typeof(decimal), "0", "100000000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal? BreakRatePerHour { get; set; }
}

/// <summary> Параметры смены. </summary>
public sealed class ShiftDto
{
    /// <summary> Вид работ. </summary>
    public ShiftKind Kind { get; set; } = ShiftKind.Regular;

    /// <summary> Время вызова на площадку (локальное, без часового пояса). </summary>
    [Required]
    public DateTime? Start { get; set; }

    /// <summary> Окончание погрузки на площадке. </summary>
    /// <remarks> Обязательно, если смена не отменена. </remarks>
    public DateTime? End { get; set; }

    /// <summary> Способ организации обеда. </summary>
    public LunchMode Lunch { get; set; } = LunchMode.Hourly;

    /// <summary> Смена приходится на государственный праздник? </summary>
    public bool IsHoliday { get; set; }

    /// <summary> Порядковый номер рабочего дня подряд на неделе (с учётом трансферов). </summary>
    /// <remarks> С 7-го дня действует двойной тариф. </remarks>
    [Range(1, 366)]
    public int ConsecutiveDayNumber { get; set; } = 1;

    /// <summary> Окончание предыдущей смены или техосмотра для расчёта «разрыва». </summary>
    public DateTime? PreviousShiftEnd { get; set; }
}

/// <summary> Параметры отмены работ. </summary>
public sealed class CancellationDto
{
    /// <summary> Причина отмены. </summary>
    public CancellationReason Reason { get; set; } = CancellationReason.Other;

    /// <summary> За сколько часов до начала смены пришло уведомление об отмене. </summary>
    [Range(typeof(decimal), "0", "8760", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
    public decimal NoticeHoursBefore { get; set; }

    /// <summary> Персонал своевременно прибыл на площадку или погрузку? </summary>
    public bool CrewArrivedOnTime { get; set; }
}

/// <summary> Фиксированные дополнительные выплаты. </summary>
public sealed class ExtrasDto
{
    /// <summary> Оплата представителя технической группы при погрузке сторонними силами. </summary>
    public LoadingRepresentative LoadingRepresentative { get; set; } = LoadingRepresentative.None;

    /// <summary> Оплачивается доставка грип-оборудования? </summary>
    public bool GripDelivery { get; set; }
}

/// <summary> Роль специалиста. </summary>
/// <param name="Code"> Код роли. </param>
/// <param name="Name"> Отображаемое название. </param>
public sealed record RoleDto(string Code, string Name);

/// <summary> Краткие сведения о тарифной сетке. </summary>
/// <param name="Id"> Идентификатор сетки. </param>
/// <param name="Name"> Название сетки. </param>
/// <param name="EffectiveFrom"> Дата вступления в силу. </param>
public sealed record RateCardSummaryDto(int Id, string Name, DateOnly EffectiveFrom);

/// <summary> Ставки роли в тарифной сетке. </summary>
/// <param name="RoleCode"> Код роли. </param>
/// <param name="RoleName"> Название роли. </param>
/// <param name="BaseShift"> Стоимость базовой смены, руб. </param>
/// <param name="Overtime1"> Стоимость часа переработки с 1-го по 8-й час, руб/час. </param>
/// <param name="Overtime2"> Стоимость часа переработки с 9-го по 14-й час, руб/час. </param>
/// <param name="Overtime3"> Стоимость часа переработки после 14-го часа, руб/час. </param>
public sealed record RoleRateDto(
    string RoleCode,
    string RoleName,
    decimal BaseShift,
    decimal Overtime1,
    decimal Overtime2,
    decimal Overtime3);

/// <summary> Тарифная сетка со ставками. </summary>
/// <param name="Id"> Идентификатор сетки. </param>
/// <param name="Name"> Название сетки. </param>
/// <param name="EffectiveFrom"> Дата вступления в силу. </param>
/// <param name="BreakRatePerHour"> Ставка «разрыва», руб/час. </param>
/// <param name="LoadingRepresentativeFee"> Представитель на погрузке и разгрузке, руб. </param>
/// <param name="GripDeliveryFee"> Фиксированная ставка на доставку грип-оборудования, руб. </param>
/// <param name="Roles"> Ставки ролей. </param>
public sealed record RateCardDto(
    int Id,
    string Name,
    DateOnly EffectiveFrom,
    decimal BreakRatePerHour,
    decimal LoadingRepresentativeFee,
    decimal GripDeliveryFee,
    IReadOnlyList<RoleRateDto> Roles);

/// <summary> Строка расшифровки расчёта. </summary>
/// <remarks> <c>Amount = Quantity × UnitPrice</c>. </remarks>
/// <param name="Code"> Код строки из <see cref="LineCodes" />. </param>
/// <param name="Description"> Человекочитаемое описание. </param>
/// <param name="Quantity"> Количество: часы или доля ставки. </param>
/// <param name="UnitPrice"> Цена единицы, руб. </param>
/// <param name="Amount"> Сумма строки, руб. </param>
public sealed record BreakdownLineDto(
    string Code,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal Amount);

/// <summary> Результат расчёта стоимости смены. </summary>
/// <param name="Role"> Роль специалиста. </param>
/// <param name="RateSource"> Источник ставок. </param>
/// <param name="RateCard"> Использованная тарифная сетка. </param>
/// <param name="ShiftPeriod"> Дневная или ночная смена. </param>
/// <param name="NormHours"> Норма смены в часах с учётом обеда. </param>
/// <param name="WorkedHours"> Фактически отработанные часы. </param>
/// <param name="OvertimeHours"> Оплачиваемые часы переработки после округления. </param>
/// <param name="Lines"> Строки расшифровки. </param>
/// <param name="Multiplier"> Множитель тарифа (1 или 2). </param>
/// <param name="Total"> Итоговая сумма, руб. </param>
/// <param name="Formula"> Формула расчёта одной строкой. </param>
/// <param name="FormulaTerms"> Слагаемые формулы для отрисовки. </param>
/// <param name="Warnings"> Нарушения условий профсоюза. </param>
/// <param name="Notes"> Подсказки о выплатах, не вошедших в сумму. </param>
public sealed record CalculateResponse(
    RoleDto Role,
    RateSource RateSource,
    RateCardSummaryDto RateCard,
    ShiftPeriod ShiftPeriod,
    decimal NormHours,
    decimal WorkedHours,
    decimal OvertimeHours,
    IReadOnlyList<BreakdownLineDto> Lines,
    decimal Multiplier,
    decimal Total,
    string Formula,
    IReadOnlyList<FormulaTerm> FormulaTerms,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Notes);
