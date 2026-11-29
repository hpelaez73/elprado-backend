using ElPrado.Migraciones.Api.Agents;
using ElPrado.Migraciones.Api.Authentication;
using Microsoft.Extensions.Options;
using Xunit;

namespace ElPrado.Migraciones.Api.Tests;

public sealed class AgentConnectionRegistryTests
{
    [Fact]
    public void Registry_starts_empty_and_exposes_only_safe_presence_data()
    {
        var registry = CreateRegistry();
        Assert.Empty(registry.List());
        var connectedAt = DateTimeOffset.UtcNow;
        Assert.Null(registry.Register("agent-one", "connection-one", connectedAt));
        var presence = Assert.Single(registry.List());
        Assert.Equal("agent-one", presence.AgentId);
        Assert.Equal("Connected", presence.Status);
        Assert.Equal(connectedAt, presence.ConnectedAtUtc);
    }

    [Fact]
    public void Replacing_connection_keeps_new_session_when_old_disconnects_late()
    {
        var registry = CreateRegistry();
        registry.Register("agent-one", "old", DateTimeOffset.UtcNow);
        var displaced = registry.Register("agent-one", "new", DateTimeOffset.UtcNow);
        Assert.Equal("old", displaced!.ConnectionId);
        Assert.False(registry.Remove("agent-one", "old"));
        Assert.True(registry.IsCurrent("agent-one", "new"));
        Assert.Single(registry.List());
    }

    [Fact]
    public void Revoked_agent_is_removed_and_cannot_be_current()
    {
        var monitor = new MutableMonitor(Options(true));
        var registry = new AgentConnectionRegistry(monitor);
        registry.Register("agent-one", "connection", DateTimeOffset.UtcNow);
        monitor.Value = Options(false);
        var revoked = Assert.Single(registry.InvalidateDisabledAgents());
        Assert.Equal("connection", revoked.ConnectionId);
        Assert.False(registry.IsCurrentAndEnabled("agent-one", "connection"));
        Assert.Empty(registry.List());
    }

    private static AgentConnectionRegistry CreateRegistry() => new(new MutableMonitor(Options(true)));
    private static MigrationAuthenticationOptions Options(bool enabled) => new() { Agents = new() { new AgentRegistration { AgentId = "agent-one", SecretHash = "unused", Enabled = enabled } } };

    private sealed class MutableMonitor : IOptionsMonitor<MigrationAuthenticationOptions>
    {
        public MutableMonitor(MigrationAuthenticationOptions value) => Value = value;
        public MigrationAuthenticationOptions Value { get; set; }
        public MigrationAuthenticationOptions CurrentValue => Value;
        public MigrationAuthenticationOptions Get(string? name) => Value;
        public IDisposable OnChange(Action<MigrationAuthenticationOptions, string?> listener) => Empty.Instance;
        private sealed class Empty : IDisposable { public static readonly Empty Instance = new(); public void Dispose() { } }
    }
}
