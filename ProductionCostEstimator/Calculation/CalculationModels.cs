using ProductionCostEstimator.Domain;

namespace ProductionCostEstimator.Calculation;

/// <summary> Набор ставок для расчёта: профсоюзный или свой. </summary>
/// <param name="BaseShift"> Стоимость базовой смены, руб. </param>
/// <param name="Overtime1"> Стоимость часа переработки с 1-го по 8-й час, руб/час. </param>
/// <param name="Overtime2"> Стоимость часа переработки с 9-го по 14-й час, руб/час. </param>
/// <param name="Overtime3"> Стоимость часа переработки после 14-го часа, руб/час. </param>
/// <param name="BreakRatePerHour"> Ставка «разрыва», руб/час. </param>
/// <param name="LoadingRepresentativeFee"> Представитель на погрузке и разгрузке, руб. </param>
/// <param name="GripDeliveryFee"> Фиксированная ставка на доставку грип-оборудования, руб. </param>
public sealed record RateSet(
    decimal BaseShift,
    decimal Overtime1,
    decimal Overtime2,
    decimal Overtime3,
    decimal BreakRatePerHour,
    decimal LoadingRepresentativeFee,
    decimal GripDeliveryFee);

/// <summary> Параметры смены. </summary>
/// <param name="Kind"> Вид работ. </param>
/// <param name="Start"> Время вызова на площадку. </param>
/// <param name="End"> Окончание смены. Нет у отменённой смены. </param>
/// <param name="Lunch"> Способ организации обеда. </param>
/// <param name="IsHoliday"> Смена приходится на государственный праздник? </param>
/// <param name="ConsecutiveDayNumber"> Порядковый номер рабочего дня подряд на неделе. </param>
/// <param name="PreviousShiftEnd"> Окончание предыдущей смены для расчёта «разрыва». </param>
public sealed record ShiftInput(
    ShiftKind Kind,
    DateTime Start,
    DateTime? End,
    LunchMode Lunch = LunchMode.Hourly,
    bool IsHoliday = false,
    int ConsecutiveDayNumber = 1,
    DateTime? PreviousShiftEnd = null);

/// <summary> Параметры отмены работ. </summary>
/// <param name="Reason"> Причина отмены. </param>
/// <param name="NoticeHoursBefore"> За сколько часов до начала смены пришло уведомление. </param>
/// <param name="CrewArrivedOnTime"> Персонал своевременно прибыл на площадку или погрузку? </param>
public sealed record CancellationInput(
    CancellationReason Reason,
    decimal NoticeHoursBefore,
    bool CrewArrivedOnTime);

/// <summary> Фиксированные дополнительные выплаты. </summary>
/// <param name="LoadingRepresentative"> Оплата представителя на погрузке. </param>
/// <param name="GripDelivery"> Оплачивается доставка грип-оборудования? </param>
public sealed record ExtrasInput(
    LoadingRepresentative LoadingRepresentative,
    bool GripDelivery)
{
    /// <summary> Без дополнительных выплат. </summary>
    public static readonly ExtrasInput None = new(LoadingRepresentative.None, false);
}

/// <summary> Входные данные калькулятора. </summary>
/// <param name="Rates"> Набор ставок. </param>
/// <param name="Shift"> Параметры смены. </param>
/// <param name="Cancellation"> Параметры отмены; если заданы — только компенсация. </param>
/// <param name="Extras"> Фиксированные дополнительные выплаты. </param>
public sealed record CalculationInput(
    RateSet Rates,
    ShiftInput Shift,
    CancellationInput? Cancellation = null,
    ExtrasInput? Extras = null);

/// <summary> Строка расшифровки расчёта. </summary>
/// <remarks> <c>Amount = Quantity × UnitPrice</c>. </remarks>
/// <param name="Code"> Код строки из <see cref="LineCodes" />. </param>
/// <param name="Description"> Человекочитаемое описание. </param>
/// <param name="Quantity"> Количество: часы или доля ставки. </param>
/// <param name="UnitPrice"> Цена единицы, руб. </param>
/// <param name="Amount"> Сумма строки, руб. </param>
public sealed record BreakdownLine(
    string Code,
    string Description,
    decimal Quantity,
    decimal UnitPrice,
    decimal Amount);

/// <summary> Результат расчёта стоимости смены. </summary>
/// <param name="ShiftPeriod"> Дневная или ночная смена. </param>
/// <param name="NormHours"> Норма смены в часах с учётом обеда. </param>
/// <param name="WorkedHours"> Фактически отработанные часы. </param>
/// <param name="OvertimeHours"> Оплачиваемые часы переработки после округления. </param>
/// <param name="Lines"> Строки расшифровки. </param>
/// <param name="Multiplier"> Множитель тарифа (1 или 2). </param>
/// <param name="Total"> Итоговая сумма, руб. </param>
/// <param name="Formula"> Формула расчёта одной строкой. </param>
/// <param name="Warnings"> Нарушения условий профсоюза. </param>
/// <param name="Notes"> Подсказки о выплатах, не вошедших в сумму. </param>
public sealed record CalculationResult(
    ShiftPeriod ShiftPeriod,
    decimal NormHours,
    decimal WorkedHours,
    decimal OvertimeHours,
    IReadOnlyList<BreakdownLine> Lines,
    decimal Multiplier,
    decimal Total,
    string Formula,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string> Notes);

/// <summary> Коды строк расшифровки. </summary>
/// <remarks> Стабильны для клиентов API. </remarks>
public static class LineCodes
{
    /// <summary> Базовая смена. </summary>
    public const string BaseShift = "BaseShift";

    /// <summary> Погрузочно-разгрузочные работы до 4 часов (50% базы). </summary>
    public const string LoadingHalfShift = "LoadingHalfShift";

    /// <summary> Переработка с 1-го по 8-й час. </summary>
    public const string Overtime1 = "Overtime1";

    /// <summary> Переработка с 9-го по 14-й час. </summary>
    public const string Overtime2 = "Overtime2";

    /// <summary> Переработка после 14-го часа. </summary>
    public const string Overtime3 = "Overtime3";

    /// <summary> Надбавка двойного тарифа. </summary>
    public const string DoubleTariff = "DoubleTariff";

    /// <summary> Компенсация за отмену работ. </summary>
    public const string Cancellation = "Cancellation";

    /// <summary> «Разрыв» между сменами. </summary>
    public const string Break = "Break";

    /// <summary> Представитель технической группы на погрузке. </summary>
    public const string LoadingRepresentative = "LoadingRepresentative";

    /// <summary> Доставка грип-оборудования. </summary>
    public const string GripDelivery = "GripDelivery";
}
