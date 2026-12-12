using System;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SkipMaster.Domain;
using SkipMaster.Messaging;
using SkipMaster.Simulation;
using SkipMaster.TeacherService.AskHandling;
using SkipMaster.TeacherService.Contracts;
using SkipMaster.TeacherService.HistorySync;

// конфиг лежит рядом со сборкой - сервис стартует из любой папки
Console.OutputEncoding = Encoding.UTF8;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions
{
    Args = args,
    ContentRootPath = AppContext.BaseDirectory,
});

string? subjectName = builder.Configuration["Teacher:Subject"];
if (!Enum.TryParse(subjectName, ignoreCase: true, out Subject subject))
{
    throw new InvalidOperationException($"Не задан предмет преподавателя (Teacher:Subject): '{subjectName}'");
}

string? historyUrl = builder.Configuration["Teacher:HistoryServiceUrl"];
if (string.IsNullOrWhiteSpace(historyUrl))
{
    throw new InvalidOperationException("Не задан адрес Сервиса Истории (Teacher:HistoryServiceUrl)");
}

int? ruleSeed = null;
string? seedValue = builder.Configuration["Teacher:RuleSeed"];
if (!string.IsNullOrEmpty(seedValue) && int.TryParse(seedValue, out int parsedSeed))
{
    ruleSeed = parsedSeed;
}

builder.Services.AddSingleton<IRandomSource>(_ => new DefaultRandomSource(ruleSeed));
builder.Services.AddSingleton<IAskRule>(services =>
    new RuleGenerator(services.GetRequiredService<IRandomSource>()).Generate());
builder.Services.AddSingleton(services =>
    new Teacher(subject, services.GetRequiredService<IAskRule>()));
builder.Services.AddSingleton<TeacherAskHandler>();

// сервисы живут на localhost - системный прокси не нужен
builder.Services.AddHttpClient<HistoryHttpClient>(client => client.BaseAddress = new Uri(historyUrl))
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { UseProxy = false });
builder.Services.AddTransient<IHistoryReader>(services => services.GetRequiredService<HistoryHttpClient>());

// исходы опросов пишутся в Сервис Истории через очередь, чтение «вчера» остается синхронным http
builder.Services.AddOptions<RabbitMqOptions>().Bind(builder.Configuration.GetSection(RabbitMqOptions.SectionName));
builder.Services.AddSingleton<IEventPublisher>(services =>
    new RabbitMqEventPublisher(services.GetRequiredService<IOptions<RabbitMqOptions>>().Value));
builder.Services.AddTransient<IHistoryWriter, QueueHistoryWriter>();

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));

app.MapPost("/ask", async Task<IResult> (
    AskRequest? request,
    TeacherAskHandler handler,
    CancellationToken cancellationToken) =>
{
    if (request == null)
    {
        return Results.BadRequest(new AskErrorResponse("Тело запроса пустое - нужны day, attended"));
    }

    if (request.Day < 1)
    {
        return Results.BadRequest(new AskErrorResponse("День должен быть >= 1"));
    }

    try
    {
        AskResponse response = await handler.HandleAsync(request.Day, cancellationToken);
        return Results.Ok(response);
    }
    catch (HttpRequestException exception)
    {
        return Results.Json(
            new AskErrorResponse($"Сервис Истории недоступен: {exception.Message}"),
            statusCode: 500);
    }
    catch (InvalidOperationException exception)
    {
        return Results.Json(new AskErrorResponse(exception.Message), statusCode: 500);
    }
});

app.Run();
