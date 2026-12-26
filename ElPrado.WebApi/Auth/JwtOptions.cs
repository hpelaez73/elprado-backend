namespace ElPrado.WebApi.Auth;

public sealed record JwtOptions(string Key, string Issuer, string Audience, TimeSpan AccessTokenLifetime)
{
    public static JwtOptions FromConfiguration(IConfiguration configuration)
    {
        string key = configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("Falta configurar Jwt:Key.");
        string issuer = configuration["Jwt:Issuer"]
            ?? throw new InvalidOperationException("Falta configurar Jwt:Issuer.");
        string audience = configuration["Jwt:Audience"]
            ?? throw new InvalidOperationException("Falta configurar Jwt:Audience.");
        int lifetimeHours = configuration.GetValue<int?>("Jwt:AccessTokenLifetimeHours") ?? 24;

        if (string.IsNullOrWhiteSpace(key) || System.Text.Encoding.UTF8.GetByteCount(key) < 32)
            throw new InvalidOperationException("Jwt:Key debe tener al menos 256 bits.");
        if (string.IsNullOrWhiteSpace(issuer)) throw new InvalidOperationException("Jwt:Issuer no puede estar vacío.");
        if (string.IsNullOrWhiteSpace(audience)) throw new InvalidOperationException("Jwt:Audience no puede estar vacío.");
        if (lifetimeHours <= 0) throw new InvalidOperationException("Jwt:AccessTokenLifetimeHours debe ser mayor que cero.");

        return new JwtOptions(key, issuer, audience, TimeSpan.FromHours(lifetimeHours));
    }
}
