using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace ElPrado.Migraciones.Api.Tests;

public sealed class AgentHubTokenTests : IClassFixture<MigrationApiFactory>
{
    private readonly MigrationApiFactory _factory;
    public AgentHubTokenTests(MigrationApiFactory factory) => _factory = factory;
    [Theory]
    [InlineData("/hubs/agents", true)]
    [InlineData("/hubs/agents/negotiate", true)]
    [InlineData("/hubs/agents-other", false)]
    [InlineData("/hubs/agents/negotiate-extra", false)]
    [InlineData("/agents", false)]
    public async Task Query_token_is_accepted_only_for_exact_hub_routes(string path, bool accepted)
    {
        var context = CreateContext(path);
        await context.Options.Events.OnMessageReceived(context);
        Assert.Equal(accepted ? "query-token" : null, context.Token);
    }

    [Fact]
    public async Task Authorization_header_takes_precedence_over_query_token()
    {
        var context = CreateContext("/hubs/agents");
        context.Request.Headers.Authorization = "Bearer header-token";
        await context.Options.Events.OnMessageReceived(context);
        Assert.Null(context.Token);
    }

    private MessageReceivedContext CreateContext(string path)
    {
        var provider = _factory.Services;
        var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);
        var http = new DefaultHttpContext { RequestServices = provider };
        http.Request.Path = path;
        http.Request.QueryString = new QueryString("?access_token=query-token");
        return new MessageReceivedContext(http, new AuthenticationScheme(JwtBearerDefaults.AuthenticationScheme, null, typeof(JwtBearerHandler)), options);
    }
}
