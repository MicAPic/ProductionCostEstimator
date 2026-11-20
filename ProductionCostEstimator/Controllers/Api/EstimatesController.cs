using Microsoft.AspNetCore.Mvc;
using ProductionCostEstimator.Contracts;
using ProductionCostEstimator.Services;

namespace ProductionCostEstimator.Controllers.Api;

/// <summary> Расчёт стоимости смены. </summary>
/// <remarks> Stateless: ничего не сохраняет. </remarks>
/// <param name="estimates"> Сервис расчёта смет. </param>
[ApiController]
[Route("api/estimates")]
[Produces("application/json")]
public sealed class EstimatesController(EstimateService estimates) : ControllerBase
{
    /// <summary> Рассчитывает стоимость одной смены одного специалиста с расшифровкой. </summary>
    /// <param name="request"> Запрос расчёта. </param>
    /// <param name="ct"> Токен отмены. </param>
    /// <returns> Результат расчёта или 400 с ошибками валидации. </returns>
    [HttpPost("calculate")]
    [ProducesResponseType<CalculateResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CalculateResponse>> Calculate([FromBody] CalculateRequest request,
        CancellationToken ct)
    {
        try
        {
            return await estimates.CalculateAsync(request, ct);
        }
        catch (EstimateValidationException ex)
        {
            return ValidationProblem(new ValidationProblemDetails(ex.Errors));
        }
    }
}
