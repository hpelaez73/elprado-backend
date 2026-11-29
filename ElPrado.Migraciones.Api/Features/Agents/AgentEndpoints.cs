using ElPrado.Migraciones.Api.Agents;

namespace ElPrado.Migraciones.Api.Features.Agents;

public static class AgentEndpoints
{
    public static IEndpointRouteBuilder MapAgentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/agents", (IAgentConnectionRegistry registry) => Results.Ok(registry.List()))
            .RequireAuthorization("AdminOnly");
        endpoints.MapPost("/agents/{agentId}/ping", async (string agentId, IAgentPingService pings, CancellationToken cancellationToken) =>
        {
            try
            {
                var result = await pings.PingAsync(agentId, cancellationToken);
                return result is null ? Results.NotFound() : Results.Ok(result);
            }
            catch (TimeoutException) { return Results.StatusCode(StatusCodes.Status504GatewayTimeout); }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested) { return Results.StatusCode(StatusCodes.Status504GatewayTimeout); }
        }).RequireAuthorization("AdminOnly");
        return endpoints;
    }
}
