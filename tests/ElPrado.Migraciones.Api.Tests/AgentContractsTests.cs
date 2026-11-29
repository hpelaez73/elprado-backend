using System.Text.Json;
using ElPrado.Migraciones.Contracts;
using Xunit;

namespace ElPrado.Migraciones.Api.Tests;

public sealed class AgentContractsTests
{
    [Fact]
    public void Ping_pong_and_result_serialize_only_the_public_contract()
    {
        var requested = DateTimeOffset.UtcNow;
        var pong = new AgentPong("correlation", requested.AddSeconds(2));
        var result = new AgentPingResult("correlation", requested, pong.RespondedAtUtc, requested.AddSeconds(3), 42);
        var json = JsonSerializer.Serialize(new { ping = new AgentPing("correlation", requested), pong, result });
        Assert.Contains("correlationId", json);
        Assert.Contains("requestedAtUtc", json);
        Assert.Contains("respondedAtUtc", json);
        Assert.Contains("receivedAtUtc", json);
        Assert.Contains("roundTripMs", json);
        Assert.DoesNotContain("connectionId", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("token", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("secret", json, StringComparison.OrdinalIgnoreCase);
    }
}
