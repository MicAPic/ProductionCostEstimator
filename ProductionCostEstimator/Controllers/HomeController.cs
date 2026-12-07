using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using ProductionCostEstimator.Models;
using ProductionCostEstimator.Services;

namespace ProductionCostEstimator.Controllers;

/// <summary> Страницы приложения. </summary>
/// <param name="rateCards"> Провайдер тарифных сеток. </param>
public class HomeController(RateCardProvider rateCards) : Controller
{
    /// <summary> Страница сметы смены. </summary>
    /// <param name="ct"> Токен отмены. </param>
    /// <returns> Страница с ролями и ставками сетки, действующей сегодня. </returns>
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var roles = await rateCards.GetRolesAsync(ct);
        var card = await rateCards.GetEffectiveAsync(DateOnly.FromDateTime(DateTime.Today), ct)
                   ?? await rateCards.GetLatestAsync(ct);
        var baseShifts = card?.RoleRates.ToDictionary(r => r.RoleId, r => r.BaseShift) ?? [];

        var model = new EstimatorViewModel(
            roles.Select(r => new EstimatorRole(r.Code, r.Name, baseShifts.TryGetValue(r.Id, out var b) ? b : null))
                .ToList(),
            card?.EffectiveFrom);
        return View(model);
    }

    /// <summary> Страница политики конфиденциальности из шаблона. </summary>
    /// <returns> Страница. </returns>
    public IActionResult Privacy()
    {
        return View();
    }

    /// <summary> Страница ошибки. </summary>
    /// <returns> Страница с идентификатором запроса. </returns>
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
