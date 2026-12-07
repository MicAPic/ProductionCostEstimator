using System.Net;

namespace ProductionCostEstimator.Tests.Api;

/// <summary> Интеграционные тесты страницы сметы. </summary>
/// <param name="factory"> Хост приложения. </param>
public class HomePageTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    /// <summary> HTTP-клиент тестового хоста. </summary>
    private readonly HttpClient _client = factory.CreateClient();

    /// <summary> Главная страница показывает роли из seed со ставками действующей сетки. </summary>
    [Fact]
    public async Task Index_RendersRolesWithRates()
    {
        var response = await _client.GetAsync("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Смета смены", html);
        Assert.Contains("data-value=\"Gaffer\"", html);
        Assert.Contains("data-value=\"LightingTechnician\"", html);
        Assert.Contains("24 000", html);
        Assert.Contains("Ставки профсоюза с 1 мая 2026", html);
        Assert.Contains("/js/estimator.js", html);
    }
}
