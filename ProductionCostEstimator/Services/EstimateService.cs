using System.Globalization;
using ProductionCostEstimator.Calculation;
using ProductionCostEstimator.Contracts;
using ProductionCostEstimator.Domain;
using ProductionCostEstimator.Resources;

namespace ProductionCostEstimator.Services;

/// <summary> Ошибки входных данных, которые нельзя проверить атрибутами модели. </summary>
/// <param name="errors"> Ошибки, сгруппированные по полям запроса. </param>
public sealed class EstimateValidationException(IDictionary<string, string[]> errors)
    : Exception("Estimate request is invalid.")
{
    /// <summary> Ошибки, сгруппированные по полям запроса. </summary>
    public IDictionary<string, string[]> Errors { get; } = errors;
}

/// <summary> Сервис расчёта смет. </summary>
/// <remarks> Валидация, выбор ставок, вызов <see cref="ShiftCostCalculator" />. </remarks>
/// <param name="rateCards"> Провайдер тарифных сеток. </param>
/// <param name="calculator"> Калькулятор стоимости смены. </param>
/// <param name="textFormatter"> Сборщик текстов результата расчёта. </param>
public sealed class EstimateService(
    RateCardProvider rateCards,
    ShiftCostCalculator calculator,
    CalculationTextFormatter textFormatter)
{
    /// <summary> Максимальная допустимая длительность смены. </summary>
    public static readonly TimeSpan MaxShiftDuration = TimeSpan.FromHours(48);

    /// <summary> Рассчитывает стоимость смены по запросу. </summary>
    /// <param name="request"> Запрос расчёта. </param>
    /// <param name="ct"> Токен отмены. </param>
    /// <returns> Результат расчёта с расшифровкой. </returns>
    /// <exception cref="EstimateValidationException"> Запрос не прошёл проверку. </exception>
    public async Task<CalculateResponse> CalculateAsync(CalculateRequest request, CancellationToken ct = default)
    {
        var errors = new Dictionary<string, string[]>();
        var shift = request.Shift!;
        var start = shift.Start!.Value;

        if (request.Cancellation is null) ValidateShiftTimes(shift, start, errors);

        if (request.RateSource == RateSource.Custom && request.CustomRates is null)
            errors["customRates"] = [ValidationMessages.CustomRatesRequired];

        var role = await rateCards.FindRoleAsync(request.RoleCode, ct);
        if (role is null)
            errors["roleCode"] = [Message(ValidationMessages.UnknownRole, request.RoleCode)];

        var shiftDate = DateOnly.FromDateTime(start);
        var card = await rateCards.GetEffectiveAsync(shiftDate, ct);
        // Для своих ставок сетка нужна только ради «разрыва» и фиксированных выплат.
        if (card is null && request.RateSource == RateSource.Custom) card = await rateCards.GetLatestAsync(ct);
        if (card is null)
            errors["shift.start"] = [Message(ValidationMessages.NoRateCard, shiftDate)];

        if (errors.Count > 0) throw new EstimateValidationException(errors);

        var rates = BuildRateSet(request, card!, role!);

        var input = new CalculationInput(
            rates,
            new ShiftInput(shift.Kind, start, shift.End, shift.Lunch, shift.IsHoliday,
                shift.ConsecutiveDayNumber, shift.PreviousShiftEnd),
            request.Cancellation is { } c
                ? new CancellationInput(c.Reason, c.NoticeHoursBefore, c.CrewArrivedOnTime)
                : null,
            request.Extras is { } x
                ? new ExtrasInput(x.LoadingRepresentative, x.GripDelivery)
                : null);
        var result = calculator.Calculate(input);
        var text = textFormatter.Format(input, result);
        var lines = result.Lines
            .Zip(text.LineDescriptions, (l, description) =>
                new BreakdownLineDto(l.Code, description, l.Quantity, l.UnitPrice, l.Amount))
            .ToList();

        return new CalculateResponse(
            new RoleDto(role!.Code, role.Name),
            request.RateSource,
            new RateCardSummaryDto(card!.Id, card.Name, card.EffectiveFrom),
            result.ShiftPeriod,
            result.NormHours,
            result.WorkedHours,
            result.OvertimeHours,
            lines,
            result.Multiplier,
            result.Total,
            text.Formula,
            text.FormulaTerms,
            text.Warnings,
            text.Notes);
    }

    /// <summary> Проверяет время начала и окончания неотменённой смены. </summary>
    /// <param name="shift"> Параметры смены. </param>
    /// <param name="start"> Начало смены. </param>
    /// <param name="errors"> Ошибки для дополнения. </param>
    private static void ValidateShiftTimes(ShiftDto shift, DateTime start, Dictionary<string, string[]> errors)
    {
        if (shift.End is not { } end)
            errors["shift.end"] = [ValidationMessages.ShiftEndRequired];
        else if (end <= start)
            errors["shift.end"] = [ValidationMessages.ShiftEndBeforeStart];
        else if (end - start > MaxShiftDuration)
            errors["shift.end"] = [Message(ValidationMessages.ShiftTooLong, MaxShiftDuration.TotalHours)];

        if (shift.PreviousShiftEnd is { } previousEnd && previousEnd > start)
            errors["shift.previousShiftEnd"] = [ValidationMessages.PreviousShiftEndAfterStart];
    }

    /// <summary> Собирает набор ставок для расчёта. </summary>
    /// <param name="request"> Запрос расчёта. </param>
    /// <param name="card"> Тарифная сетка, действующая на дату смены. </param>
    /// <param name="role"> Роль специалиста. </param>
    /// <returns> Набор ставок. </returns>
    /// <exception cref="EstimateValidationException"> В сетке нет ставок для роли. </exception>
    private static RateSet BuildRateSet(CalculateRequest request, RateCard card, Role role)
    {
        if (request.RateSource == RateSource.Custom)
        {
            var custom = request.CustomRates!;
            return new RateSet(custom.BaseShift, custom.Overtime1, custom.Overtime2, custom.Overtime3,
                custom.BreakRatePerHour ?? card.BreakRatePerHour,
                card.LoadingRepresentativeFee,
                card.GripDeliveryFee);
        }

        var roleRate = card.RoleRates.FirstOrDefault(r => r.RoleId == role.Id)
                       ?? throw new EstimateValidationException(new Dictionary<string, string[]>
                       {
                           ["roleCode"] = [Message(ValidationMessages.RoleMissingInRateCard, card.Name, role.Code)],
                       });

        return new RateSet(roleRate.BaseShift, roleRate.Overtime1, roleRate.Overtime2, roleRate.Overtime3,
            card.BreakRatePerHour,
            card.LoadingRepresentativeFee,
            card.GripDeliveryFee);
    }

    /// <summary> Подставляет аргументы в шаблон сообщения из ресурсов. </summary>
    /// <param name="template"> Шаблон с местами подстановки <c>{0}</c>, <c>{1}</c>… </param>
    /// <param name="args"> Аргументы. </param>
    /// <returns> Готовое сообщение. </returns>
    private static string Message(string template, params object[] args) =>
        string.Format(CultureInfo.CurrentUICulture, template, args);
}
