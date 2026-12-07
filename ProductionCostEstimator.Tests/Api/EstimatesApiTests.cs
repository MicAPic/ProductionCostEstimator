using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ProductionCostEstimator.Tests.Api;

/// <summary> Интеграционные тесты API: миграции, seed, справочники и расчёт. </summary>
/// <param name="factory"> Хост приложения. </param>
public class EstimatesApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    /// <summary> HTTP-клиент тестового хоста. </summary>
    private readonly HttpClient _client = factory.CreateClient();

    /// <summary> Seed содержит 6 ролей осветительного цеха. </summary>
    [Fact]
    public async Task GetRoles_ReturnsSeededRoles()
    {
        var roles = await GetJsonAsync("/api/roles");

        Assert.Equal(6, roles.GetArrayLength());
        Assert.Equal("Gaffer", roles[0].GetProperty("code").GetString());
    }

    /// <summary> На дату после 01.05.2026 действует сетка 2026 года. </summary>
    [Fact]
    public async Task GetCurrentRateCard_ReturnsRates2026()
    {
        var card = await GetJsonAsync("/api/rate-cards/current?date=2026-11-20");

        Assert.Equal("2026-05-01", card.GetProperty("effectiveFrom").GetString());
        Assert.Equal(5_000m, card.GetProperty("breakRatePerHour").GetDecimal());
        var gaffer = card.GetProperty("roles")[0];
        Assert.Equal(24_000m, gaffer.GetProperty("baseShift").GetDecimal());
    }

    /// <summary> До 01.05.2026 действующей сетки нет. </summary>
    [Fact]
    public async Task GetCurrentRateCard_BeforeFirstCard_NotFound()
    {
        var response = await _client.GetAsync("/api/rate-cards/current?date=2026-04-30");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary> Расчёт по ставкам профсоюза: Gaffer, 11 часов, разрыв 3 часа. </summary>
    [Fact]
    public async Task Calculate_Union_ReturnsTotalAndBreakdown()
    {
        var response = await _client.PostAsJsonAsync("/api/estimates/calculate", new
        {
            roleCode = "Gaffer",
            shift = new
            {
                start = "2026-11-20T09:00",
                end = "2026-11-20T20:00",
                previousShiftEnd = "2026-11-20T02:00",
            },
            extras = new { gripDelivery = true },
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await ReadJsonAsync(response);
        Assert.Equal(24_000m + 4_800m + 15_000m + 32_000m, result.GetProperty("total").GetDecimal());
        Assert.Equal("Day", result.GetProperty("shiftPeriod").GetString());
        Assert.Equal("Union", result.GetProperty("rateSource").GetString());
        Assert.Equal(4, result.GetProperty("lines").GetArrayLength());
        Assert.Equal("смена 24 000 + переработка 1 ч по 4 800 + разрыв 3 ч по 5 000 + доставка грипа 32 000 = 75 800 руб.",
            result.GetProperty("formula").GetString());
        Assert.Equal("Смена, дневная, норма 10 ч",
            result.GetProperty("lines")[0].GetProperty("description").GetString());
        var firstTerm = result.GetProperty("formulaTerms")[0];
        Assert.Equal("смена", firstTerm.GetProperty("parts")[0].GetProperty("caption").GetString());
        Assert.Equal("24 000", firstTerm.GetProperty("parts")[0].GetProperty("value").GetString());
    }

    /// <summary> Расчёт по своим ставкам. </summary>
    [Fact]
    public async Task Calculate_Custom_UsesCustomRates()
    {
        var response = await _client.PostAsJsonAsync("/api/estimates/calculate", new
        {
            roleCode = "LightingTechnician",
            rateSource = "Custom",
            customRates = new { baseShift = 20_000, overtime1 = 2_000, overtime2 = 3_000, overtime3 = 3_000 },
            shift = new { start = "2026-11-20T09:00", end = "2026-11-20T21:00" },
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await ReadJsonAsync(response);
        Assert.Equal(24_000m, result.GetProperty("total").GetDecimal());
    }

    /// <summary> Отменённая смена не требует окончания. </summary>
    [Fact]
    public async Task Calculate_Cancelled_WithoutEnd()
    {
        var response = await _client.PostAsJsonAsync("/api/estimates/calculate", new
        {
            roleCode = "KeyGrip",
            shift = new { start = "2026-11-20T09:00" },
            cancellation = new { reason = "Weather", noticeHoursBefore = 1 },
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await ReadJsonAsync(response);
        Assert.Equal(8_400m, result.GetProperty("total").GetDecimal());
    }

    /// <summary> Ошибки валидации возвращаются как 400 с указанием поля. </summary>
    /// <param name="field"> Поле с ошибкой. </param>
    /// <param name="roleCode"> Код роли. </param>
    /// <param name="rateSource"> Источник ставок. </param>
    /// <param name="start"> Начало смены. </param>
    /// <param name="end"> Окончание смены. </param>
    [Theory]
    [InlineData("roleCode", "Director", "Union", "2026-11-20T09:00", "2026-11-20T19:00")]
    [InlineData("customRates", "Gaffer", "Custom", "2026-11-20T09:00", "2026-11-20T19:00")]
    [InlineData("shift.end", "Gaffer", "Union", "2026-11-20T09:00", null)]
    [InlineData("shift.end", "Gaffer", "Union", "2026-11-20T09:00", "2026-11-20T08:00")]
    [InlineData("shift.start", "Gaffer", "Union", "2026-04-20T09:00", "2026-04-20T19:00")]
    public async Task Calculate_InvalidRequest_BadRequest(string field, string roleCode, string rateSource,
        string start, string? end)
    {
        var response = await _client.PostAsJsonAsync("/api/estimates/calculate", new
        {
            roleCode,
            rateSource,
            shift = new { start, end },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ReadJsonAsync(response);
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _),
            $"Expected validation error for '{field}', got: {problem}");
    }

    /// <summary> Выполняет GET-запрос и разбирает JSON-ответ. </summary>
    /// <param name="url"> Адрес запроса. </param>
    /// <returns> Корневой элемент JSON. </returns>
    private async Task<JsonElement> GetJsonAsync(string url)
    {
        var response = await _client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        return await ReadJsonAsync(response);
    }

    /// <summary> Разбирает JSON-ответ. </summary>
    /// <param name="response"> HTTP-ответ. </param>
    /// <returns> Корневой элемент JSON. </returns>
    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).Clone();
}
