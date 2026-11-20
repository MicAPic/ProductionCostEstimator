using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;

namespace ProductionCostEstimator.Tests.Api;

/// <summary> Хост приложения для интеграционных тестов с отдельной временной БД SQLite. </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    /// <summary> Путь к временному файлу БД. </summary>
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"pce-tests-{Guid.NewGuid():N}.db");

    /// <summary> Подменяет строку подключения на временную БД. </summary>
    /// <param name="builder"> Построитель веб-хоста. </param>
    protected override void ConfigureWebHost(IWebHostBuilder builder) =>
        builder.UseSetting("ConnectionStrings:Default", $"Data Source={_dbPath}");

    /// <summary> Останавливает хост и удаляет временную БД. </summary>
    /// <param name="disposing"> Вызван из <see cref="IDisposable.Dispose" />? </param>
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        if (File.Exists(_dbPath)) File.Delete(_dbPath);
    }
}
