using ProductionCostEstimator.Calculation;
using ProductionCostEstimator.Domain;

namespace ProductionCostEstimator.Tests.Calculation;

/// <summary> Сценарии расчёта стоимости смены по ставкам Gaffer из сетки от 01.05.2026. </summary>
/// <remarks> Ожидаемые суммы посчитаны вручную по документу профсоюза. </remarks>
public class ShiftCostCalculatorTests
{
    /// <summary> Ставки Gaffer из сетки 2026. </summary>
    private static readonly RateSet GafferRates = new(24_000m, 4_800m, 9_600m, 19_200m, 5_000m, 16_800m, 32_000m);

    /// <summary> Начало дневной смены по умолчанию. </summary>
    private static readonly DateTime DayStart = new(2026, 11, 20, 9, 0, 0);

    /// <summary> Тестируемый калькулятор. </summary>
    private readonly ShiftCostCalculator _calculator = new();

    #region Базовая смена и переработка

    /// <summary> Дневная смена ровно 10 часов оплачивается только базовой ставкой. </summary>
    [Fact]
    public void DayShift_ExactlyNorm_OnlyBaseShift()
    {
        var result = CalculateRegular(DayStart, TimeSpan.FromHours(10));

        Assert.Equal(ShiftPeriod.Day, result.ShiftPeriod);
        Assert.Equal(10m, result.NormHours);
        Assert.Equal(0m, result.OvertimeHours);
        Assert.Equal(24_000m, result.Total);
        Assert.Equal("смена 24 000 = 24 000 руб.", result.Formula);
        Assert.Empty(result.Warnings);
        Assert.Empty(result.Notes);
    }

    /// <summary> Переработка округляется вверх до получаса. </summary>
    /// <param name="extraMinutes"> Минуты сверх нормы. </param>
    /// <param name="expectedOvertime"> Ожидаемые оплачиваемые часы переработки. </param>
    /// <param name="expectedTotal"> Ожидаемая сумма. </param>
    [Theory]
    [InlineData(1, 0.5, 26_400)]
    [InlineData(30, 0.5, 26_400)]
    [InlineData(31, 1, 28_800)]
    [InlineData(60, 1, 28_800)]
    [InlineData(150, 2.5, 36_000)]
    public void DayShift_Overtime_RoundedUpToHalfHour(int extraMinutes, decimal expectedOvertime, decimal expectedTotal)
    {
        var result = CalculateRegular(DayStart, TimeSpan.FromHours(10) + TimeSpan.FromMinutes(extraMinutes));

        Assert.Equal(expectedOvertime, result.OvertimeHours);
        Assert.Equal(expectedTotal, result.Total);
    }

    /// <summary> Границы прогрессивной шкалы: 8, 8.5, 14 и 14.5 часа переработки. </summary>
    /// <param name="overtimeHours"> Часы переработки. </param>
    /// <param name="expectedTotal"> Ожидаемая сумма. </param>
    [Theory]
    [InlineData(8, 62_400)]      // 24 000 + 8 × 4 800
    [InlineData(8.5, 67_200)]    // + 0.5 × 9 600
    [InlineData(14, 120_000)]    // 24 000 + 8 × 4 800 + 6 × 9 600
    [InlineData(14.5, 129_600)]  // + 0.5 × 19 200
    [InlineData(20, 235_200)]    // + 6 × 19 200
    public void Overtime_SplitByProgressiveBands(double overtimeHours, decimal expectedTotal)
    {
        var result = CalculateRegular(DayStart, TimeSpan.FromHours(10 + overtimeHours));

        Assert.Equal(expectedTotal, result.Total);
    }

    /// <summary> Строки расшифровки и формула при переработке во втором диапазоне. </summary>
    [Fact]
    public void Overtime_SecondBand_BreakdownAndFormula()
    {
        var result = CalculateRegular(DayStart, TimeSpan.FromHours(18.5));

        Assert.Collection(result.Lines,
            l => AssertLine(l, LineCodes.BaseShift, 1m, 24_000m),
            l => AssertLine(l, LineCodes.Overtime1, 8m, 38_400m),
            l => AssertLine(l, LineCodes.Overtime2, 0.5m, 4_800m));
        Assert.Equal("смена 24 000 + переработка 8 ч по 4 800 + 0,5 ч по 9 600 = 67 200 руб.", result.Formula);
    }

    /// <summary> Граница дневной и ночной смены определяется по времени начала. </summary>
    /// <param name="hour"> Час начала. </param>
    /// <param name="minute"> Минута начала. </param>
    /// <param name="expected"> Ожидаемый период. </param>
    [Theory]
    [InlineData(3, 59, ShiftPeriod.Night)]
    [InlineData(4, 0, ShiftPeriod.Day)]
    [InlineData(15, 59, ShiftPeriod.Day)]
    [InlineData(16, 0, ShiftPeriod.Night)]
    public void ShiftPeriod_DependsOnStartTime(int hour, int minute, ShiftPeriod expected) =>
        Assert.Equal(expected, ShiftCostCalculator.GetPeriod(new DateTime(2026, 11, 20, hour, minute, 0)));

    /// <summary> Ночная смена: норма 9 часов. </summary>
    [Fact]
    public void NightShift_NormIsNineHours()
    {
        var start = new DateTime(2026, 11, 20, 20, 0, 0);

        var exact = CalculateRegular(start, TimeSpan.FromHours(9));
        var longer = CalculateRegular(start, TimeSpan.FromHours(10));

        Assert.Equal(ShiftPeriod.Night, exact.ShiftPeriod);
        Assert.Equal(24_000m, exact.Total);
        Assert.Equal(1m, longer.OvertimeHours);
        Assert.Equal(28_800m, longer.Total);
    }

    #endregion

    #region Обед

    /// <summary> «Текущий» обед сокращает норму на 1 час, необъявленный — на 2 часа. </summary>
    /// <param name="lunch"> Способ организации обеда. </param>
    /// <param name="expectedNorm"> Ожидаемая норма. </param>
    /// <param name="expectedTotal"> Ожидаемая сумма за 10 часов работы. </param>
    [Theory]
    [InlineData(LunchMode.Hourly, 10, 24_000)]
    [InlineData(LunchMode.Running, 9, 28_800)]
    [InlineData(LunchMode.None, 8, 33_600)]
    public void Lunch_ReducesNorm(LunchMode lunch, decimal expectedNorm, decimal expectedTotal)
    {
        var result = Calculate(new ShiftInput(ShiftKind.Regular, DayStart, DayStart.AddHours(10), lunch));

        Assert.Equal(expectedNorm, result.NormHours);
        Assert.Equal(expectedTotal, result.Total);
    }

    /// <summary> Ночная смена без обеда: норма 7 часов. </summary>
    [Fact]
    public void Lunch_NightShiftWithoutLunch_NormIsSevenHours()
    {
        var start = new DateTime(2026, 11, 20, 20, 0, 0);

        var result = Calculate(new ShiftInput(ShiftKind.Regular, start, start.AddHours(9), LunchMode.None));

        Assert.Equal(7m, result.NormHours);
        Assert.Equal(2m, result.OvertimeHours);
    }

    #endregion

    #region Двойной тариф

    /// <summary> В праздник смена и переработка оплачиваются вдвойне. </summary>
    [Fact]
    public void DoubleTariff_Holiday_DoublesShiftAndOvertime()
    {
        var result = Calculate(new ShiftInput(ShiftKind.Regular, DayStart, DayStart.AddHours(11), IsHoliday: true));

        Assert.Equal(2m, result.Multiplier);
        Assert.Equal(57_600m, result.Total);
        Assert.Equal("(смена 24 000 + переработка 1 ч по 4 800) вдвойне = 57 600 руб.", result.Formula);
    }

    /// <summary> Двойной тариф начинается с 7-го рабочего дня подряд. </summary>
    /// <param name="dayNumber"> Номер рабочего дня подряд. </param>
    /// <param name="expectedTotal"> Ожидаемая сумма. </param>
    [Theory]
    [InlineData(6, 24_000)]
    [InlineData(7, 48_000)]
    [InlineData(8, 48_000)]
    public void DoubleTariff_FromSeventhConsecutiveDay(int dayNumber, decimal expectedTotal)
    {
        var result = Calculate(new ShiftInput(ShiftKind.Regular, DayStart, DayStart.AddHours(10),
            ConsecutiveDayNumber: dayNumber));

        Assert.Equal(expectedTotal, result.Total);
    }

    /// <summary> Разрыв не удваивается двойным тарифом. </summary>
    [Fact]
    public void DoubleTariff_DoesNotDoubleBreak()
    {
        var result = Calculate(new ShiftInput(ShiftKind.Regular, DayStart, DayStart.AddHours(10),
            IsHoliday: true, PreviousShiftEnd: DayStart.AddHours(-8)));

        Assert.Equal(48_000m + 10_000m, result.Total);
    }

    #endregion

    #region Разрыв

    /// <summary> Недостающие до 10 ч часы перерыва — по ставке разрыва. </summary>
    /// <param name="restMinutes"> Перерыв между сменами в минутах. </param>
    /// <param name="expectedBreakHours"> Ожидаемые часы разрыва. </param>
    [Theory]
    [InlineData(600, 0)]
    [InlineData(420, 3)]
    [InlineData(440, 3)]     // 7 ч 20 мин: не хватает 2 ч 40 мин → 3 ч
    [InlineData(450, 2.5)]   // 7 ч 30 мин: не хватает 2 ч 30 мин → 2,5 ч
    [InlineData(360, 4)]
    public void Break_PaysMissingRestHours(int restMinutes, decimal expectedBreakHours)
    {
        var result = Calculate(new ShiftInput(ShiftKind.Regular, DayStart, DayStart.AddHours(10),
            PreviousShiftEnd: DayStart.AddMinutes(-restMinutes)));

        var breakLine = result.Lines.SingleOrDefault(l => l.Code == LineCodes.Break);
        Assert.Equal(expectedBreakHours, breakLine?.Quantity ?? 0m);
        Assert.Equal(24_000m + expectedBreakHours * 5_000m, result.Total);
        Assert.Empty(result.Warnings);
    }

    /// <summary> Перерыв меньше 5 ч — сумма плюс предупреждение. </summary>
    [Fact]
    public void Break_LessThanFiveHours_Warns()
    {
        var result = Calculate(new ShiftInput(ShiftKind.Regular, DayStart, DayStart.AddHours(10),
            PreviousShiftEnd: DayStart.AddHours(-4)));

        Assert.Equal(24_000m + 6 * 5_000m, result.Total);
        Assert.Single(result.Warnings);
    }

    #endregion

    #region Виды работ

    /// <summary> Погрузка до 4 часов включительно — 50% базовой ставки. </summary>
    /// <param name="hours"> Длительность погрузки. </param>
    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    public void Loading_UpToFourHours_HalfBaseShift(int hours)
    {
        var result = Calculate(new ShiftInput(ShiftKind.Loading, DayStart, DayStart.AddHours(hours)));

        Assert.Equal(12_000m, result.Total);
        Assert.Equal(LineCodes.LoadingHalfShift, Assert.Single(result.Lines).Code);
    }

    /// <summary> Погрузка дольше 4 часов считается как полная смена с переработкой. </summary>
    [Fact]
    public void Loading_MoreThanFourHours_AsFullShift()
    {
        var shortLoading = Calculate(new ShiftInput(ShiftKind.Loading, DayStart, DayStart.AddHours(5)));
        var longLoading = Calculate(new ShiftInput(ShiftKind.Loading, DayStart, DayStart.AddHours(11)));

        Assert.Equal(24_000m, shortLoading.Total);
        Assert.Equal(28_800m, longLoading.Total);
    }

    /// <summary> Технический осмотр оплачивается как полная смена с переработкой. </summary>
    [Fact]
    public void TechRecce_AsFullShift()
    {
        var result = Calculate(new ShiftInput(ShiftKind.TechRecce, DayStart, DayStart.AddHours(11)));

        Assert.Equal(28_800m, result.Total);
    }

    #endregion

    #region Отмена

    /// <summary> Компенсация за отмену по причине и сроку уведомления. </summary>
    /// <param name="reason"> Причина отмены. </param>
    /// <param name="noticeHours"> За сколько часов пришло уведомление. </param>
    /// <param name="arrived"> Персонал прибыл на площадку? </param>
    /// <param name="expectedTotal"> Ожидаемая сумма. </param>
    [Theory]
    [InlineData(CancellationReason.Weather, 3, false, 0)]
    [InlineData(CancellationReason.Weather, 2, false, 0)]
    [InlineData(CancellationReason.Weather, 1.5, false, 12_000)]
    [InlineData(CancellationReason.Weather, 0, true, 24_000)]
    [InlineData(CancellationReason.Other, 7, false, 0)]
    [InlineData(CancellationReason.Other, 6, false, 12_000)]
    [InlineData(CancellationReason.Other, 1, false, 12_000)]
    [InlineData(CancellationReason.Other, 0, true, 24_000)]
    public void Cancellation_PaysShareOfBaseShift(CancellationReason reason, double noticeHours, bool arrived,
        decimal expectedTotal)
    {
        var result = _calculator.Calculate(new CalculationInput(
            GafferRates,
            new ShiftInput(ShiftKind.Regular, DayStart, null, IsHoliday: true),
            new CancellationInput(reason, (decimal)noticeHours, arrived)));

        Assert.Equal(expectedTotal, result.Total);
        Assert.Equal(LineCodes.Cancellation, Assert.Single(result.Lines).Code);
    }

    #endregion

    #region Фиксированные выплаты и подсказки

    /// <summary> Фиксированные выплаты добавляются к смене. </summary>
    /// <param name="representative"> Оплата представителя. </param>
    /// <param name="gripDelivery"> Оплачивается доставка грип? </param>
    /// <param name="expectedExtras"> Ожидаемая сумма фиксированных выплат. </param>
    [Theory]
    [InlineData(LoadingRepresentative.Loading, false, 8_400)]
    [InlineData(LoadingRepresentative.Unloading, false, 8_400)]
    [InlineData(LoadingRepresentative.Both, false, 16_800)]
    [InlineData(LoadingRepresentative.None, true, 32_000)]
    [InlineData(LoadingRepresentative.Both, true, 48_800)]
    public void Extras_AddedToTotal(LoadingRepresentative representative, bool gripDelivery, decimal expectedExtras)
    {
        var result = _calculator.Calculate(new CalculationInput(
            GafferRates,
            new ShiftInput(ShiftKind.Regular, DayStart, DayStart.AddHours(10)),
            Extras: new ExtrasInput(representative, gripDelivery)));

        Assert.Equal(24_000m + expectedExtras, result.Total);
    }

    /// <summary> Подсказка о такси при выполнении условий. </summary>
    /// <param name="startHour"> Час начала. </param>
    /// <param name="durationHours"> Длительность смены. </param>
    /// <param name="expectNote"> Ожидается подсказка? </param>
    [Theory]
    [InlineData(9, 10, false)]
    [InlineData(6, 10, true)]
    [InlineData(7, 10, false)]
    [InlineData(13, 10.5, true)]
    [InlineData(4, 21, true)]
    public void TaxiNote_WhenConditionsMet(int startHour, double durationHours, bool expectNote)
    {
        var start = new DateTime(2026, 11, 20, startHour, 0, 0);

        var result = CalculateRegular(start, TimeSpan.FromHours(durationHours));

        Assert.Equal(expectNote, result.Notes.Count > 0);
    }

    /// <summary> Свои ставки из примера бота: 20000, 2000, 3000, 3000. </summary>
    [Fact]
    public void CustomRates_FromBotExample()
    {
        var rates = new RateSet(20_000m, 2_000m, 3_000m, 3_000m, 5_000m, 16_800m, 32_000m);

        var result = _calculator.Calculate(new CalculationInput(
            rates, new ShiftInput(ShiftKind.Regular, DayStart, DayStart.AddHours(19))));

        Assert.Equal(20_000m + 8 * 2_000m + 1 * 3_000m, result.Total);
    }

    /// <summary> Пример из документации: тексты расшифровки, формула и подсказка о такси. </summary>
    [Fact]
    public void DocExample_TextsUsePlainWords()
    {
        var start = new DateTime(2026, 11, 20, 20, 0, 0);
        var result = _calculator.Calculate(new CalculationInput(
            GafferRates,
            new ShiftInput(ShiftKind.Regular, start, start.AddHours(16.5), LunchMode.Running,
                ConsecutiveDayNumber: 7, PreviousShiftEnd: start.AddHours(-8)),
            Extras: new ExtrasInput(LoadingRepresentative.Loading, false)));

        Assert.Equal(152_800m, result.Total);
        Assert.Equal(
            "(смена 24 000 + переработка 8 ч по 4 800 + 0,5 ч по 9 600) вдвойне + разрыв 2 ч по 5 000 " +
            "+ представитель 50% от 16 800 = 152 800 руб.",
            result.Formula);
        Assert.Equal(
            [
                "Смена, ночная, норма 8 ч", "Переработка 1-8 ч", "Переработка 9-14 ч",
                "Двойной тариф: 7-й день подряд", "Разрыв: отдых 8 ч вместо 10", "Представитель: погрузка",
            ],
            result.Lines.Select(l => l.Description));
        Assert.Equal(["Положено такси: окончание после 23:30. Оплачивается по факту и в сумму не входит."],
            result.Notes);
    }

    #endregion

    /// <summary> Считает обычную смену Gaffer с часовым обедом. </summary>
    /// <param name="start"> Начало смены. </param>
    /// <param name="duration"> Длительность смены. </param>
    /// <returns> Результат расчёта. </returns>
    private CalculationResult CalculateRegular(DateTime start, TimeSpan duration) =>
        Calculate(new ShiftInput(ShiftKind.Regular, start, start + duration));

    /// <summary> Считает смену Gaffer без отмены и доплат. </summary>
    /// <param name="shift"> Параметры смены. </param>
    /// <returns> Результат расчёта. </returns>
    private CalculationResult Calculate(ShiftInput shift) =>
        _calculator.Calculate(new CalculationInput(GafferRates, shift));

    /// <summary> Проверяет строку расшифровки. </summary>
    /// <param name="line"> Строка расшифровки. </param>
    /// <param name="code"> Ожидаемый код. </param>
    /// <param name="quantity"> Ожидаемое количество. </param>
    /// <param name="amount"> Ожидаемая сумма. </param>
    private static void AssertLine(BreakdownLine line, string code, decimal quantity, decimal amount)
    {
        Assert.Equal(code, line.Code);
        Assert.Equal(quantity, line.Quantity);
        Assert.Equal(amount, line.Amount);
    }
}
