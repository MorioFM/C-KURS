using MyAPP.Common.DB.IDBUnits;
using MyAPP.Drivers.MariaDB;
using MyAPP.Drivers.SQLite;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

// Читаем выбранный драйвер БД из appsettings.json (секция Database:Provider: SQLite или MariaDB)
var provider = builder.Configuration["Database:Provider"] ?? "SQLite";
IDatabase database = provider.ToUpperInvariant() switch
{
    "SQLITE" => new SqliteDatabase(
        builder.Configuration["Database:Drivers:SQLite:ConnectionString"] ?? "Data Source=fitness.db"),
    "MARIADB" => new MariaDbDatabase(
        builder.Configuration["Database:Drivers:MariaDB:ConnectionString"] ?? "Server=localhost;Database=fitness;User ID=root;Password=;"),
    _ => throw new InvalidOperationException($"Неподдерживаемый драйвер БД '{provider}' в Database:Provider.")
};

// Регистрируем драйвер в DI как Singleton строго под интерфейсом IDatabase из Common
builder.Services.AddSingleton<IDatabase>(database);

var app = builder.Build();

// Явный вызов Release при остановке приложения
app.Lifetime.ApplicationStopping.Register(() =>
{
    database.Release();
});

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

app.MapGet("/weatherforecast", () =>
{
    var forecast =  Enumerable.Range(1, 5).Select(index =>
        new WeatherForecast
        (
            DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            Random.Shared.Next(-20, 55),
            summaries[Random.Shared.Next(summaries.Length)]
        ))
        .ToArray();
    return forecast;
})
.WithName("GetWeatherForecast");

// Инициализация структуры базы данных до приёма HTTP-запросов
database.Initialize();

app.Run();

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}
