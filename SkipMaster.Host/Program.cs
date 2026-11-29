using System;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SkipMaster.Domain;
using SkipMaster.Host;
using SkipMaster.Simulation;
using SkipMaster.Storage;
using SkipMaster.Strategies;

Console.OutputEncoding = Encoding.UTF8;

var builder = Host.CreateDefaultBuilder(args);

// конфиг лежит рядом со сборкой - приложение стартует из любой папки
builder.UseContentRoot(AppContext.BaseDirectory);

builder.ConfigureServices((context, services) =>
{
    services.Configure<SimulationOptions>(context.Configuration.GetSection("SimulationOptions"));

    string? connectionString = context.Configuration.GetConnectionString("SkipMaster")
        ?? throw new InvalidOperationException("Не задана строка подключения SkipMaster");

    // singleton: один hosted service ведет последовательный цикл дней, scoped-потребителей контекста нет
    services.AddDbContext<SkipMasterDbContext>(
        (serviceProvider, options) => options.UseNpgsql(connectionString),
        ServiceLifetime.Singleton,
        ServiceLifetime.Singleton);
    services.AddSingleton<ISemesterStore, EfSemesterStore>();
    services.AddSingleton<SessionBootstrapper>();

    services.AddSingleton<IRandomSource, DefaultRandomSource>();
    services.AddSingleton<IAskRuleGenerator, RuleGenerator>();
    services.AddSingleton<TeacherProvider>();
    services.AddSingleton<IStudentHistory, InMemoryStudentHistory>();
    services.AddSingleton<ISkipStrategy, LastOutcomeStrategy>();
    services.AddSingleton<IDayGenerator, DayGenerator>();
    services.AddSingleton<ISemesterRunner, SemesterRunner>();

    services.AddHostedService<SemesterHostedService>();
});

builder.Build().Run();
