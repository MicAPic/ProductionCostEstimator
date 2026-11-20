using ProductionCostEstimator.Calculation;

namespace ProductionCostEstimator.Tests.Calculation;

/// <summary> Тесты округления времени по правилам профсоюза. </summary>
public class TimeRoundingTests
{
    /// <summary> От 1 до 30 минут — полчаса, от 31 до 60 — час. </summary>
    /// <param name="minutes"> Интервал в минутах. </param>
    /// <param name="expectedHours"> Ожидаемое количество часов. </param>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0.5)]
    [InlineData(30, 0.5)]
    [InlineData(31, 1)]
    [InlineData(60, 1)]
    [InlineData(61, 1.5)]
    [InlineData(90, 1.5)]
    [InlineData(91, 2)]
    [InlineData(-15, 0)]
    public void RoundUpToHalfHours_RoundsUpToHalfHour(int minutes, decimal expectedHours) =>
        Assert.Equal(expectedHours, TimeRounding.RoundUpToHalfHours(TimeSpan.FromMinutes(minutes)));

    /// <summary> Неполная минута не считается переработкой. </summary>
    [Fact]
    public void RoundUpToHalfHours_IgnoresSeconds() =>
        Assert.Equal(0m, TimeRounding.RoundUpToHalfHours(TimeSpan.FromSeconds(59)));
}
