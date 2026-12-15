using System;
using System.Net.Http;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using SkipMaster.Domain;
using SkipMaster.Messaging;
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
    services.AddSingleton<IStudentRunStore, EfStudentRunStore>();
    services.AddSingleton<ISchemaMigrator, EfSchemaMigrator>();

    services.AddHttpClient("history", client =>
        client.BaseAddress = new Uri(context.Configuration.GetSection("StudentOptions:HistoryServiceUrl").Value
            ?? "http://localhost:5100"))
        .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseProxy = false });
    services.AddSingleton<IHistoryClient, HistoryHttpClient>();

    foreach (IConfigurationSection teacher in context.Configuration.GetSection("StudentOptions:Teachers").GetChildren())
    {
        string url = teacher.Value ?? string.Empty;
        services.AddHttpClient($"teacher-{teacher.Key}", client => client.BaseAddress = new Uri(url))
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseProxy = false });
    }

    services.AddSingleton<IStudentHistory, ClientStudentHistory>();
    services.AddSingleton<ISkipStrategy, AlwaysAttend>();
    services.AddSingleton<ITeacherClient, TeacherHttpClient>();
    services.AddSingleton<StudentDayRunner>();
    services.AddSingleton<ServiceOrchestrator>();
    services.AddSingleton<ServiceReadinessWaiter>();
    services.AddSingleton<DayReadinessWaiter>();
    services.AddSingleton<DayClosedPublisher>();

    // маркер закрытия дня уходит в ту же очередь, что и исходы преподавателей
    services.AddOptions<RabbitMqOptions>().Bind(context.Configuration.GetSection(RabbitMqOptions.SectionName));
    services.AddSingleton<IEventPublisher>(serviceProvider =>
        new RabbitMqEventPublisher(serviceProvider.GetRequiredService<IOptions<RabbitMqOptions>>().Value));

    services.AddSingleton<SessionStartupState>();
    services.AddHostedService<StudentHostedService>();
});

IHost host = builder.Build();

// меню до старта хоста - без обращения к базе; недоступная база - понятное сообщение из hosted service
var startupState = host.Services.GetRequiredService<SessionStartupState>();
SessionModeChoice mode = SessionModePrompt.Ask();
startupState.ContinueSession = mode == SessionModeChoice.ContinueSemester;
if (mode == SessionModeChoice.Batch)
{
    startupState.BatchSemesters = SessionModePrompt.AskBatchSize();
    startupState.BatchMasterSeed = SessionModePrompt.AskMasterSeed();
}

host.Run();
