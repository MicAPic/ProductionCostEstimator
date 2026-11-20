namespace ProductionCostEstimator.Domain;

/// <summary> Специальность технической группы (Gaffer, Key Grip и т. д.). </summary>
public class Role
{
    /// <summary> Идентификатор роли. </summary>
    public int Id { get; set; }

    /// <summary> Стабильный код роли для API. </summary>
    /// <remarks> Например, <c>Gaffer</c> или <c>LightingTechnician</c>. </remarks>
    public required string Code { get; set; }

    /// <summary> Отображаемое название роли. </summary>
    public required string Name { get; set; }

    /// <summary> Порядок сортировки в списках. </summary>
    public int SortOrder { get; set; }
}
