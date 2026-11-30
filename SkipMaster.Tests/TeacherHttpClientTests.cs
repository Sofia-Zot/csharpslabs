using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Moq;
using SkipMaster.Domain;
using SkipMaster.StudentClient.Teachers;
using Xunit;

namespace SkipMaster.Tests;

public class TeacherHttpClientTests
{
    [Fact]
    public async Task AskAsync_TeacherFailsOnce_ReturnsAnswerAfterRetry()
    {
        int calls = 0;
        HttpClient http = CreateHttpClient((request, call) =>
        {
            calls = call;
            if (call == 1)
            {
                throw new HttpRequestException("соединение сброшено");
            }

            return JsonResponse("{\"asked\":true}");
        });
        var client = CreateClient(http);

        bool asked = await client.AskAsync(Subject.Calculus, 1, attended: true, CancellationToken.None);

        Assert.True(asked);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task AskAsync_TeacherKeepsFailing_ThrowsAfterThreeAttempts()
    {
        int calls = 0;
        var http = CreateHttpClient((_, call) =>
        {
            calls = call;
            throw new HttpRequestException("сервис недоступен");
        });
        var client = CreateClient(http);

        await Assert.ThrowsAsync<HttpRequestException>(
            () => client.AskAsync(Subject.Physics, 2, attended: false, CancellationToken.None));

        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task CheckHealthAsync_ServerDown_ReturnsFalse()
    {
        var http = CreateHttpClient((_, _) => throw new HttpRequestException("сервис недоступен"));
        var client = CreateClient(http);

        bool healthy = await client.CheckHealthAsync(Subject.English, CancellationToken.None);

        Assert.False(healthy);
    }

    // BaseAddress имитирует именованный клиент из прод-композиции
    private static HttpClient CreateHttpClient(Func<HttpRequestMessage, int, HttpResponseMessage> responder)
    {
        return new HttpClient(new StubHandler(responder))
        {
            BaseAddress = new Uri("http://localhost:5111"),
        };
    }

    private static TeacherHttpClient CreateClient(HttpClient http)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(It.IsAny<string>())).Returns(http);
        return new TeacherHttpClient(factory.Object, Mock.Of<ILogger<TeacherHttpClient>>());
    }

    private static HttpResponseMessage JsonResponse(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
    }

    private sealed class StubHandler(
        Func<HttpRequestMessage, int, HttpResponseMessage> responder) : HttpMessageHandler
    {
        private int _calls;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(responder(request, ++_calls));
        }
    }
}
