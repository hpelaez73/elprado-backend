using ElPrado.Dto.Dtos;
using ElPrado.McpApi.Auth;
using ElPrado.WebApi.Auth;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Xunit;

namespace ElPrado.Tests;

public sealed class JwtSecurityTests
{
    private const string WebKey = "web-api-key-for-tests-must-have-32-bytes";
    private const string McpKey = "mcp-api-key-for-tests-must-have-32-bytes";

    [Fact]
    public void Emisores_Separados_RechazanElTokenDeLaOtraFachada()
    {
        IConfiguration configuration = new ConfigurationBuilder().Build();
        var webOptions = new ElPrado.WebApi.Auth.JwtOptions(WebKey, "https://web.test", "web-api", TimeSpan.FromHours(1));
        var mcpOptions = new ElPrado.McpApi.Auth.JwtOptions(McpKey, "https://mcp.test", "mcp-api", TimeSpan.FromHours(1));
        var webIssuer = new WebJwtTokenIssuer(webOptions, configuration);
        var mcpIssuer = new McpJwtTokenIssuer(mcpOptions, configuration);

        string webToken = webIssuer.Issue(new DtoLogin { CodCliente = 25, CodPropuesta = 100 });
        string mcpToken = mcpIssuer.Issue(new DtoLogin { CodUsuario = 7, Nombre = "Interno" }).Token;

        ClaimsPrincipal webPrincipal = Validate(webToken, webOptions.Key, webOptions.Issuer, webOptions.Audience);
        ClaimsPrincipal mcpPrincipal = Validate(mcpToken, mcpOptions.Key, mcpOptions.Issuer, mcpOptions.Audience);

        Assert.Equal("Cliente", webPrincipal.FindFirstValue(ClaimTypes.Role));
        Assert.Single(webPrincipal.FindAll(ClaimTypes.Role));
        Assert.Equal("UsuarioInterno", mcpPrincipal.FindFirstValue(ClaimTypes.Role));
        Assert.Single(mcpPrincipal.FindAll(ClaimTypes.Role));
        Assert.ThrowsAny<SecurityTokenException>(() => Validate(webToken, mcpOptions.Key, mcpOptions.Issuer, mcpOptions.Audience));
        Assert.ThrowsAny<SecurityTokenException>(() => Validate(mcpToken, webOptions.Key, webOptions.Issuer, webOptions.Audience));
    }

    [Fact]
    public void ConfiguracionJwt_SinClaveFuerte_FallaAlIniciar()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "corta",
                ["Jwt:Issuer"] = "https://web.test",
                ["Jwt:Audience"] = "web-api"
            })
            .Build();

        Assert.Throws<InvalidOperationException>(() => ElPrado.WebApi.Auth.JwtOptions.FromConfiguration(configuration));
        Assert.Throws<InvalidOperationException>(() => ElPrado.McpApi.Auth.JwtOptions.FromConfiguration(configuration));
    }

    private static ClaimsPrincipal Validate(string token, string key, string issuer, string audience)
    {
        return new JwtSecurityTokenHandler().ValidateToken(token, new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,
            ValidateAudience = true,
            ValidAudience = audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            ClockSkew = TimeSpan.Zero
        }, out _);
    }
}
