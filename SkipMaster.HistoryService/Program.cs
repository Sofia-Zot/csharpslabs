using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SkipMaster.Domain;
using SkipMaster.HistoryService.Contracts;
using SkipMaster.HistoryService.History;
using SkipMaster.HistoryService.Queue;
using SkipMaster.Messaging;

// конфиг лежит рядом со сборкой - сервис стартует из любой папки
Console.OutputEncoding = Encoding.UTF8;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

builder.Services.AddSingleton<IHistoryStore, InMemoryHistoryStore>();
builder.Services.AddSingleton<DayReadinessTracker>();

// исходы приходят из очереди RabbitMQ - чтение и endpoint'ы живут независимо
builder.Services.AddOptions<RabbitMqOptions>().Bind(builder.Configuration.GetSection(RabbitMqOptions.SectionName));
builder.Services.AddSingleton<IEventConsumer, QueueEventConsumer>();
builder.Services.AddSingleton(services =>
    new RabbitMqEventListener(
        services.GetRequiredService<IOptions<RabbitMqOptions>>().Value,
        services.GetRequiredService<IEventConsumer>()));
builder.Services.AddHostedService<QueueConsumerHostedService>();

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/history", async Task<IResult> (
    AskOutcomeRequest? request,
    IHistoryStore store,
    DayReadinessTracker readiness,
    CancellationToken cancellationToken) =>
{
    if (request == null)
    {
        return Results.BadRequest(new ErrorResponse("Тело запроса пустое - нужны day, subject, asked"));
    }

    if (request.Day < 1)
    {
        return Results.BadRequest(new ErrorResponse("День должен быть >= 1"));
    }

    if (!Enum.TryParse(request.Subject, ignoreCase: true, out Subject subject))
    {
        return Results.BadRequest(new ErrorResponse($"Неизвестный предмет: {request.Subject}"));
    }

    await store.RecordAsync(request.Day, subject, request.Asked, cancellationToken);

    // прямой POST /history - только сидирование при продолжении прогона; оно же закрывает день
    readiness.MarkSeeded(request.Day);
    return Results.Ok(new AskOutcomeResponse(request.Day, subject.ToString(), request.Asked));
});

app.MapGet("/ready", async Task<IResult> (int? day, DayReadinessTracker readiness, CancellationToken cancellationToken) =>
{
    if (day == null || day < 1)
    {
        return Results.BadRequest(new ErrorResponse("Параметр day обязателен и должен быть >= 1"));
    }

    bool ready = readiness.IsReady(day.Value);
    return Results.Ok(ready);
});

app.MapGet("/history", async Task<IResult> (int? day, string? subject, IHistoryStore store, CancellationToken cancellationToken) =>
{
    if (day == null || day < 1)
    {
        return Results.BadRequest(new ErrorResponse("Параметр day обязателен и должен быть >= 1"));
    }

    if (subject == null || !Enum.TryParse(subject, ignoreCase: true, out Subject parsedSubject))
    {
        return Results.BadRequest(new ErrorResponse($"Неизвестный предмет: {subject}"));
    }

    bool? asked = await store.TryGetAsync(day.Value, parsedSubject, cancellationToken);
    return Results.Ok(new AskOutcomeResponse(day.Value, parsedSubject.ToString(), asked));
});

app.Run();
