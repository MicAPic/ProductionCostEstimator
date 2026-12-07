using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using ProductionCostEstimator.Calculation;
using ProductionCostEstimator.Data;
using ProductionCostEstimator.Services;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services
    .AddControllersWithViews()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Строка подключения читается при создании контекста, чтобы тесты могли подменить её через конфигурацию.
builder.Services.AddDbContext<AppDbContext>((services, options) =>
    options.UseSqlite(services.GetRequiredService<IConfiguration>().GetConnectionString("Default")));

builder.Services.AddSingleton<ShiftCostCalculator>();
builder.Services.AddSingleton<CalculationTextFormatter>();
builder.Services.AddScoped<RateCardProvider>();
builder.Services.AddScoped<EstimateService>();

builder.Services.AddOpenApi();

var app = builder.Build();

// Создаём/обновляем схему БД и seed-данные при старте.
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllers();

app.MapControllerRoute(
        name: "default",
        pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
