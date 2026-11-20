namespace ProductionCostEstimator.Calculation;

/// <summary> Округление рабочего времени по правилам профсоюза. </summary>
public static class TimeRounding
{
    /// <summary> Округляет интервал вверх до ближайших 0,5 часа. </summary>
    /// <remarks> 1–30 мин — полчаса, 31–60 мин — час. Секунды отбрасываются. </remarks>
    /// <param name="duration"> Интервал времени. </param>
    /// <returns> Часы, кратные 0,5; для интервала ≤ 0 — 0. </returns>
    public static decimal RoundUpToHalfHours(TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero) return 0m;

        var minutes = (long)Math.Floor(duration.TotalMinutes);
        if (minutes == 0) return 0m;

        var halfHours = (minutes + 29) / 30;
        return halfHours * 0.5m;
    }

    /// <summary> Переводит интервал в часы для отображения. </summary>
    /// <param name="duration"> Интервал времени. </param>
    /// <returns> Количество часов с точностью до 2 знаков. </returns>
    public static decimal ToHours(TimeSpan duration) =>
        Math.Round((decimal)duration.TotalMinutes / 60m, 2, MidpointRounding.AwayFromZero);
}
