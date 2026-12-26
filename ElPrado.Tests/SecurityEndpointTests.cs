using ElPrado.WebApi.Controllers;
using Microsoft.AspNetCore.Authorization;
using System.Reflection;
using Xunit;

namespace ElPrado.Tests;

public sealed class SecurityEndpointTests
{
    [Fact]
    public void ValuesController_NoEstaIncluidoEnElEnsambladoDeLaApi()
    {
        Type[] controllerTypes = typeof(LoginController).Assembly.GetTypes();

        Assert.DoesNotContain(controllerTypes, type =>
            type.Name.Equals("ValuesController", StringComparison.Ordinal));
    }

    [Fact]
    public void RutasSensibles_ExigenLaPoliticaEsperada()
    {
        Assert.Equal("UsuarioInterno", PolicyOf<LoginController>(nameof(LoginController.BorrarCliente)));
        Assert.Equal("Autogestion", PolicyOf<PropuestasController>(nameof(PropuestasController.Detalle)));
        Assert.Equal("Autogestion", PolicyOf<CuentasCorrientesController>(nameof(CuentasCorrientesController.SolicitudMercadoPagoAsync)));
        Assert.Equal("Autogestion", PolicyOf<ComprobantesController>(nameof(ComprobantesController.DescargarFacturaAsync)));
    }

    [Fact]
    public void EndpointsDeAcceso_Publico_SeDeclaranAnonimos()
    {
        MethodInfo loginCliente = typeof(LoginController).GetMethod(nameof(LoginController.LoginCliente))!;
        MethodInfo registrar = typeof(LoginController).GetMethod(nameof(LoginController.RegistrarCliente))!;

        Assert.NotNull(loginCliente.GetCustomAttribute<AllowAnonymousAttribute>());
        Assert.NotNull(registrar.GetCustomAttribute<AllowAnonymousAttribute>());
    }

    private static string? PolicyOf<TController>(string methodName)
    {
        MethodInfo method = typeof(TController).GetMethod(methodName)!;
        return method.GetCustomAttribute<AuthorizeAttribute>()?.Policy;
    }
}
