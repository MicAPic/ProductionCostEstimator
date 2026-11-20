namespace ProductionCostEstimator.Domain;

/// <summary> Источник ставок для расчёта. </summary>
public enum RateSource
{
    /// <summary> Ставки из тарифной сетки профсоюза, действующей на дату смены. </summary>
    Union,

    /// <summary> Собственные ставки пользователя (база и 3 прогрессива). </summary>
    Custom,
}

/// <summary> Вид работ. </summary>
public enum ShiftKind
{
    /// <summary> Обычная рабочая смена. </summary>
    Regular,

    /// <summary> Технический осмотр площадки или освоение объекта. </summary>
    /// <remarks> Оплачивается как полная смена, включая переработки. </remarks>
    TechRecce,

    /// <summary> Погрузочно-разгрузочные работы силами технической группы. </summary>
    Loading,
}

/// <summary> Период смены, определяемый по времени её начала. </summary>
public enum ShiftPeriod
{
    /// <summary> Дневная смена (начало с 04:00 до 15:59). </summary>
    Day,

    /// <summary> Ночная смена (начало с 16:00 до 03:59). </summary>
    Night,
}

/// <summary> Способ организации обеда. </summary>
public enum LunchMode
{
    /// <summary> Часовой перерыв на обед объявлен вовремя. </summary>
    Hourly,

    /// <summary> «Текущий» обед без остановки работ. </summary>
    /// <remarks> Норма смены сокращается на 1 час. </remarks>
    Running,

    /// <summary> Обед не объявлен в течение 8 часов после начала смены. </summary>
    /// <remarks> Норма смены сокращается на 2 часа. </remarks>
    None,
}

/// <summary> Причина отмены работ. </summary>
public enum CancellationReason
{
    /// <summary> Отмена из-за погоды (weather day). </summary>
    Weather,

    /// <summary> Все остальные случаи. </summary>
    Other,
}

/// <summary> Оплата представителя технической группы при погрузке сторонними силами. </summary>
public enum LoadingRepresentative
{
    /// <summary> Представитель не привлекался. </summary>
    None,

    /// <summary> Только погрузка (50% ставки). </summary>
    Loading,

    /// <summary> Только разгрузка (50% ставки). </summary>
    Unloading,

    /// <summary> Погрузка и разгрузка (100% ставки). </summary>
    Both,
}
