using ElPrado.Migraciones.Agent.Authentication;
using ElPrado.Migraciones.Contracts;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.Options;
using System.Net;
using Microsoft.AspNetCore.Http.Connections.Client;

namespace ElPrado.Migraciones.Agent.Communication;

public interface IAgentHubConnectionService : IAsyncDisposable
{
    Task StartAsync(CancellationToken cancellationToken);
    Task StopAsync(CancellationToken cancellationToken);
}

public sealed class AgentHubConnectionService : IAgentHubConnectionService
{
    private readonly IAgentTokenProvider _tokens;
    private readonly IOptionsMonitor<AgentAuthenticationOptions> _options;
    private readonly ILogger<AgentHubConnectionService> _logger;
    private readonly Action<HttpConnectionOptions>? _configureTransport;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay = Task.Delay;
    private readonly SemaphoreSlim _lifecycleLock = new(1, 1);
    private HubConnection? _connection;
    private CancellationTokenSource? _runCancellation;
    private Task? _runTask;
    private TaskCompletionSource<Exception?>? _closed;
    private volatile CloseReason _closeReason;

    public AgentHubConnectionService(IAgentTokenProvider tokens, IOptionsMonitor<AgentAuthenticationOptions> options, ILogger<AgentHubConnectionService> logger)
        => (_tokens, _options, _logger) = (tokens, options, logger);

    internal AgentHubConnectionService(IAgentTokenProvider tokens, IOptionsMonitor<AgentAuthenticationOptions> options, ILogger<AgentHubConnectionService> logger, Action<HttpConnectionOptions> configureTransport, Func<TimeSpan, CancellationToken, Task>? delay = null)
        : this(tokens, options, logger) => (_configureTransport, _delay) = (configureTransport, delay ?? Task.Delay);

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await _lifecycleLock.WaitAsync(cancellationToken);
        try
        {
            if (_runTask is not null) return;
            _closeReason = CloseReason.None;
            _runCancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _connection = CreateConnection();
            _runTask = RunAsync(_runCancellation.Token);
        }
        finally { _lifecycleLock.Release(); }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _closeReason = CloseReason.Stopping;
        var cancellation = _runCancellation;
        cancellation?.Cancel();
        var connection = _connection;
        if (connection is not null) await connection.StopAsync(cancellationToken);
        if (_runTask is not null)
        {
            try { await _runTask.WaitAsync(cancellationToken); }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && cancellation?.IsCancellationRequested == true) { }
        }
    }

    private HubConnection CreateConnection()
    {
        var options = _options.CurrentValue;
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(new Uri(options.ApiUrl), "/hubs/agents"), http =>
            {
                http.AccessTokenProvider = async () => await _tokens.GetAccessTokenAsync(_runCancellation?.Token ?? CancellationToken.None);
                _configureTransport?.Invoke(http);
            })
            .WithAutomaticReconnect(new AgentRetryPolicy(_options))
            .Build();
        connection.On<AgentPing>("Ping", async ping =>
        {
            if (_closeReason == CloseReason.None)
                await connection.SendAsync("Pong", new AgentPong(ping.CorrelationId, DateTimeOffset.UtcNow));
        });
        connection.On<string>("CloseConnection", async reason =>
        {
            _closeReason = string.Equals(reason, "Replaced", StringComparison.Ordinal) ? CloseReason.Replaced : CloseReason.CredentialsRejected;
            _logger.LogInformation("Migration agent hub session ended: {Reason}", _closeReason);
            await connection.StopAsync();
        });
        connection.Closed += error =>
        {
            if (error is not null) _logger.LogWarning("Migration agent hub connection closed");
            _closed?.TrySetResult(error);
            return Task.CompletedTask;
        };
        return connection;
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        var attempt = 0;
        while (!cancellationToken.IsCancellationRequested && _closeReason == CloseReason.None)
        {
            try
            {
                _closed = new TaskCompletionSource<Exception?>(TaskCreationOptions.RunContinuationsAsynchronously);
                await _connection!.StartAsync(cancellationToken);
                attempt = 0; // An established connection ends the streak of consecutive failures.
                _logger.LogInformation("Migration agent connected to hub");
                var closedError = await _closed!.Task.WaitAsync(cancellationToken); // Raised only after automatic reconnect is exhausted or the connection is closed.
                if (_closeReason != CloseReason.None) return;
                if (CredentialsWereRejected(closedError))
                {
                    _closeReason = CloseReason.CredentialsRejected;
                    _logger.LogError("Migration agent hub credentials were rejected");
                    return;
                }
                var retry = _options.CurrentValue.Retry;
                var seconds = Math.Min(retry.MaxDelaySeconds, retry.BaseDelaySeconds * Math.Pow(2, Math.Min(attempt++, 30)));
                var jitter = 1 + ((Random.Shared.NextDouble() * 2 - 1) * retry.JitterPercent / 100d);
                await _delay(TimeSpan.FromSeconds(Math.Min(retry.MaxDelaySeconds, seconds * jitter)), cancellationToken);
            }
            catch (Exception error) when (!cancellationToken.IsCancellationRequested && CredentialsWereRejected(error))
            {
                _closeReason = CloseReason.CredentialsRejected;
                _logger.LogError("Migration agent hub credentials were rejected");
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                var retry = _options.CurrentValue.Retry;
                var seconds = Math.Min(retry.MaxDelaySeconds, retry.BaseDelaySeconds * Math.Pow(2, Math.Min(attempt++, 30)));
                var jitter = 1 + ((Random.Shared.NextDouble() * 2 - 1) * retry.JitterPercent / 100d);
                await _delay(TimeSpan.FromSeconds(Math.Min(retry.MaxDelaySeconds, seconds * jitter)), cancellationToken);
            }
        }
    }

    private static bool CredentialsWereRejected(Exception? error)
    {
        for (var current = error; current is not null; current = current.InnerException)
            if (current is AgentCredentialsRejectedException || current is HttpRequestException { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden })
                return true;
        return false;
    }

    internal sealed class AgentRetryPolicy : IRetryPolicy
    {
        private readonly IOptionsMonitor<AgentAuthenticationOptions> _options;
        public AgentRetryPolicy(IOptionsMonitor<AgentAuthenticationOptions> options) => _options = options;

        public TimeSpan? NextRetryDelay(RetryContext retryContext)
        {
            if (retryContext.PreviousRetryCount >= 3 || CredentialsWereRejected(retryContext.RetryReason)) return null;
            var retry = _options.CurrentValue.Retry;
            var seconds = Math.Min(retry.MaxDelaySeconds, retry.BaseDelaySeconds * Math.Pow(2, retryContext.PreviousRetryCount));
            var jitter = 1 + ((Random.Shared.NextDouble() * 2 - 1) * retry.JitterPercent / 100d);
            return TimeSpan.FromSeconds(Math.Min(retry.MaxDelaySeconds, seconds * jitter));
        }
    }

    public async ValueTask DisposeAsync()
    {
        try { await StopAsync(CancellationToken.None); }
        catch (OperationCanceledException) { }
        if (_connection is not null) await _connection.DisposeAsync();
        _runCancellation?.Dispose();
        _lifecycleLock.Dispose();
    }

    private enum CloseReason { None, Replaced, CredentialsRejected, Stopping }
}
