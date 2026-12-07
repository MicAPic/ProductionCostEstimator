using ProductionCostEstimator.Domain;

namespace ProductionCostEstimator.Calculation;

/// <summary> Калькулятор стоимости одной смены одного специалиста по условиям профсоюза. </summary>
/// <remarks> Чистая функция: не обращается к БД, не зависит от текущего времени и не формирует тексты. </remarks>
public sealed class ShiftCostCalculator
{
    /// <summary> Рассчитывает стоимость смены с расшифровкой. </summary>
    /// <param name="input"> Входные данные расчёта. </param>
    /// <returns> Итог, строки расшифровки, предупреждения и основания для такси. </returns>
    /// <exception cref="ArgumentException"> Не задано окончание неотменённой смены. </exception>
    public CalculationResult Calculate(CalculationInput input)
    {
        var rates = input.Rates;
        var shift = input.Shift;

        var period = GetPeriod(shift.Start);
        var normHours = GetNormHours(period, shift.Lunch);

        var lines = new List<BreakdownLine>();
        var warnings = new List<CalculationWarning>();
        decimal workedHours = 0m, overtimeHours = 0m, multiplier = 1m;
        decimal? restHours = null;
        var taxiReasons = TaxiReasons.None;

        if (input.Cancellation is { } cancellation)
        {
            lines.Add(CreateCancellationLine(cancellation, rates));
        }
        else
        {
            var end = shift.End ?? throw new ArgumentException("Shift end is required unless the shift is cancelled.");
            var worked = end - shift.Start;
            workedHours = TimeRounding.ToHours(worked);

            if (shift.Kind == ShiftKind.Loading && worked <= UnionRules.LoadingHalfShiftMaxDuration)
            {
                lines.Add(new BreakdownLine(
                    LineCodes.LoadingHalfShift,
                    UnionRules.LoadingHalfShiftShare,
                    rates.BaseShift,
                    UnionRules.LoadingHalfShiftShare * rates.BaseShift));
            }
            else
            {
                overtimeHours = TimeRounding.RoundUpToHalfHours(worked - TimeSpan.FromHours((double)normHours));
                lines.Add(new BreakdownLine(LineCodes.BaseShift, 1m, rates.BaseShift, rates.BaseShift));
                lines.AddRange(CreateOvertimeLines(overtimeHours, rates));
            }

            if (shift.IsHoliday || shift.ConsecutiveDayNumber >= UnionRules.DoubleTariffFromConsecutiveDay)
            {
                multiplier = 2m;
                var shiftSubtotal = lines.Sum(l => l.Amount);
                lines.Add(new BreakdownLine(LineCodes.DoubleTariff, 1m, shiftSubtotal, shiftSubtotal));
            }

            if (shift.PreviousShiftEnd is { } previousEnd)
            {
                var rest = shift.Start - previousEnd;
                restHours = TimeRounding.ToHours(rest);
                AddBreak(rest, rates, lines, warnings);
            }

            taxiReasons = GetTaxiReasons(shift.Start, end);
        }

        AddExtras(input.Extras ?? ExtrasInput.None, rates, lines);

        var normalized = lines.Select(NormalizeLine).ToList();
        var total = Normalize(normalized.Sum(l => l.Amount));

        return new CalculationResult(period, Normalize(normHours), Normalize(workedHours), Normalize(overtimeHours),
            normalized, multiplier, total, restHours is { } r ? Normalize(r) : null, warnings, taxiReasons);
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
            yield return new BreakdownLine(LineCodes.Overtime1, band1, rates.Overtime1, band1 * rates.Overtime1);
        if (band2 > 0)
            yield return new BreakdownLine(LineCodes.Overtime2, band2, rates.Overtime2, band2 * rates.Overtime2);
        if (band3 > 0)
            yield return new BreakdownLine(LineCodes.Overtime3, band3, rates.Overtime3, band3 * rates.Overtime3);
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
        return new BreakdownLine(LineCodes.Cancellation, share, rates.BaseShift, share * rates.BaseShift);
    }

    /// <summary> Добавляет оплату «разрыва», если перерыв между сменами меньше 10 часов. </summary>
    /// <param name="rest"> Перерыв между окончанием предыдущей смены и началом текущей. </param>
    /// <param name="rates"> Набор ставок. </param>
    /// <param name="lines"> Строки расшифровки для дополнения. </param>
    /// <param name="warnings"> Предупреждения для дополнения. </param>
    private static void AddBreak(TimeSpan rest, RateSet rates, List<BreakdownLine> lines,
        List<CalculationWarning> warnings)
    {
        if (rest >= UnionRules.MinRestBetweenShifts) return;

        if (rest < UnionRules.AbsoluteMinRestBetweenShifts)
            warnings.Add(CalculationWarning.RestBelowAbsoluteMinimum);

        var missingHours = TimeRounding.RoundUpToHalfHours(UnionRules.MinRestBetweenShifts - rest);
        lines.Add(new BreakdownLine(LineCodes.Break,
            missingHours, rates.BreakRatePerHour, missingHours * rates.BreakRatePerHour));
    }

    /// <summary> Добавляет фиксированные выплаты. </summary>
    /// <param name="extras"> Фиксированные дополнительные выплаты. </param>
    /// <param name="rates"> Набор ставок. </param>
    /// <param name="lines"> Строки расшифровки для дополнения. </param>
    private static void AddExtras(ExtrasInput extras, RateSet rates, List<BreakdownLine> lines)
    {
        var share = extras.LoadingRepresentative switch
        {
            LoadingRepresentative.Loading or LoadingRepresentative.Unloading => 0.5m,
            LoadingRepresentative.Both => 1m,
            _ => 0m,
        };
        if (share > 0)
        {
            lines.Add(new BreakdownLine(LineCodes.LoadingRepresentative,
                share, rates.LoadingRepresentativeFee, share * rates.LoadingRepresentativeFee));
        }

        if (extras.GripDelivery)
            lines.Add(new BreakdownLine(LineCodes.GripDelivery, 1m, rates.GripDeliveryFee, rates.GripDeliveryFee));
    }

    /// <summary> Определяет основания для оплаты такси. </summary>
    /// <remarks> Такси оплачивается по факту и в итоговую сумму не входит. </remarks>
    /// <param name="start"> Начало смены. </param>
    /// <param name="end"> Окончание смены. </param>
    /// <returns> Набор оснований; <see cref="TaxiReasons.None" />, если такси не положено. </returns>
    private static TaxiReasons GetTaxiReasons(DateTime start, DateTime end)
    {
        var reasons = TaxiReasons.None;
        if (start.TimeOfDay <= UnionRules.TaxiIfStartAtOrBefore) reasons |= TaxiReasons.EarlyCall;
        if (end >= start.Date + UnionRules.TaxiIfEndAtOrAfter) reasons |= TaxiReasons.LateEnd;
        if (end - start > UnionRules.TaxiIfLongerThan) reasons |= TaxiReasons.LongShift;
        return reasons;
    }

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
}
