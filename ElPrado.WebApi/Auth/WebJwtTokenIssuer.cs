using ElPrado.Dto.Dtos;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace ElPrado.WebApi.Auth;

public sealed class WebJwtTokenIssuer
{
    private readonly JwtOptions _options;
    private readonly IConfiguration _configuration;

    public WebJwtTokenIssuer(JwtOptions options, IConfiguration configuration)
    {
        _options = options;
        _configuration = configuration;
    }

    public string Issue(DtoLogin login)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        bool esUsuarioInterno = login.CodUsuario > 0;
        string role = esUsuarioInterno ? "UsuarioInterno" : "Cliente";
        bool esTesting = _configuration.GetConnectionString("DefaultConnection")?.Contains("elprado_dev", StringComparison.OrdinalIgnoreCase) ?? false;
        Claim[] claims =
        {
            new(ClaimTypes.NameIdentifier, login.CodUsuario.ToString()),
            new(ClaimTypes.Name, login.Nombre),
            new(ClaimTypes.Role, role),
            new("CodUsuario", login.CodUsuario.ToString()),
            new("CodCliente", login.CodCliente.ToString()),
            new("CodPropuesta", login.CodPropuesta.ToString()),
            new("EsTesting", esTesting.ToString())
        };
        SigningCredentials credentials = new(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.Key)),
            SecurityAlgorithms.HmacSha256);
        JwtSecurityToken token = new(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: now.Add(_options.AccessTokenLifetime).UtcDateTime,
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
