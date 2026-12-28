extern alias agent;

using System.Net;
using agent::ElPrado.Migraciones.Agent.Authentication;
using agent::ElPrado.Migraciones.Agent.Communication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace ElPrado.Migraciones.Api.Tests;

// Secuencia de esperas de RunAsync con la función de espera inyectada: sin jitter y sin demoras reales.
public sealed class AgentReconnectDelayTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    [Fact]
    public async Task Delay_restarts_from_base_after_an_established_connection()
    {
        await using var scenario = await Scenario.CreateAsync();
        scenario.Tokens.Failures = 1;
        await scenario.Agent.StartAsync(CancellationToken.None);
        var first = await scenario.Hub.NextConnectionAsync();
        Assert.Equal(new double[] { 1 }, scenario.Delays);

        scenario.Tokens.Failures = 3;
        first.Abort();
        await scenario.Hub.NextConnectionAsync();
        Assert.Equal(new double[] { 1, 1, 2, 4, 8 }, scenario.Delays);
    }

    [Fact]
    public async Task Consecutive_failures_keep_growing_up_to_the_maximum()
    {
        await using var scenario = await Scenario.CreateAsync();
        scenario.Tokens.Failures = 8;
        await scenario.Agent.StartAsync(CancellationToken.None);
        await scenario.Hub.NextConnectionAsync();
        Assert.Equal(new double[] { 1, 2, 4, 8, 16, 32, 60, 60 }, scenario.Delays);
    }

    [Fact]
    public async Task Replaced_connection_is_terminal()
    {
        await using var scenario = await Scenario.CreateAsync();
        await scenario.Agent.StartAsync(CancellationToken.None);
        var connection = await scenario.Hub.NextConnectionAsync();
        await scenario.Context.Clients.Client(connection.ConnectionId).SendAsync("CloseConnection", "Replaced");
        await scenario.Hub.Disconnected.Task.WaitAsync(Limit);
        await scenario.AssertNoRetryAsync();
    }

    [Fact]
    public async Task Rejected_credentials_after_a_connection_are_terminal()
    {
        await using var scenario = await Scenario.CreateAsync();
        await scenario.Agent.StartAsync(CancellationToken.None);
        var connection = await scenario.Hub.NextConnectionAsync();
        scenario.Tokens.Rejected = true;
        connection.Abort();
        await scenario.Tokens.RejectionDelivered.Task.WaitAsync(Limit);
        // Única espera: la que sigue al corte. El rechazo no agrega otra.
        await scenario.AssertNoRetryAsync(1);
    }

    private sealed class Scenario : IAsyncDisposable
    {
        private readonly WebApplication _app;
        private readonly List<double> _delays = new();
        private Scenario(WebApplication app)
        {
            _app = app;
            Hub = app.Services.GetRequiredService<HubState>();
            Context = app.Services.GetRequiredService<IHubContext<ProbeHub>>();
            var url = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            Agent = new AgentHubConnectionService(Tokens, new Options(url), NullLogger<AgentHubConnectionService>.Instance,
                http => { http.HttpMessageHandlerFactory = _ => new HttpClientHandler { UseProxy = false }; http.WebSocketConfiguration = socket => socket.Proxy = null; },
                (delay, _) => { lock (_delays) _delays.Add(delay.TotalSeconds); return Task.CompletedTask; });
        }
        public HubState Hub { get; }
        public IHubContext<ProbeHub> Context { get; }
        public TokenStub Tokens { get; } = new();
        public AgentHubConnectionService Agent { get; }
        public double[] Delays { get { lock (_delays) return _delays.ToArray(); } }

        public static async Task<Scenario> CreateAsync()
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
            builder.WebHost.ConfigureKestrel(server => server.Listen(IPAddress.Loopback, 0));
            builder.Logging.ClearProviders();
            builder.Services.AddSingleton<HubState>();
            builder.Services.AddSignalR();
            var app = builder.Build();
            app.MapHub<ProbeHub>("/hubs/agents");
            await app.StartAsync();
            return new Scenario(app);
        }

        // Las esperas son instantáneas: un reintento indebido aparecería enseguida.
        public async Task AssertNoRetryAsync(int expectedDelays = 0)
        {
            var calls = Tokens.Calls;
            await Task.Delay(500);
            Assert.Equal(expectedDelays, Delays.Length);
            Assert.Equal(calls, Tokens.Calls);
            Assert.Equal(1, Hub.Connections);
        }

        public async ValueTask DisposeAsync()
        {
            await Agent.DisposeAsync();
            await _app.DisposeAsync();
        }
    }

    private sealed class HubState
    {
        private readonly System.Threading.Channels.Channel<HubCallerContext> _connected = System.Threading.Channels.Channel.CreateUnbounded<HubCallerContext>();
        private int _connections;
        public int Connections => Volatile.Read(ref _connections);
        public TaskCompletionSource Disconnected { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void Add(HubCallerContext context) { Interlocked.Increment(ref _connections); _connected.Writer.TryWrite(context); }
        public async Task<HubCallerContext> NextConnectionAsync() => await _connected.Reader.ReadAsync().AsTask().WaitAsync(Limit);
    }

    private sealed class ProbeHub : Hub
    {
        private readonly HubState _state;
        public ProbeHub(HubState state) => _state = state;
        public override Task OnConnectedAsync() { _state.Add(Context); return Task.CompletedTask; }
        public override Task OnDisconnectedAsync(Exception? exception) { _state.Disconnected.TrySetResult(); return Task.CompletedTask; }
    }

    private sealed class TokenStub : IAgentTokenProvider
    {
        public int Calls;
        public int Failures;
        public volatile bool Rejected;
        public TaskCompletionSource RejectionDelivered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Calls);
            if (Rejected) { RejectionDelivered.TrySetResult(); throw new AgentCredentialsRejectedException("Rechazo de prueba"); }
            if (Interlocked.Decrement(ref Failures) >= 0) throw new HttpRequestException("Fallo transitorio de prueba");
            return Task.FromResult("prueba");
        }
    }

    private sealed class Options : IOptionsMonitor<AgentAuthenticationOptions>
    {
        public Options(string url) => CurrentValue = new AgentAuthenticationOptions { ApiUrl = url, Retry = new RetryOptions { JitterPercent = 0 } };
        public AgentAuthenticationOptions CurrentValue { get; }
        public AgentAuthenticationOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<AgentAuthenticationOptions, string?> listener) => null;
    }
}
