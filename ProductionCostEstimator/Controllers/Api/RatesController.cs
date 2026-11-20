using Microsoft.AspNetCore.Mvc;
using ProductionCostEstimator.Contracts;
using ProductionCostEstimator.Domain;
using ProductionCostEstimator.Services;

namespace ProductionCostEstimator.Controllers.Api;

/// <summary> Справочники: роли и тарифные сетки профсоюза. </summary>
/// <param name="rateCards"> Провайдер тарифных сеток. </param>
[ApiController]
[Route("api")]
[Produces("application/json")]
public sealed class RatesController(RateCardProvider rateCards) : ControllerBase
{
    /// <summary> Возвращает список ролей осветительного цеха. </summary>
    /// <param name="ct"> Токен отмены. </param>
    /// <returns> Роли в порядке сортировки. </returns>
    [HttpGet("roles")]
    public async Task<IReadOnlyList<RoleDto>> GetRoles(CancellationToken ct) =>
        (await rateCards.GetRolesAsync(ct)).Select(r => new RoleDto(r.Code, r.Name)).ToList();

    /// <summary> Возвращает все версии тарифных сеток. </summary>
    /// <param name="ct"> Токен отмены. </param>
    /// <returns> Сетки от новых к старым. </returns>
    [HttpGet("rate-cards")]
    public async Task<IReadOnlyList<RateCardSummaryDto>> GetRateCards(CancellationToken ct) =>
        (await rateCards.GetRateCardsAsync(ct))
        .Select(c => new RateCardSummaryDto(c.Id, c.Name, c.EffectiveFrom))
        .ToList();

    /// <summary> Возвращает сетку, действующую на дату. </summary>
    /// <param name="date"> Дата. По умолчанию — сегодня. </param>
    /// <param name="ct"> Токен отмены. </param>
    /// <returns> Сетка со ставками или 404, если на дату нет действующей сетки. </returns>
    [HttpGet("rate-cards/current")]
    [ProducesResponseType<RateCardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RateCardDto>> GetCurrent([FromQuery] DateOnly? date, CancellationToken ct)
    {
        var card = await rateCards.GetEffectiveAsync(date ?? DateOnly.FromDateTime(DateTime.Today), ct);
        return card is null ? NotFound() : ToDto(card);
    }

    /// <summary> Возвращает сетку по идентификатору. </summary>
    /// <param name="id"> Идентификатор сетки. </param>
    /// <param name="ct"> Токен отмены. </param>
    /// <returns> Сетка со ставками или 404. </returns>
    [HttpGet("rate-cards/{id:int}")]
    [ProducesResponseType<RateCardDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RateCardDto>> GetById(int id, CancellationToken ct)
    {
        var card = await rateCards.GetByIdAsync(id, ct);
        return card is null ? NotFound() : ToDto(card);
    }

    /// <summary> Преобразует сетку в DTO. </summary>
    /// <param name="card"> Сетка с загруженными ставками и ролями. </param>
    /// <returns> DTO сетки. </returns>
    private static RateCardDto ToDto(RateCard card) => new(
        card.Id,
        card.Name,
        card.EffectiveFrom,
        card.BreakRatePerHour,
        card.LoadingRepresentativeFee,
        card.GripDeliveryFee,
        card.RoleRates
            .Select(r => new RoleRateDto(r.Role!.Code, r.Role.Name, r.BaseShift, r.Overtime1, r.Overtime2, r.Overtime3))
            .ToList());
}
