using System;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using SkipMaster.Domain;
using SkipMaster.StudentClient;
using SkipMaster.StudentClient.DayRunning;
using SkipMaster.StudentClient.History;
using SkipMaster.StudentClient.Orchestration;
using SkipMaster.StudentClient.Readiness;
using SkipMaster.StudentClient.Startup;
using SkipMaster.StudentClient.Teachers;
using SkipMaster.Storage;
using SkipMaster.Strategies;

Console.OutputEncoding = Encoding.UTF8;

var builder = Host.CreateDefaultBuilder(args);

// конфиг лежит рядом со сборкой - приложение стартует из любой папки
builder.UseContentRoot(AppContext.BaseDirectory);

builder.ConfigureServices((context, services) =>
{
    services.Configure<StudentOptions>(context.Configuration.GetSection("StudentOptions"));

    string? connectionString = context.Configuration.GetConnectionString("SkipMaster")
        ?? throw new InvalidOperationException("Не задана строка подключения SkipMaster");

    // singleton: один hosted service ведет последовательный цикл дней, scoped-потребителей контекста нет
    services.AddDbContext<SkipMasterDbContext>(
        (serviceProvider, options) => options.UseNpgsql(connectionString),
        ServiceLifetime.Singleton,
        ServiceLifetime.Singleton);
    services.AddSingleton<ISemesterStore, EfSemesterStore>();

    foreach (IConfigurationSection teacher in context.Configuration.GetSection("StudentOptions:Teachers").GetChildren())
    {
        string url = teacher.Value ?? string.Empty;
        services.AddHttpClient($"teacher-{teacher.Key}", client => client.BaseAddress = new Uri(url))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseProxy = false });
    }

    services.AddSingleton<IStudentHistory, ClientStudentHistory>();
    services.AddSingleton<ISkipStrategy, LastOutcomeStrategy>();
    services.AddSingleton<ITeacherClient, TeacherHttpClient>();
    services.AddSingleton<StudentDayRunner>();
    services.AddSingleton<ServiceOrchestrator>();
    services.AddSingleton<ServiceReadinessWaiter>();
    services.AddSingleton<SessionStartupState>();
    services.AddHostedService<StudentHostedService>();
});

IHost host = builder.Build();

// меню до старта хоста; база недоступна - понятное сообщение и штатный выход
var startupState = host.Services.GetRequiredService<SessionStartupState>();
try
{
    startupState.ContinueSession = await SessionModePrompt.AskAsync(host.Services);
}
catch (Exception exception) when (exception is NpgsqlException or SocketException or TimeoutException or InvalidOperationException)
{
    Console.WriteLine("Не удалось подключиться к базе данных - поднимите PostgreSQL (docker compose up -d) и попробуйте снова.");
    Console.WriteLine($"Детали: {exception.Message}");
    return;
}

host.Run();
