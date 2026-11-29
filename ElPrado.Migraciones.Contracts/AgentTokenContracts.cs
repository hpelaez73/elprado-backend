using System.Text.Json.Serialization;

namespace ElPrado.Migraciones.Contracts;

public sealed record AgentTokenRequest(string AgentId, string AgentSecret);

public sealed record AgentTokenResponse(string AccessToken, DateTimeOffset ExpiresAt);

/// <summary>Mensaje puntual enviado por la API para comprobar la conectividad de un agente.</summary>
public sealed record AgentPing(
    [property: JsonPropertyName("correlationId")] string CorrelationId,
    [property: JsonPropertyName("requestedAtUtc")] DateTimeOffset RequestedAtUtc);

/// <summary>Respuesta del agente a un <see cref="AgentPing"/>.</summary>
public sealed record AgentPong(
    [property: JsonPropertyName("correlationId")] string CorrelationId,
    [property: JsonPropertyName("respondedAtUtc")] DateTimeOffset RespondedAtUtc);

/// <summary>Resultado administrativo de un ping. No contiene datos de transporte ni credenciales.</summary>
public sealed record AgentPingResult(
    [property: JsonPropertyName("correlationId")] string CorrelationId,
    [property: JsonPropertyName("requestedAtUtc")] DateTimeOffset RequestedAtUtc,
    [property: JsonPropertyName("respondedAtUtc")] DateTimeOffset RespondedAtUtc,
    [property: JsonPropertyName("receivedAtUtc")] DateTimeOffset ReceivedAtUtc,
    [property: JsonPropertyName("roundTripMs")] long RoundTripMs);
