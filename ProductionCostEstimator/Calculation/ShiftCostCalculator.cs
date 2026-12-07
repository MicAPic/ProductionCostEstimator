using System.Globalization;
using ProductionCostEstimator.Domain;

namespace ProductionCostEstimator.Calculation;

/// <summary> Калькулятор стоимости одной смены одного специалиста по условиям профсоюза. </summary>
/// <remarks> Чистая функция: не обращается к БД и не зависит от текущего времени. </remarks>
public sealed class ShiftCostCalculator
{
    /// <summary> Формат чисел: «24 000», «2,5». </summary>
    private static readonly NumberFormatInfo RuNumbers = new()
    {
        NumberGroupSeparator = " ",
        NumberDecimalSeparator = ",",
    };

    /// <summary> Рассчитывает стоимость смены с расшифровкой. </summary>
    /// <param name="input"> Входные данные расчёта. </param>
    /// <returns> Итог, строки расшифровки, формула, предупреждения и подсказки. </returns>
    /// <exception cref="ArgumentException"> Не задано окончание неотменённой смены. </exception>
    public CalculationResult Calculate(CalculationInput input)
    {
        var rates = input.Rates;
        var shift = input.Shift;

        var period = GetPeriod(shift.Start);
        var normHours = GetNormHours(period, shift.Lunch);

        var shiftLines = new List<BreakdownLine>();
        var otherLines = new List<BreakdownLine>();
        var warnings = new List<string>();
        var notes = new List<string>();
        decimal workedHours = 0m, overtimeHours = 0m, multiplier = 1m;

        if (input.Cancellation is { } cancellation)
        {
            otherLines.Add(CreateCancellationLine(cancellation, rates));
        }
        else
        {
            var end = shift.End ?? throw new ArgumentException("Shift end is required unless the shift is cancelled.");
            var worked = end - shift.Start;
            workedHours = TimeRounding.ToHours(worked);

            if (shift.Kind == ShiftKind.Loading && worked <= UnionRules.LoadingHalfShiftMaxDuration)
            {
                shiftLines.Add(new BreakdownLine(
                    LineCodes.LoadingHalfShift,
                    "Погрузка до 4 ч, половина ставки",
                    UnionRules.LoadingHalfShiftShare,
                    rates.BaseShift,
                    UnionRules.LoadingHalfShiftShare * rates.BaseShift));
            }
            else
            {
                overtimeHours = TimeRounding.RoundUpToHalfHours(worked - TimeSpan.FromHours((double)normHours));
                shiftLines.Add(new BreakdownLine(
                    LineCodes.BaseShift,
                    $"{GetKindTitle(shift.Kind)}, {GetPeriodTitle(period)}, норма {FormatHours(normHours)} ч",
                    1m,
                    rates.BaseShift,
                    rates.BaseShift));
                shiftLines.AddRange(CreateOvertimeLines(overtimeHours, rates));
            }

            if (shift.IsHoliday || shift.ConsecutiveDayNumber >= UnionRules.DoubleTariffFromConsecutiveDay)
            {
                multiplier = 2m;
                otherLines.Add(CreateDoubleTariffLine(shift, shiftLines.Sum(l => l.Amount)));
            }

            if (shift.PreviousShiftEnd is { } previousEnd)
                AddBreak(shift.Start - previousEnd, rates, otherLines, warnings);

            AddTaxiNote(shift.Start, end, notes);
        }

        AddExtras(input.Extras ?? ExtrasInput.None, rates, otherLines);

        var lines = shiftLines.Concat(otherLines).Select(NormalizeLine).ToList();
        var total = Normalize(lines.Sum(l => l.Amount));
        var formula = BuildFormula(shift.Kind, shiftLines, otherLines, multiplier, total);

        return new CalculationResult(period, Normalize(normHours), Normalize(workedHours), Normalize(overtimeHours),
            lines, multiplier, total, formula, warnings, notes);
    }

    /// <summary> Определяет период смены по времени начала. </summary>
    /// <param name="start"> Время вызова на площадку. </param>
    /// <returns> Дневная смена при старте с 04:00 до 15:59, иначе ночная. </returns>
    public static ShiftPeriod GetPeriod(DateTime start)
    {
        var time = start.TimeOfDay;
        return time >= UnionRules.DayShiftStartFrom && time < UnionRules.DayShiftStartTo
            ? ShiftPeriod.Day
            : ShiftPeriod.Night;
    }

    /// <summary> Вычисляет норму смены с учётом обеда. </summary>
    /// <param name="period"> Период смены. </param>
    /// <param name="lunch"> Способ организации обеда. </param>
    /// <returns> Норма смены в часах. </returns>
    public static decimal GetNormHours(ShiftPeriod period, LunchMode lunch)
    {
        var norm = period == ShiftPeriod.Day ? UnionRules.DayShiftNormHours : UnionRules.NightShiftNormHours;
        return lunch switch
        {
            LunchMode.Running => norm - UnionRules.RunningLunchReductionHours,
            LunchMode.None => norm - UnionRules.NoLunchReductionHours,
            _ => norm,
        };
    }

    /// <summary> Раскладывает переработку по прогрессивной шкале. </summary>
    /// <param name="overtimeHours"> Оплачиваемые часы переработки после округления. </param>
    /// <param name="rates"> Набор ставок. </param>
    /// <returns> Строки по диапазонам 1-8 ч, 9-14 ч и после 14 ч (только ненулевые). </returns>
    private static IEnumerable<BreakdownLine> CreateOvertimeLines(decimal overtimeHours, RateSet rates)
    {
        var band1 = Math.Min(overtimeHours, UnionRules.Overtime1MaxHours);
        var band2 = Math.Clamp(overtimeHours - UnionRules.Overtime1MaxHours, 0m,
            UnionRules.Overtime2MaxHours - UnionRules.Overtime1MaxHours);
        var band3 = Math.Max(overtimeHours - UnionRules.Overtime2MaxHours, 0m);

        if (band1 > 0)
            yield return new BreakdownLine(LineCodes.Overtime1, "Переработка 1-8 ч",
                band1, rates.Overtime1, band1 * rates.Overtime1);
        if (band2 > 0)
            yield return new BreakdownLine(LineCodes.Overtime2, "Переработка 9-14 ч",
                band2, rates.Overtime2, band2 * rates.Overtime2);
        if (band3 > 0)
            yield return new BreakdownLine(LineCodes.Overtime3, "Переработка после 14 ч",
                band3, rates.Overtime3, band3 * rates.Overtime3);
    }

    /// <summary> Создаёт строку надбавки двойного тарифа. </summary>
    /// <remarks> Надбавка равна стоимости смены и переработки, то есть удваивает их. </remarks>
    /// <param name="shift"> Параметры смены. </param>
    /// <param name="shiftSubtotal"> Стоимость смены и переработки без надбавки. </param>
    /// <returns> Строка надбавки. </returns>
    private static BreakdownLine CreateDoubleTariffLine(ShiftInput shift, decimal shiftSubtotal)
    {
        var reason = shift.IsHoliday
            ? "праздник"
            : $"{shift.ConsecutiveDayNumber}-й день подряд";
        return new BreakdownLine(LineCodes.DoubleTariff,
            $"Двойной тариф: {reason}",
            1m, shiftSubtotal, shiftSubtotal);
    }

    /// <summary> Создаёт строку компенсации за отмену работ. </summary>
    /// <param name="cancellation"> Параметры отмены. </param>
    /// <param name="rates"> Набор ставок. </param>
    /// <returns> Строка с долей базовой смены: 0%, 50% или 100%. </returns>
    private static BreakdownLine CreateCancellationLine(CancellationInput cancellation, RateSet rates)
    {
        var share = cancellation switch
        {
            { CrewArrivedOnTime: true } => 1m,
            { Reason: CancellationReason.Weather, NoticeHoursBefore: >= UnionRules.WeatherCancellationFreeNoticeHours } => 0m,
            { Reason: CancellationReason.Weather } => 0.5m,
            { NoticeHoursBefore: > UnionRules.OtherCancellationFreeNoticeHours } => 0m,
            _ => 0.5m,
        };
        var reason = cancellation.CrewArrivedOnTime
            ? "персонал уже на площадке"
            : $"{(cancellation.Reason == CancellationReason.Weather ? "погода" : "другая причина")}, " +
              $"предупредили за {FormatHours(cancellation.NoticeHoursBefore)} ч";

        return new BreakdownLine(LineCodes.Cancellation, $"Отмена: {reason}",
            share, rates.BaseShift, share * rates.BaseShift);
    }

    /// <summary> Добавляет оплату «разрыва», если перерыв между сменами меньше 10 часов. </summary>
    /// <param name="rest"> Перерыв между окончанием предыдущей смены и началом текущей. </param>
    /// <param name="rates"> Набор ставок. </param>
    /// <param name="lines"> Строки расшифровки для дополнения. </param>
    /// <param name="warnings"> Предупреждения для дополнения. </param>
    private static void AddBreak(TimeSpan rest, RateSet rates, List<BreakdownLine> lines, List<string> warnings)
    {
        if (rest >= UnionRules.MinRestBetweenShifts) return;

        var restHours = FormatHours(TimeRounding.ToHours(rest));
        if (rest < UnionRules.AbsoluteMinRestBetweenShifts)
            warnings.Add($"Отдых между сменами {restHours} ч, меньше 5 ч. Профсоюз это запрещает, но сумма посчитана.");

        var missingHours = TimeRounding.RoundUpToHalfHours(UnionRules.MinRestBetweenShifts - rest);
        lines.Add(new BreakdownLine(LineCodes.Break,
            $"Разрыв: отдых {restHours} ч вместо 10",
            missingHours, rates.BreakRatePerHour, missingHours * rates.BreakRatePerHour));
    }

    /// <summary> Добавляет фиксированные выплаты. </summary>
    /// <param name="extras"> Фиксированные дополнительные выплаты. </param>
    /// <param name="rates"> Набор ставок. </param>
    /// <param name="lines"> Строки расшифровки для дополнения. </param>
    private static void AddExtras(ExtrasInput extras, RateSet rates, List<BreakdownLine> lines)
    {
        var (share, title) = extras.LoadingRepresentative switch
        {
            LoadingRepresentative.Loading => (0.5m, "погрузка"),
            LoadingRepresentative.Unloading => (0.5m, "разгрузка"),
            LoadingRepresentative.Both => (1m, "погрузка и разгрузка"),
            _ => (0m, ""),
        };
        if (share > 0)
        {
            lines.Add(new BreakdownLine(LineCodes.LoadingRepresentative,
                $"Представитель: {title}",
                share, rates.LoadingRepresentativeFee, share * rates.LoadingRepresentativeFee));
        }

        if (extras.GripDelivery)
        {
            lines.Add(new BreakdownLine(LineCodes.GripDelivery,
                "Доставка грипа, без транспорта",
                1m, rates.GripDeliveryFee, rates.GripDeliveryFee));
        }
    }

    /// <summary> Добавляет подсказку об оплате такси, если смена подпадает под условия. </summary>
    /// <remarks> Такси оплачивается по факту и в итоговую сумму не входит. </remarks>
    /// <param name="start"> Начало смены. </param>
    /// <param name="end"> Окончание смены. </param>
    /// <param name="notes"> Подсказки для дополнения. </param>
    private static void AddTaxiNote(DateTime start, DateTime end, List<string> notes)
    {
        var reasons = new List<string>();
        if (start.TimeOfDay <= UnionRules.TaxiIfStartAtOrBefore) reasons.Add("вызов до 6:30");
        if (end >= start.Date + UnionRules.TaxiIfEndAtOrAfter) reasons.Add("окончание после 23:30");
        if (end - start > UnionRules.TaxiIfLongerThan) reasons.Add("смена дольше 20 ч");

        if (reasons.Count > 0)
            notes.Add($"Положено такси: {string.Join(", ", reasons)}. Оплачивается по факту и в сумму не входит.");
    }

    /// <summary> Собирает формулу расчёта одной строкой. </summary>
    /// <param name="kind"> Вид работ. </param>
    /// <param name="shiftLines"> Строки смены и переработки (удваиваются). </param>
    /// <param name="otherLines"> Остальные строки. </param>
    /// <param name="multiplier"> Множитель тарифа. </param>
    /// <param name="total"> Итоговая сумма. </param>
    /// <returns> Формула вида «смена 24 000 + переработка 2 ч по 4 800 = 33 600 руб.». </returns>
    private static string BuildFormula(ShiftKind kind, List<BreakdownLine> shiftLines, List<BreakdownLine> otherLines,
        decimal multiplier, decimal total)
    {
        var terms = new List<string>();

        if (shiftLines.Count > 0)
        {
            var firstOvertime = shiftLines.FirstOrDefault(IsOvertime);
            var shiftPart = string.Join(" + ", shiftLines.Select(l => FormatShiftTerm(l, kind, l == firstOvertime)));
            terms.Add(multiplier == 1m ? shiftPart : $"({shiftPart}) вдвойне");
        }

        terms.AddRange(otherLines.Where(l => l.Code != LineCodes.DoubleTariff).Select(FormatOtherTerm));

        return $"{string.Join(" + ", terms)} = {FormatMoney(total)} руб.";
    }

    /// <summary> Строка относится к переработке? </summary>
    /// <param name="line"> Строка расшифровки. </param>
    /// <returns> <c>true</c> для диапазонов переработки. </returns>
    private static bool IsOvertime(BreakdownLine line) =>
        line.Code is LineCodes.Overtime1 or LineCodes.Overtime2 or LineCodes.Overtime3;

    /// <summary> Форматирует строку смены или переработки как слагаемое формулы. </summary>
    /// <param name="line"> Строка расшифровки. </param>
    /// <param name="kind"> Вид работ. </param>
    /// <param name="isFirstOvertime"> Первая строка переработки получает подпись «переработка». </param>
    /// <returns> Слагаемое формулы. </returns>
    private static string FormatShiftTerm(BreakdownLine line, ShiftKind kind, bool isFirstOvertime) => line.Code switch
    {
        LineCodes.BaseShift => $"{GetKindTitle(kind).ToLowerInvariant()} {FormatMoney(line.UnitPrice)}",
        LineCodes.LoadingHalfShift =>
            $"погрузка до 4 ч {FormatPercent(line.Quantity)} от {FormatMoney(line.UnitPrice)}",
        _ => $"{(isFirstOvertime ? "переработка " : "")}{FormatHours(line.Quantity)} ч по {FormatMoney(line.UnitPrice)}",
    };

    /// <summary> Форматирует остальные строки расшифровки как слагаемое формулы. </summary>
    /// <param name="line"> Строка расшифровки. </param>
    /// <returns> Слагаемое формулы. </returns>
    private static string FormatOtherTerm(BreakdownLine line) => line.Code switch
    {
        LineCodes.Break => $"разрыв {FormatHours(line.Quantity)} ч по {FormatMoney(line.UnitPrice)}",
        LineCodes.Cancellation => line.Quantity == 0m
            ? "отмена 0"
            : $"отмена {FormatPercent(line.Quantity)} от {FormatMoney(line.UnitPrice)}",
        LineCodes.LoadingRepresentative => line.Quantity == 1m
            ? $"представитель {FormatMoney(line.UnitPrice)}"
            : $"представитель {FormatPercent(line.Quantity)} от {FormatMoney(line.UnitPrice)}",
        LineCodes.GripDelivery => $"доставка грипа {FormatMoney(line.UnitPrice)}",
        _ => FormatMoney(line.Amount),
    };

    /// <summary> Убирает незначащие нули у чисел строки расшифровки. </summary>
    /// <param name="line"> Строка расшифровки. </param>
    /// <returns> Строка с нормализованными числами. </returns>
    private static BreakdownLine NormalizeLine(BreakdownLine line) => line with
    {
        Quantity = Normalize(line.Quantity),
        UnitPrice = Normalize(line.UnitPrice),
        Amount = Normalize(line.Amount),
    };

    /// <summary> Убирает незначащие нули у числа. </summary>
    /// <remarks> <c>4800.00</c> → <c>4800</c>. </remarks>
    /// <param name="value"> Число. </param>
    /// <returns> То же число без незначащих нулей. </returns>
    private static decimal Normalize(decimal value) => value / 1.000000000000000000000000000000000m;

    /// <summary> Возвращает название вида работ для расшифровки. </summary>
    /// <param name="kind"> Вид работ. </param>
    /// <returns> Название вида работ. </returns>
    private static string GetKindTitle(ShiftKind kind) => kind switch
    {
        ShiftKind.TechRecce => "Техосмотр",
        ShiftKind.Loading => "Погрузка дольше 4 ч",
        _ => "Смена",
    };

    /// <summary> Возвращает название периода смены для расшифровки. </summary>
    /// <param name="period"> Период смены. </param>
    /// <returns> «дневная» или «ночная». </returns>
    private static string GetPeriodTitle(ShiftPeriod period) => period == ShiftPeriod.Day ? "дневная" : "ночная";

    /// <summary> Форматирует долю как процент. </summary>
    /// <param name="share"> Доля от 0 до 1. </param>
    /// <returns> Строка вида «50%». </returns>
    private static string FormatPercent(decimal share) => $"{FormatHours(share * 100)}%";

    /// <summary> Форматирует денежную сумму. </summary>
    /// <param name="value"> Сумма, руб. </param>
    /// <returns> Строка вида «24 000». </returns>
    private static string FormatMoney(decimal value) => value.ToString("#,0.##", RuNumbers);

    /// <summary> Форматирует количество часов или множитель. </summary>
    /// <param name="value"> Число. </param>
    /// <returns> Строка вида «2,5». </returns>
    private static string FormatHours(decimal value) => value.ToString("0.##", RuNumbers);
}
