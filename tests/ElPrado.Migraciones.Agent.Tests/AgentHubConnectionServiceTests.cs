using ElPrado.Migraciones.Agent.Authentication;
using ElPrado.Migraciones.Agent.Communication;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using Xunit;

namespace ElPrado.Migraciones.Agent.Tests;

public sealed class AgentHubConnectionServiceTests
{
    [Fact]
    public async Task Stopping_cancels_a_pending_token_request()
    {
        var tokens = new WaitingTokenProvider();
        await using var connection = new AgentHubConnectionService(tokens, new TestOptions(), NullLogger<AgentHubConnectionService>.Instance);
        await connection.StartAsync(CancellationToken.None);
        await tokens.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await connection.StopAsync(deadline.Token);
        Assert.True(tokens.Cancelled);
    }

    [Fact]
    public async Task Rejected_credentials_end_the_connection_attempt_without_logging_secrets()
    {
        var tokens = new RejectedTokenProvider();
        var logger = new CapturingLogger();
        await using var connection = new AgentHubConnectionService(tokens, new TestOptions(), logger);
        await connection.StartAsync(CancellationToken.None);
        await logger.Rejected.Task.WaitAsync(TimeSpan.FromSeconds(5));
        await Task.Delay(1200);
        Assert.Equal(1, tokens.Calls);
        Assert.DoesNotContain("private-secret", string.Join(" ", logger.Messages));
        await connection.StopAsync(CancellationToken.None);
    }

    private sealed class RejectedTokenProvider : IAgentTokenProvider
    {
        public int Calls;
        public Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref Calls);
            throw new AgentCredentialsRejectedException("private-secret");
        }
    }

    private sealed class CapturingLogger : ILogger<AgentHubConnectionService>
    {
        public TaskCompletionSource Rejected { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public List<string> Messages { get; } = new();
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
            if (logLevel == LogLevel.Error) Rejected.TrySetResult();
        }
    }

    private sealed class WaitingTokenProvider : IAgentTokenProvider
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool Cancelled { get; private set; }
        public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
        {
            Started.TrySetResult();
            try { await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken); }
            catch (OperationCanceledException) { Cancelled = true; throw; }
            return string.Empty;
        }
    }

    private sealed class TestOptions : IOptionsMonitor<AgentAuthenticationOptions>
    {
        public AgentAuthenticationOptions CurrentValue { get; } = new() { ApiUrl = "https://localhost:1" };
        public AgentAuthenticationOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<AgentAuthenticationOptions, string?> listener) => null;
    }
}
