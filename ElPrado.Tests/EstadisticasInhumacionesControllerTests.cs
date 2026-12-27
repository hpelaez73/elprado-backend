using ElPrado.Data.Interfaces;
using ElPrado.Dto.Dtos;
using ElPrado.Services;
using ElPrado.WebApi.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Xunit;

namespace ElPrado.Tests;

public class EstadisticasInhumacionesControllerTests
{
    [Fact]
    public void Resumen_Devuelve200ParaRangoValido()
    {
        IUnitOfWork uow = Substitute.For<IUnitOfWork>();
        IEstadisticasInhumacionesRepository repositorio = Substitute.For<IEstadisticasInhumacionesRepository>();
        uow.EstadisticasInhumaciones.Returns(repositorio);
        repositorio.Resumen(Arg.Any<DateTime>(), Arg.Any<DateTime>()).Returns(new DtoEstadisticasInhumacionesResumenFila
        {
            Inhumaciones = 2, Exhumaciones = 1, VariacionNeta = 1, InhumadosActuales = 10
        });
        EstadisticasInhumacionesController controller = new(uow, Substitute.For<IUserContextService>());

        ActionResult<ApiResponse<DtoEstadisticasInhumacionesResumen>> resultado = controller.Resumen("2026-01", "2026-01");

        Assert.IsType<OkObjectResult>(resultado.Result);
    }

    [Fact]
    public void Resumen_Devuelve400ParaRangoInvalido()
    {
        IUnitOfWork uow = Substitute.For<IUnitOfWork>();
        IEstadisticasInhumacionesRepository repositorio = Substitute.For<IEstadisticasInhumacionesRepository>();
        uow.EstadisticasInhumaciones.Returns(repositorio);
        EstadisticasInhumacionesController controller = new(uow, Substitute.For<IUserContextService>());

        ActionResult<ApiResponse<DtoEstadisticasInhumacionesResumen>> resultado = controller.Resumen("2026-02", "2026-01");

        Assert.IsType<BadRequestObjectResult>(resultado.Result);
        repositorio.DidNotReceive().Resumen(Arg.Any<DateTime>(), Arg.Any<DateTime>());
    }

    [Fact]
    public void Controlador_HeredaAutorizacionDeControladorBase()
    {
        AuthorizeAttribute[] atributos = typeof(EstadisticasInhumacionesController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>()
            .ToArray();

        Assert.NotEmpty(atributos);
        Assert.Contains(atributos, atributo => atributo.Policy == "UsuarioInterno");
    }
}
