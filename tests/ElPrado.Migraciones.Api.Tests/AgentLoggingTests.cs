using System.Collections.Concurrent;
using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using System.Net;
using Microsoft.AspNetCore.Hosting;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace ElPrado.Migraciones.Api.Tests;

public sealed class AgentLoggingTests : IClassFixture<MigrationApiFactory>
{
    private readonly MigrationApiFactory _factory;
    public AgentLoggingTests(MigrationApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Hub_request_log_excludes_tokens_and_credentials()
    {
        var sink = new CapturingSink();
        using var factory = _factory.WithWebHostBuilder(builder => builder.ConfigureServices(services => services.AddSingleton<ILogEventSink>(sink)));
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/hubs/agents/negotiate?access_token=query-secret&agentSecret=another-secret");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "header-secret");
        using var response = await client.SendAsync(request);
        var messages = string.Join("\n", sink.Events.Select(e => $"{e.RenderMessage()} {e.Exception} {string.Join(" ", e.Properties.Select(p => p.Value.ToString()))}"));
        Assert.Contains("/hubs/agents/negotiate", messages);
        Assert.DoesNotContain("query-secret", messages);
        Assert.DoesNotContain("another-secret", messages);
        Assert.DoesNotContain("header-secret", messages);
        Assert.DoesNotContain("pbkdf2", messages, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("/hubs/agents")]
    [InlineData("/hubs/agents/negotiate")]
    public async Task Hub_requires_https_without_explicit_testing_escape(string path)
    {
        using var factory = _factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration(configuration =>
            configuration.AddInMemoryCollection(new Dictionary<string, string?> { ["MigrationAuthentication:AllowInsecureLocalRequests"] = "false" })));
        using var client = factory.CreateClient();
        using var response = await client.PostAsync(path, null);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private sealed class CapturingSink : ILogEventSink
    {
        public ConcurrentQueue<LogEvent> Events { get; } = new();
        public void Emit(LogEvent logEvent) => Events.Enqueue(logEvent);
    }
}
