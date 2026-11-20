using Microsoft.EntityFrameworkCore;
using ProductionCostEstimator.Data;
using ProductionCostEstimator.Domain;

namespace ProductionCostEstimator.Services;

/// <summary> Чтение ролей и тарифных сеток из БД. </summary>
/// <param name="db"> Контекст базы данных. </param>
public sealed class RateCardProvider(AppDbContext db)
{
    /// <summary> Возвращает все роли в порядке сортировки. </summary>
    /// <param name="ct"> Токен отмены. </param>
    /// <returns> Список ролей. </returns>
    public Task<List<Role>> GetRolesAsync(CancellationToken ct = default) =>
        db.Roles.AsNoTracking().OrderBy(r => r.SortOrder).ToListAsync(ct);

    /// <summary> Ищет роль по коду. </summary>
    /// <param name="code"> Код роли. </param>
    /// <param name="ct"> Токен отмены. </param>
    /// <returns> Роль или <c>null</c>, если не найдена. </returns>
    public Task<Role?> FindRoleAsync(string code, CancellationToken ct = default) =>
        db.Roles.AsNoTracking().FirstOrDefaultAsync(r => r.Code == code, ct);

    /// <summary> Возвращает все тарифные сетки без ставок, от новых к старым. </summary>
    /// <param name="ct"> Токен отмены. </param>
    /// <returns> Список сеток. </returns>
    public Task<List<RateCard>> GetRateCardsAsync(CancellationToken ct = default) =>
        db.RateCards.AsNoTracking().OrderByDescending(c => c.EffectiveFrom).ToListAsync(ct);

    /// <summary> Возвращает сетку со ставками по идентификатору. </summary>
    /// <param name="id"> Идентификатор сетки. </param>
    /// <param name="ct"> Токен отмены. </param>
    /// <returns> Сетка или <c>null</c>, если не найдена. </returns>
    public Task<RateCard?> GetByIdAsync(int id, CancellationToken ct = default) =>
        QueryWithRates().FirstOrDefaultAsync(c => c.Id == id, ct);

    /// <summary> Возвращает сетку, действующую на дату. </summary>
    /// <remarks> Последняя сетка с <c>EffectiveFrom &lt;= date</c>. </remarks>
    /// <param name="date"> Дата смены. </param>
    /// <param name="ct"> Токен отмены. </param>
    /// <returns> Сетка или <c>null</c>, если на дату нет действующей сетки. </returns>
    public Task<RateCard?> GetEffectiveAsync(DateOnly date, CancellationToken ct = default) =>
        QueryWithRates()
            .Where(c => c.EffectiveFrom <= date)
            .OrderByDescending(c => c.EffectiveFrom)
            .FirstOrDefaultAsync(ct);

    /// <summary> Возвращает самую новую сетку независимо от даты. </summary>
    /// <param name="ct"> Токен отмены. </param>
    /// <returns> Сетка или <c>null</c>, если сеток нет. </returns>
    public Task<RateCard?> GetLatestAsync(CancellationToken ct = default) =>
        QueryWithRates().OrderByDescending(c => c.EffectiveFrom).FirstOrDefaultAsync(ct);

    /// <summary> Запрос сеток с загруженными ставками и ролями. </summary>
    /// <returns> Запрос без отслеживания изменений. </returns>
    private IQueryable<RateCard> QueryWithRates() =>
        db.RateCards.AsNoTracking()
            .Include(c => c.RoleRates.OrderBy(r => r.Role!.SortOrder))
            .ThenInclude(r => r.Role);
}
