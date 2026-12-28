extern alias agent;

using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using ElPrado.Migraciones.Api.Authentication;
using ElPrado.Migraciones.Api.Agents;
using ElPrado.Migraciones.Api.Features.Agents;
using ElPrado.Migraciones.Api.Hubs;
using ElPrado.Migraciones.Api.Infrastructure;
using ElPrado.Migraciones.Contracts;
using agent::ElPrado.Migraciones.Agent.Authentication;
using agent::ElPrado.Migraciones.Agent.Communication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;
using Xunit.Abstractions;

namespace ElPrado.Migraciones.Api.Tests;

public sealed class AgentSignalRIntegrationTests
{
    private readonly ITestOutputHelper _output;

    public AgentSignalRIntegrationTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void Retry_policy_limits_attempts_and_applies_bounded_jitter()
    {
        var policy = new AgentHubConnectionService.AgentRetryPolicy(new AgentOptions("https://localhost"));
        var first = policy.NextRetryDelay(new RetryContext { PreviousRetryCount = 0, RetryReason = new HttpRequestException("transient") });
        Assert.InRange(first!.Value.TotalSeconds, 0.8, 1.2);
        Assert.Null(policy.NextRetryDelay(new RetryContext { PreviousRetryCount = 3, RetryReason = new HttpRequestException("transient") }));
        Assert.Null(policy.NextRetryDelay(new RetryContext { PreviousRetryCount = 0, RetryReason = new HttpRequestException("rejected", null, HttpStatusCode.Forbidden) }));
    }

    [Fact]
    public async Task Real_https_hub_supports_authenticated_presence_ping_and_disconnect()
    {
        using var timeline = new Timeline(_output);
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var generatedCertificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddHours(1));
        using var certificate = new X509Certificate2(generatedCertificate.Export(X509ContentType.Pfx));
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.ConfigureKestrel(server => server.Listen(IPAddress.Loopback, 0, listen => listen.UseHttps(certificate)));
        const string hash = "pbkdf2-sha512-v1$210000$zhIhjpOMU2YPLMduVgOBWQ==$LRft2ZDzcWv5F6A0MnFp3QA81Pv6BcC/7hz2QEQO/+E=";
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:MigrationRepository"] = "Database=unused;DataSource=localhost;User=SYSDBA;Password=unused;",
            ["MigrationRepository:ConnectionTimeoutSeconds"] = "1",
            ["MigrationAuthentication:Jwt:Issuer"] = "integration",
            ["MigrationAuthentication:Jwt:Audience"] = "integration",
            ["MigrationAuthentication:Jwt:SigningKey"] = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=",
            ["MigrationAuthentication:Admin:Username"] = "admin",
            ["MigrationAuthentication:Admin:PasswordHash"] = hash,
            ["MigrationAuthentication:Agents:0:AgentId"] = "agent-one",
            ["MigrationAuthentication:Agents:0:SecretHash"] = hash,
            ["MigrationAuthentication:Agents:0:Enabled"] = "true"
        });
        builder.Services.AddMigrationApiServices(builder.Configuration);
        var connectionProbe = new ConnectionProbe();
        builder.Services.AddSignalR(options => options.AddFilter(connectionProbe));
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapAgentEndpoints();
        app.MapHub<AgentsHub>("/hubs/agents").RequireAuthorization("AgentOnly");
        await app.StartAsync();
        timeline.Mark("Fase: servidor iniciado");
        var url = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        var issuer = app.Services.GetRequiredService<JwtTokenIssuer>();
        var agentToken = issuer.IssueAgentToken("agent-one").AccessToken;
        var adminToken = issuer.IssueAdminToken("admin").AccessToken;
        using var handler = new HttpClientHandler { UseProxy = false, ServerCertificateCustomValidationCallback = (_, cert, _, _) => cert?.GetCertHashString() == certificate.GetCertHashString() };
        using var admin = new HttpClient(handler) { BaseAddress = new Uri(url) };
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        using var rejected = await admin.PostAsync("/hubs/agents/negotiate?negotiateVersion=1", null);
        Assert.Equal(HttpStatusCode.Forbidden, rejected.StatusCode);
        await using var connection = new HubConnectionBuilder().WithUrl($"{url}/hubs/agents?agentId=forged", options =>
        {
            options.AccessTokenProvider = () => Task.FromResult<string?>(agentToken);
            options.HttpMessageHandlerFactory = _ => new HttpClientHandler { UseProxy = false, ServerCertificateCustomValidationCallback = (_, cert, _, _) => cert?.GetCertHashString() == certificate.GetCertHashString() };
            options.WebSocketConfiguration = socket => { socket.Proxy = null; socket.RemoteCertificateValidationCallback = (_, cert, _, _) => cert?.GetCertHashString() == certificate.GetCertHashString(); };
        }).Build();
        connection.On<AgentPing>("Ping", ping => connection.SendAsync("Pong", new AgentPong(ping.CorrelationId, DateTimeOffset.UtcNow)));
        await connection.StartAsync();
        var presence = await admin.GetStringAsync("/agents");
        Assert.Contains("agent-one", presence);
        Assert.DoesNotContain("forged", presence);
        using var response = await admin.PostAsync("/agents/agent-one/ping", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(await response.Content.ReadFromJsonAsync<AgentPingResult>());
        timeline.Mark("Fase: autenticación, presencia y ping comprobados");
        var closed = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On<string>("CloseConnection", async reason => { closed.TrySetResult(reason); await connection.StopAsync(); stopped.TrySetResult(); });
        await using var replacement = new HubConnectionBuilder().WithUrl($"{url}/hubs/agents", options =>
        {
            options.AccessTokenProvider = () => Task.FromResult<string?>(agentToken);
            options.HttpMessageHandlerFactory = _ => new HttpClientHandler { UseProxy = false, ServerCertificateCustomValidationCallback = (_, cert, _, _) => cert?.GetCertHashString() == certificate.GetCertHashString() };
            options.WebSocketConfiguration = socket => { socket.Proxy = null; socket.RemoteCertificateValidationCallback = (_, cert, _, _) => cert?.GetCertHashString() == certificate.GetCertHashString(); };
        }).Build();
        var replacementClosed = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        replacement.On<string>("CloseConnection", reason => replacementClosed.TrySetResult(reason));
        await replacement.StartAsync();
        Assert.Equal("Replaced", await closed.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Contains("agent-one", await admin.GetStringAsync("/agents"));
        timeline.Mark("Fase: primer reemplazo comprobado");
        var tokens = new TokenStub(agentToken, timeline) { Failures = 1 };
        await using var agent = new AgentHubConnectionService(tokens, new AgentOptions(url), new TimelineLogger(timeline), options =>
        {
            options.HttpMessageHandlerFactory = _ => new HttpClientHandler { UseProxy = false, ServerCertificateCustomValidationCallback = (_, cert, _, _) => cert?.GetCertHashString() == certificate.GetCertHashString() };
            options.WebSocketConfiguration = socket => { socket.Proxy = null; socket.RemoteCertificateValidationCallback = (_, cert, _, _) => cert?.GetCertHashString() == certificate.GetCertHashString(); };
        });
        await agent.StartAsync(CancellationToken.None);
        Assert.Equal("Replaced", await replacementClosed.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        using var agentPing = await admin.PostAsync("/agents/agent-one/ping", null);
        Assert.Equal(HttpStatusCode.OK, agentPing.StatusCode);
        Assert.True(tokens.Calls >= 2);
        var registry = app.Services.GetRequiredService<IAgentConnectionRegistry>();
        var agentConnectionId = registry.GetCurrent("agent-one")!.ConnectionId;
        timeline.Mark("Fase: Agent conectado y con ping");
        tokens.Failures = 3;
        var callsBeforeReconnect = tokens.Calls;
        timeline.Mark($"Fase: aborto; la conexión abortada es la vigente del Agent: {connectionProbe.Context!.ConnectionId == agentConnectionId}");
        connectionProbe.Context!.Abort();
        using (var reconnectDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(30)))
        {
            using var expiry = reconnectDeadline.Token.Register(() => timeline.Mark($"Venció el plazo de reconexión de 30 s; Agent registrado con otra conexión: {registry.GetCurrent("agent-one") is { } late && late.ConnectionId != agentConnectionId}"));
            while (registry.GetCurrent("agent-one") is not { } active || active.ConnectionId == agentConnectionId)
                await Task.Delay(25, reconnectDeadline.Token);
        }
        timeline.Mark("Fase: Agent registrado con otra conexión");
        Assert.True(tokens.Calls >= callsBeforeReconnect + 4);
        agentConnectionId = registry.GetCurrent("agent-one")!.ConnectionId;
        await using var finalConnection = new HubConnectionBuilder().WithUrl($"{url}/hubs/agents", options =>
        {
            options.AccessTokenProvider = () => Task.FromResult<string?>(agentToken);
            options.HttpMessageHandlerFactory = _ => new HttpClientHandler { UseProxy = false, ServerCertificateCustomValidationCallback = (_, cert, _, _) => cert?.GetCertHashString() == certificate.GetCertHashString() };
            options.WebSocketConfiguration = socket => { socket.Proxy = null; socket.RemoteCertificateValidationCallback = (_, cert, _, _) => cert?.GetCertHashString() == certificate.GetCertHashString(); };
        }).Build();
        var revoked = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        finalConnection.On<string>("CloseConnection", reason => revoked.TrySetResult(reason));
        await finalConnection.StartAsync();
        var finalConnectionId = registry.GetCurrent("agent-one")!.ConnectionId;
        Assert.NotEqual(agentConnectionId, finalConnectionId);
        timeline.Mark("Fase: segundo reemplazo; se espera que el Agent no reintente");
        await Task.Delay(2500);
        Assert.Equal(finalConnectionId, registry.GetCurrent("agent-one")!.ConnectionId);
        var revocationLogger = new AgentLogger();
        await using var revokedAgent = new AgentHubConnectionService(tokens, new AgentOptions(url), revocationLogger, options =>
        {
            options.HttpMessageHandlerFactory = _ => new HttpClientHandler { UseProxy = false, ServerCertificateCustomValidationCallback = (_, cert, _, _) => cert?.GetCertHashString() == certificate.GetCertHashString() };
            options.WebSocketConfiguration = socket => { socket.Proxy = null; socket.RemoteCertificateValidationCallback = (_, cert, _, _) => cert?.GetCertHashString() == certificate.GetCertHashString(); };
        });
        await revokedAgent.StartAsync(CancellationToken.None);
        Assert.Equal("Replaced", await revoked.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        timeline.Mark("Fase: revocación");
        builder.Configuration["MigrationAuthentication:Agents:0:Enabled"] = "false";
        ((IConfigurationRoot)builder.Configuration).Reload();
        await revocationLogger.Revoked.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var tokenCallsAfterRevocation = tokens.Calls;
        await Task.Delay(2500);
        Assert.Equal(tokenCallsAfterRevocation, tokens.Calls);
        Assert.DoesNotContain("agent-one", await admin.GetStringAsync("/agents"));
        await Assert.ThrowsAsync<Microsoft.AspNetCore.SignalR.HubException>(() => replacement.InvokeAsync("Pong", new AgentPong("not-pending", DateTimeOffset.UtcNow)));
        timeline.Mark("Fase: revocación comprobada; desconexión final");
        await replacement.StopAsync();
        await finalConnection.StopAsync();
        await agent.StopAsync(CancellationToken.None);
        await revokedAgent.StopAsync(CancellationToken.None);
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while ((await admin.GetStringAsync("/agents", deadline.Token)).Contains("agent-one"))
            await Task.Delay(20, deadline.Token);
        timeline.Mark("Fase: fin");
    }

    // Diagnóstico: tiempos monotónicos, sin tokens ni ConnectionId. Se escribe al terminar, también si la prueba falla.
    private sealed class Timeline : IDisposable
    {
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly ITestOutputHelper _output;
        private readonly List<string> _lines = new();
        private double _lastAttempt;
        private int _attempts;
        public Timeline(ITestOutputHelper output) => _output = output;
        public void Mark(string text)
        {
            lock (_lines) Add(text);
        }
        public void Attempt(bool failed)
        {
            lock (_lines)
            {
                var now = _clock.Elapsed.TotalSeconds;
                Add(string.Create(CultureInfo.InvariantCulture, $"Token {++_attempts}: {(failed ? "fallo simulado" : "entregado")}; {now - _lastAttempt:F3} s desde el anterior"));
                _lastAttempt = now;
            }
        }
        private void Add(string text) => _lines.Add(string.Create(CultureInfo.InvariantCulture, $"[{_clock.Elapsed.TotalSeconds,7:F3}] {text}"));
        public void Dispose()
        {
            lock (_lines) foreach (var line in _lines) _output.WriteLine(line);
        }
    }

    private sealed class TimelineLogger : ILogger<AgentHubConnectionService>
    {
        private readonly Timeline _timeline;
        public TimelineLogger(Timeline timeline) => _timeline = timeline;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => _timeline.Mark($"Agent: {formatter(state, null)}");
    }

    private sealed class TokenStub : IAgentTokenProvider
    {
        private readonly string _token;
        private readonly Timeline _timeline;
        public int Calls;
        public int Failures;
        public TokenStub(string token, Timeline timeline) => (_token, _timeline) = (token, timeline);
        public Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Calls);
            var failed = Interlocked.Decrement(ref Failures) >= 0;
            _timeline.Attempt(failed);
            if (failed) throw new HttpRequestException("Fallo transitorio de prueba");
            return Task.FromResult(_token);
        }
    }

    private sealed class AgentOptions : IOptionsMonitor<AgentAuthenticationOptions>
    {
        public AgentOptions(string url) => CurrentValue = new AgentAuthenticationOptions { ApiUrl = url };
        public AgentAuthenticationOptions CurrentValue { get; }
        public AgentAuthenticationOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<AgentAuthenticationOptions, string?> listener) => null;
    }

    private sealed class AgentLogger : ILogger<AgentHubConnectionService>
    {
        public TaskCompletionSource Revoked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (formatter(state, exception).Contains("CredentialsRejected")) Revoked.TrySetResult();
        }
    }

    private sealed class ConnectionProbe : IHubFilter
    {
        public HubCallerContext? Context { get; private set; }
        public ValueTask<object?> InvokeMethodAsync(HubInvocationContext invocationContext, Func<HubInvocationContext, ValueTask<object?>> next)
        {
            Context = invocationContext.Context;
            return next(invocationContext);
        }
    }
}
