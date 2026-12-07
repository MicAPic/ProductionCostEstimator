using ProductionCostEstimator.Calculation;
using ProductionCostEstimator.Domain;

namespace ProductionCostEstimator.Tests.Calculation;

/// <summary> Тексты результата расчёта по ставкам Gaffer из сетки от 01.05.2026. </summary>
public class CalculationTextFormatterTests
{
    /// <summary> Ставки Gaffer из сетки 2026. </summary>
    private static readonly RateSet GafferRates = new(24_000m, 4_800m, 9_600m, 19_200m, 5_000m, 16_800m, 32_000m);

    /// <summary> Начало дневной смены по умолчанию. </summary>
    private static readonly DateTime DayStart = new(2026, 11, 20, 9, 0, 0);

    /// <summary> Калькулятор для получения результата. </summary>
    private readonly ShiftCostCalculator _calculator = new();

    /// <summary> Тестируемый сборщик текстов. </summary>
    private readonly CalculationTextFormatter _formatter = new();

    #region Смена и переработка

    /// <summary> Смена ровно по норме: одно слагаемое, без предупреждений и подсказок. </summary>
    [Fact]
    public void DayShift_ExactlyNorm()
    {
        var text = Format(new ShiftInput(ShiftKind.Regular, DayStart, DayStart.AddHours(10)));

        Assert.Equal("смена 24 000 = 24 000 руб.", text.Formula);
        Assert.Equal(["Смена, дневная, норма 10 ч"], text.LineDescriptions);
        Assert.Empty(text.Warnings);
        Assert.Empty(text.Notes);
    }

    /// <summary> Подпись «переработка» только у первого диапазона. </summary>
    [Fact]
    public void Overtime_SecondBand_CaptionOnFirstBandOnly()
    {
        var text = Format(new ShiftInput(ShiftKind.Regular, DayStart, DayStart.AddHours(18.5)));

        Assert.Equal("смена 24 000 + переработка 8 ч по 4 800 + 0,5 ч по 9 600 = 67 200 руб.", text.Formula);
        Assert.Equal(["Смена, дневная, норма 10 ч", "Переработка 1-8 ч", "Переработка 9-14 ч"], text.LineDescriptions);
        Assert.Equal(3, text.FormulaTerms.Count);
        Assert.All(text.FormulaTerms, t => Assert.Null(t.Suffix));
        Assert.Null(text.FormulaTerms[2].Parts.Single().Caption);
    }

    /// <summary> Третий диапазон переработки. </summary>
    [Fact]
    public void Overtime_ThirdBand_Description()
    {
        var text = Format(new ShiftInput(ShiftKind.Regular, DayStart, DayStart.AddHours(25)));

        Assert.Equal("Переработка после 14 ч", text.LineDescriptions[3]);
    }

    #endregion

    #region Двойной тариф

    /// <summary> В праздник смена и переработка объединяются в слагаемое «(…) вдвойне». </summary>
    [Fact]
    public void DoubleTariff_Holiday_GroupedTerm()
    {
        var text = Format(new ShiftInput(ShiftKind.Regular, DayStart, DayStart.AddHours(11), IsHoliday: true));

        Assert.Equal("(смена 24 000 + переработка 1 ч по 4 800) вдвойне = 57 600 руб.", text.Formula);
        Assert.Equal("Двойной тариф: праздник", text.LineDescriptions[^1]);

        var term = Assert.Single(text.FormulaTerms);
        Assert.Equal("вдвойне", term.Suffix);
        Assert.Equal(
            [new FormulaPart("смена", "24 000"), new FormulaPart("переработка", "1 ч по 4 800")],
            term.Parts);
    }

    #endregion

    #region Виды работ

    /// <summary> Короткая погрузка: половина ставки. </summary>
    [Fact]
    public void Loading_HalfShift()
    {
        var text = Format(new ShiftInput(ShiftKind.Loading, DayStart, DayStart.AddHours(3)));

        Assert.Equal("погрузка до 4 ч 50% от 24 000 = 12 000 руб.", text.Formula);
        Assert.Equal(["Погрузка до 4 ч, половина ставки"], text.LineDescriptions);
    }

    /// <summary> Длинная погрузка и техосмотр называются по виду работ. </summary>
    /// <param name="kind"> Вид работ. </param>
    /// <param name="description"> Ожидаемое описание базовой смены. </param>
    /// <param name="formula"> Ожидаемая формула. </param>
    [Theory]
    [InlineData(ShiftKind.Loading, "Погрузка дольше 4 ч, дневная, норма 10 ч", "погрузка дольше 4 ч 24 000 = 24 000 руб.")]
    [InlineData(ShiftKind.TechRecce, "Техосмотр, дневная, норма 10 ч", "техосмотр 24 000 = 24 000 руб.")]
    public void Kind_TitleInDescriptionAndFormula(ShiftKind kind, string description, string formula)
    {
        var text = Format(new ShiftInput(kind, DayStart, DayStart.AddHours(10)));

        Assert.Equal([description], text.LineDescriptions);
        Assert.Equal(formula, text.Formula);
    }

    #endregion

    #region Отмена

    /// <summary> Тексты компенсации за отмену. </summary>
    /// <param name="reason"> Причина отмены. </param>
    /// <param name="noticeHours"> За сколько часов пришло уведомление. </param>
    /// <param name="arrived"> Персонал прибыл на площадку? </param>
    /// <param name="description"> Ожидаемое описание. </param>
    /// <param name="formula"> Ожидаемая формула. </param>
    [Theory]
    [InlineData(CancellationReason.Weather, 1.5, false, "Отмена: погода, предупредили за 1,5 ч",
        "отмена 50% от 24 000 = 12 000 руб.")]
    [InlineData(CancellationReason.Other, 7, false, "Отмена: другая причина, предупредили за 7 ч",
        "отмена 0 = 0 руб.")]
    [InlineData(CancellationReason.Other, 0, true, "Отмена: персонал уже на площадке",
        "отмена 100% от 24 000 = 24 000 руб.")]
    public void Cancellation_Texts(CancellationReason reason, double noticeHours, bool arrived,
        string description, string formula)
    {
        var text = Format(new CalculationInput(
            GafferRates,
            new ShiftInput(ShiftKind.Regular, DayStart, null),
            new CancellationInput(reason, (decimal)noticeHours, arrived)));

        Assert.Equal([description], text.LineDescriptions);
        Assert.Equal(formula, text.Formula);
    }

    #endregion

    #region Разрыв, выплаты и подсказки

    /// <summary> Отдых меньше 5 ч: строка разрыва и предупреждение. </summary>
    [Fact]
    public void Break_LessThanFiveHours_Warning()
    {
        var text = Format(new ShiftInput(ShiftKind.Regular, DayStart, DayStart.AddHours(10),
            PreviousShiftEnd: DayStart.AddHours(-4)));

        Assert.Equal("Разрыв: отдых 4 ч вместо 10", text.LineDescriptions[^1]);
        Assert.Equal("смена 24 000 + разрыв 6 ч по 5 000 = 54 000 руб.", text.Formula);
        Assert.Equal(["Отдых между сменами 4 ч, меньше 5 ч. Профсоюз это запрещает, но сумма посчитана."],
            text.Warnings);
    }

    /// <summary> Фиксированные выплаты: полная ставка представителя и доставка грипа. </summary>
    [Fact]
    public void Extras_Texts()
    {
        var text = Format(new CalculationInput(
            GafferRates,
            new ShiftInput(ShiftKind.Regular, DayStart, DayStart.AddHours(10)),
            Extras: new ExtrasInput(LoadingRepresentative.Both, true)));

        Assert.Equal(
            ["Смена, дневная, норма 10 ч", "Представитель: погрузка и разгрузка", "Доставка грипа, без транспорта"],
            text.LineDescriptions);
        Assert.Equal("смена 24 000 + представитель 16 800 + доставка грипа 32 000 = 72 800 руб.", text.Formula);
    }

    /// <summary> Все основания для такси перечисляются через запятую. </summary>
    [Fact]
    public void Taxi_AllReasons()
    {
        var start = new DateTime(2026, 11, 20, 4, 0, 0);

        var text = Format(new ShiftInput(ShiftKind.Regular, start, start.AddHours(21)));

        Assert.Equal(
            ["Положено такси: вызов до 6:30, окончание после 23:30, смена дольше 20 ч. " +
             "Оплачивается по факту и в сумму не входит."],
            text.Notes);
    }

    /// <summary> Пример из документации: тексты расшифровки, формула и подсказка о такси. </summary>
    [Fact]
    public void DocExample_TextsUsePlainWords()
    {
        var start = new DateTime(2026, 11, 20, 20, 0, 0);

        var text = Format(new CalculationInput(
            GafferRates,
            new ShiftInput(ShiftKind.Regular, start, start.AddHours(16.5), LunchMode.Running,
                ConsecutiveDayNumber: 7, PreviousShiftEnd: start.AddHours(-8)),
            Extras: new ExtrasInput(LoadingRepresentative.Loading, false)));

        Assert.Equal(
            "(смена 24 000 + переработка 8 ч по 4 800 + 0,5 ч по 9 600) вдвойне + разрыв 2 ч по 5 000 " +
            "+ представитель 50% от 16 800 = 152 800 руб.",
            text.Formula);
        Assert.Equal(
            [
                "Смена, ночная, норма 8 ч", "Переработка 1-8 ч", "Переработка 9-14 ч",
                "Двойной тариф: 7-й день подряд", "Разрыв: отдых 8 ч вместо 10", "Представитель: погрузка",
            ],
            text.LineDescriptions);
        Assert.Equal(["Положено такси: окончание после 23:30. Оплачивается по факту и в сумму не входит."],
            text.Notes);
    }

    #endregion

    /// <summary> Считает смену Gaffer без отмены и доплат и собирает тексты. </summary>
    /// <param name="shift"> Параметры смены. </param>
    /// <returns> Тексты результата. </returns>
    private CalculationText Format(ShiftInput shift) => Format(new CalculationInput(GafferRates, shift));

    /// <summary> Считает смену и собирает тексты. </summary>
    /// <param name="input"> Входные данные расчёта. </param>
    /// <returns> Тексты результата. </returns>
    private CalculationText Format(CalculationInput input) => _formatter.Format(input, _calculator.Calculate(input));
}
