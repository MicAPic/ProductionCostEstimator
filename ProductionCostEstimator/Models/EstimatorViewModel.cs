namespace ProductionCostEstimator.Models;

/// <summary> Данные страницы сметы: роли и действующая сетка профсоюза. </summary>
/// <param name="Roles"> Роли с базовой ставкой за смену по действующей сетке. </param>
/// <param name="RateCardEffectiveFrom"> Дата вступления действующей сетки в силу, если сетка есть. </param>
public sealed record EstimatorViewModel(IReadOnlyList<EstimatorRole> Roles, DateOnly? RateCardEffectiveFrom);

/// <summary> Роль на странице сметы. </summary>
/// <param name="Code"> Код роли. </param>
/// <param name="Name"> Отображаемое название. </param>
/// <param name="BaseShift"> Базовая ставка за смену по действующей сетке, если она есть. </param>
public sealed record EstimatorRole(string Code, string Name, decimal? BaseShift);
