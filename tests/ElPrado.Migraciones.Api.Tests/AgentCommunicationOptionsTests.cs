using ElPrado.Migraciones.Api.Authentication;
using Microsoft.Extensions.Options;
using Xunit;

namespace ElPrado.Migraciones.Api.Tests;

public sealed class AgentCommunicationOptionsTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(60)]
    public void Ping_timeout_accepts_supported_range(int timeout)
    {
        new AgentCommunicationOptions { PingTimeoutSeconds = timeout }.Validate();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(61)]
    public void Ping_timeout_rejects_invalid_range(int timeout)
    {
        Assert.Throws<OptionsValidationException>(() => new AgentCommunicationOptions { PingTimeoutSeconds = timeout }.Validate());
    }
}
