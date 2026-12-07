using System.Globalization;
using ProductionCostEstimator.Domain;
using ProductionCostEstimator.Resources;

namespace ProductionCostEstimator.Calculation;

/// <summary> Собирает тексты результата расчёта: описания строк, формулу, предупреждения и подсказки. </summary>
/// <remarks> Шаблоны берутся из <c>Resources/CalculationStrings.resx</c> с учётом текущей культуры интерфейса. </remarks>
public sealed class CalculationTextFormatter
{
    /// <summary> Знак сложения между слагаемыми формулы. </summary>
    private const string Plus = " + ";

    /// <summary> Формат чисел: «24 000», «2,5». </summary>
    private static readonly NumberFormatInfo RuNumbers = new()
    {
        NumberGroupSeparator = " ",
        NumberDecimalSeparator = ",",
    };

    /// <summary> Собирает тексты результата расчёта. </summary>
    /// <param name="input"> Входные данные расчёта. </param>
    /// <param name="result"> Результат расчёта. </param>
    /// <returns> Описания строк, формула, предупреждения и подсказки. </returns>
    public CalculationText Format(CalculationInput input, CalculationResult result)
    {
        var descriptions = result.Lines.Select(line => Describe(line, input, result)).ToList();
        var terms = BuildFormulaTerms(input.Shift.Kind, result);
        var formula = Template(CalculationStrings.FormulaTotal,
            string.Join(Plus, terms.Select(FormatTerm)), FormatMoney(result.Total));
        var warnings = result.Warnings.Select(w => DescribeWarning(w, result)).ToList();
        var notes = new List<string>();
        if (result.TaxiReasons != TaxiReasons.None) notes.Add(DescribeTaxi(result.TaxiReasons));

        return new CalculationText(descriptions, formula, terms, warnings, notes);
    }

    /// <summary> Возвращает описание строки расшифровки. </summary>
    /// <param name="line"> Строка расшифровки. </param>
    /// <param name="input"> Входные данные расчёта. </param>
    /// <param name="result"> Результат расчёта. </param>
    /// <returns> Человекочитаемое описание. </returns>
    private static string Describe(BreakdownLine line, CalculationInput input, CalculationResult result) =>
        line.Code switch
        {
            LineCodes.BaseShift => Template(CalculationStrings.LineBaseShift,
                GetKindTitle(input.Shift.Kind), GetPeriodTitle(result.ShiftPeriod), FormatHours(result.NormHours)),
            LineCodes.LoadingHalfShift => Template(CalculationStrings.LineLoadingHalfShift,
                FormatHours(UnionRules.LoadingHalfShiftMaxDuration)),
            LineCodes.Overtime1 => Template(CalculationStrings.LineOvertimeBand,
                FormatHours(1m), FormatHours(UnionRules.Overtime1MaxHours)),
            LineCodes.Overtime2 => Template(CalculationStrings.LineOvertimeBand,
                FormatHours(UnionRules.Overtime1MaxHours + 1m), FormatHours(UnionRules.Overtime2MaxHours)),
            LineCodes.Overtime3 => Template(CalculationStrings.LineOvertimeAfter,
                FormatHours(UnionRules.Overtime2MaxHours)),
            LineCodes.DoubleTariff => Template(CalculationStrings.LineDoubleTariff, input.Shift.IsHoliday
                ? CalculationStrings.DoubleTariffHoliday
                : Template(CalculationStrings.DoubleTariffConsecutiveDay, input.Shift.ConsecutiveDayNumber)),
            LineCodes.Cancellation => Template(CalculationStrings.LineCancellation,
                DescribeCancellation(input.Cancellation!)),
            LineCodes.Break => Template(CalculationStrings.LineBreak,
                FormatHours(result.RestHours ?? 0m), FormatHours(UnionRules.MinRestBetweenShifts)),
            LineCodes.LoadingRepresentative => Template(CalculationStrings.LineRepresentative,
                GetRepresentativeTitle((input.Extras ?? ExtrasInput.None).LoadingRepresentative)),
            LineCodes.GripDelivery => CalculationStrings.LineGripDelivery,
            _ => line.Code,
        };

    /// <summary> Описывает причину отмены и срок уведомления. </summary>
    /// <param name="cancellation"> Параметры отмены. </param>
    /// <returns> Например «погода, предупредили за 1 ч». </returns>
    private static string DescribeCancellation(CancellationInput cancellation)
    {
        if (cancellation.CrewArrivedOnTime) return CalculationStrings.CancellationCrewOnSite;

        var reason = cancellation.Reason == CancellationReason.Weather
            ? CalculationStrings.CancellationWeather
            : CalculationStrings.CancellationOther;
        return Template(CalculationStrings.CancellationNotice, reason, FormatHours(cancellation.NoticeHoursBefore));
    }

    /// <summary> Возвращает текст предупреждения. </summary>
    /// <param name="warning"> Предупреждение. </param>
    /// <param name="result"> Результат расчёта. </param>
    /// <returns> Текст предупреждения. </returns>
    private static string DescribeWarning(CalculationWarning warning, CalculationResult result) => warning switch
    {
        CalculationWarning.RestBelowAbsoluteMinimum => Template(CalculationStrings.WarningRestBelowMinimum,
            FormatHours(result.RestHours ?? 0m), FormatHours(UnionRules.AbsoluteMinRestBetweenShifts)),
        _ => warning.ToString(),
    };

    /// <summary> Возвращает подсказку об оплате такси. </summary>
    /// <param name="reasons"> Основания для такси (не пустые). </param>
    /// <returns> Текст подсказки. </returns>
    private static string DescribeTaxi(TaxiReasons reasons)
    {
        var parts = new List<string>();
        if (reasons.HasFlag(TaxiReasons.EarlyCall))
            parts.Add(Template(CalculationStrings.TaxiEarlyCall, FormatTime(UnionRules.TaxiIfStartAtOrBefore)));
        if (reasons.HasFlag(TaxiReasons.LateEnd))
            parts.Add(Template(CalculationStrings.TaxiLateEnd, FormatTime(UnionRules.TaxiIfEndAtOrAfter)));
        if (reasons.HasFlag(TaxiReasons.LongShift))
            parts.Add(Template(CalculationStrings.TaxiLongShift, FormatHours(UnionRules.TaxiIfLongerThan)));

        return Template(CalculationStrings.NoteTaxi, string.Join(CalculationStrings.ListSeparator, parts));
    }

    /// <summary> Собирает слагаемые формулы. </summary>
    /// <remarks> При двойном тарифе смена и переработка объединяются в одно слагаемое «(…) вдвойне». </remarks>
    /// <param name="kind"> Вид работ. </param>
    /// <param name="result"> Результат расчёта. </param>
    /// <returns> Слагаемые в порядке строк расшифровки. </returns>
    private static List<FormulaTerm> BuildFormulaTerms(ShiftKind kind, CalculationResult result)
    {
        var terms = new List<FormulaTerm>();

        var shiftParts = new List<FormulaPart>();
        var isFirstOvertime = true;
        foreach (var line in result.Lines.Where(IsShiftLine))
        {
            shiftParts.Add(FormatShiftPart(line, kind, isFirstOvertime));
            if (IsOvertime(line)) isFirstOvertime = false;
        }

        if (shiftParts.Count > 0)
        {
            if (result.Multiplier == 1m)
                terms.AddRange(shiftParts.Select(part => new FormulaTerm([part], null)));
            else
                terms.Add(new FormulaTerm(shiftParts, CalculationStrings.FormulaDoubled));
        }

        terms.AddRange(result.Lines
            .Where(l => !IsShiftLine(l) && l.Code != LineCodes.DoubleTariff)
            .Select(l => new FormulaTerm([FormatOtherPart(l)], null)));

        return terms;
    }

    /// <summary> Форматирует слагаемое формулы одной строкой. </summary>
    /// <param name="term"> Слагаемое. </param>
    /// <returns> Например «(смена 24 000 + переработка 1 ч по 4 800) вдвойне». </returns>
    private static string FormatTerm(FormulaTerm term)
    {
        var parts = string.Join(Plus, term.Parts.Select(p => p.Caption is null ? p.Value : $"{p.Caption} {p.Value}"));
        return term.Suffix is null ? parts : $"({parts}) {term.Suffix}";
    }

    /// <summary> Форматирует строку смены или переработки как часть формулы. </summary>
    /// <param name="line"> Строка расшифровки. </param>
    /// <param name="kind"> Вид работ. </param>
    /// <param name="isFirstOvertime"> Первая строка переработки получает подпись «переработка». </param>
    /// <returns> Часть формулы. </returns>
    private static FormulaPart FormatShiftPart(BreakdownLine line, ShiftKind kind, bool isFirstOvertime) => line.Code switch
    {
        LineCodes.BaseShift => new FormulaPart(
            GetKindTitle(kind).ToLower(CultureInfo.CurrentUICulture), FormatMoney(line.UnitPrice)),
        LineCodes.LoadingHalfShift => new FormulaPart(
            Template(CalculationStrings.FormulaLoadingHalfShift, FormatHours(UnionRules.LoadingHalfShiftMaxDuration)),
            FormatShareOf(line)),
        _ => new FormulaPart(isFirstOvertime ? CalculationStrings.FormulaOvertime : null, FormatHoursAt(line)),
    };

    /// <summary> Форматирует остальные строки расшифровки как часть формулы. </summary>
    /// <param name="line"> Строка расшифровки. </param>
    /// <returns> Часть формулы. </returns>
    private static FormulaPart FormatOtherPart(BreakdownLine line) => line.Code switch
    {
        LineCodes.Break => new FormulaPart(CalculationStrings.FormulaBreak, FormatHoursAt(line)),
        LineCodes.Cancellation => new FormulaPart(CalculationStrings.FormulaCancellation,
            line.Quantity == 0m ? FormatMoney(0m) : FormatShareOf(line)),
        LineCodes.LoadingRepresentative => new FormulaPart(CalculationStrings.FormulaRepresentative,
            line.Quantity == 1m ? FormatMoney(line.UnitPrice) : FormatShareOf(line)),
        LineCodes.GripDelivery => new FormulaPart(CalculationStrings.FormulaGripDelivery, FormatMoney(line.UnitPrice)),
        _ => new FormulaPart(null, FormatMoney(line.Amount)),
    };

    /// <summary> Строка относится к смене или переработке (удваивается при двойном тарифе)? </summary>
    /// <param name="line"> Строка расшифровки. </param>
    /// <returns> <c>true</c> для базовой смены, короткой погрузки и переработки. </returns>
    private static bool IsShiftLine(BreakdownLine line) =>
        line.Code is LineCodes.BaseShift or LineCodes.LoadingHalfShift || IsOvertime(line);

    /// <summary> Строка относится к переработке? </summary>
    /// <param name="line"> Строка расшифровки. </param>
    /// <returns> <c>true</c> для диапазонов переработки. </returns>
    private static bool IsOvertime(BreakdownLine line) =>
        line.Code is LineCodes.Overtime1 or LineCodes.Overtime2 or LineCodes.Overtime3;

    /// <summary> Возвращает название вида работ. </summary>
    /// <param name="kind"> Вид работ. </param>
    /// <returns> Название вида работ. </returns>
    private static string GetKindTitle(ShiftKind kind) => kind switch
    {
        ShiftKind.TechRecce => CalculationStrings.KindTechRecce,
        ShiftKind.Loading => Template(CalculationStrings.KindLoading, FormatHours(UnionRules.LoadingHalfShiftMaxDuration)),
        _ => CalculationStrings.KindRegular,
    };

    /// <summary> Возвращает название периода смены. </summary>
    /// <param name="period"> Период смены. </param>
    /// <returns> «дневная» или «ночная». </returns>
    private static string GetPeriodTitle(ShiftPeriod period) =>
        period == ShiftPeriod.Day ? CalculationStrings.PeriodDay : CalculationStrings.PeriodNight;

    /// <summary> Возвращает название работ представителя. </summary>
    /// <param name="representative"> Оплата представителя. </param>
    /// <returns> «погрузка», «разгрузка» или «погрузка и разгрузка». </returns>
    private static string GetRepresentativeTitle(LoadingRepresentative representative) => representative switch
    {
        LoadingRepresentative.Loading => CalculationStrings.RepresentativeLoading,
        LoadingRepresentative.Unloading => CalculationStrings.RepresentativeUnloading,
        _ => CalculationStrings.RepresentativeBoth,
    };

    /// <summary> Подставляет аргументы в шаблон из ресурсов. </summary>
    /// <param name="template"> Шаблон с местами подстановки <c>{0}</c>, <c>{1}</c>… </param>
    /// <param name="args"> Аргументы. </param>
    /// <returns> Готовая строка. </returns>
    private static string Template(string template, params object[] args) =>
        string.Format(CultureInfo.CurrentUICulture, template, args);

    /// <summary> Форматирует часы и ставку: «2 ч по 4 800». </summary>
    /// <param name="line"> Строка расшифровки. </param>
    /// <returns> Значение части формулы. </returns>
    private static string FormatHoursAt(BreakdownLine line) =>
        Template(CalculationStrings.FormulaHoursAt, FormatHours(line.Quantity), FormatMoney(line.UnitPrice));

    /// <summary> Форматирует долю ставки: «50% от 24 000». </summary>
    /// <param name="line"> Строка расшифровки. </param>
    /// <returns> Значение части формулы. </returns>
    private static string FormatShareOf(BreakdownLine line) =>
        Template(CalculationStrings.FormulaShareOf, FormatPercent(line.Quantity), FormatMoney(line.UnitPrice));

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

    /// <summary> Форматирует интервал в часах. </summary>
    /// <param name="duration"> Интервал. </param>
    /// <returns> Строка вида «10». </returns>
    private static string FormatHours(TimeSpan duration) => FormatHours((decimal)duration.TotalHours);

    /// <summary> Форматирует время суток. </summary>
    /// <param name="time"> Время суток. </param>
    /// <returns> Строка вида «6:30». </returns>
    private static string FormatTime(TimeSpan time) => time.ToString(@"h\:mm", CultureInfo.InvariantCulture);
}
