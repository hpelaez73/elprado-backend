namespace ElPrado.McpApi.Contracts;

public sealed record HealthStatus(string Service, string Status, string Version);
