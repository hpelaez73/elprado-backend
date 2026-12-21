using ElPrado.Data.Interfaces;
using ElPrado.Dto.Dtos;
using ElPrado.Services;
using ElPrado.Services.Services;
using NSubstitute;
using System.Text.Json;
using Xunit;

namespace ElPrado.Tests;

public class EstadisticasInhumacionesServiceTests
{
    [Theory]
    [InlineData("2026-2", "2026-03")]
    [InlineData("2026-01", "2026-13")]
    [InlineData("2026-03", "2026-02")]
    public void Resumen_RechazaPeriodoInvalidoSinConsultarRepositorio(string desde, string hasta)
    {
        IUnitOfWork uow = Substitute.For<IUnitOfWork>();
        IEstadisticasInhumacionesRepository repositorio = Substitute.For<IEstadisticasInhumacionesRepository>();
        uow.EstadisticasInhumaciones.Returns(repositorio);
        EstadisticasInhumacionesService servicio = new(uow, Substitute.For<IUserContextService>());

        var resultado = servicio.Resumen(desde, hasta);

        Assert.True(resultado.HayError);
        repositorio.DidNotReceive().Resumen(Arg.Any<DateTime>(), Arg.Any<DateTime>());
    }

    [Fact]
    public void Resumen_ExponeLosCuatroKpiAgregadosSinDatosIndividuales()
    {
        IUnitOfWork uow = Substitute.For<IUnitOfWork>();
        IEstadisticasInhumacionesRepository repositorio = Substitute.For<IEstadisticasInhumacionesRepository>();
        uow.EstadisticasInhumaciones.Returns(repositorio);
        repositorio.Resumen(Arg.Any<DateTime>(), Arg.Any<DateTime>()).Returns(new DtoEstadisticasInhumacionesResumenFila
        {
            Inhumaciones = 10, Exhumaciones = 3, VariacionNeta = 7, InhumadosActuales = 42
        });
        EstadisticasInhumacionesService servicio = new(uow, Substitute.For<IUserContextService>());

        var resultado = servicio.Resumen("2026-01", "2026-02");
        string json = JsonSerializer.Serialize(resultado.Valor);

        Assert.False(resultado.HayError);
        Assert.Equal(7, resultado.Valor!.VariacionNeta);
        Assert.Contains("\"desde\"", json);
        Assert.Contains("\"inhumadosActuales\":42", json);
        Assert.DoesNotContain("codInhumado", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Evolucion_ConservaMesesCeroYOrdenaObservaciones()
    {
        IUnitOfWork uow = Substitute.For<IUnitOfWork>();
        IEstadisticasInhumacionesRepository repositorio = Substitute.For<IEstadisticasInhumacionesRepository>();
        uow.EstadisticasInhumaciones.Returns(repositorio);
        repositorio.Evolucion(Arg.Any<DateTime>(), Arg.Any<DateTime>()).Returns(new List<DtoEstadisticasInhumacionesEvolucionFila>
        {
            new() { Anio = 2026, Mes = 2, Inhumaciones = 0, Exhumaciones = 0 },
            new() { Anio = 2026, Mes = 1, Inhumaciones = 2, Exhumaciones = 1 }
        });
        EstadisticasInhumacionesService servicio = new(uow, Substitute.For<IUserContextService>());

        var resultado = servicio.Evolucion("2026-01", "2026-02");

        Assert.False(resultado.HayError);
        Assert.Collection(resultado.Valor!.Observaciones,
            enero => Assert.Equal("2026-01", enero.Periodo),
            febrero => { Assert.Equal("2026-02", febrero.Periodo); Assert.Equal(0, febrero.Inhumaciones); });
    }

    [Fact]
    public void Resumen_SinFilaDelProcedimientoDevuelveKpiEnCero()
    {
        IUnitOfWork uow = Substitute.For<IUnitOfWork>();
        IEstadisticasInhumacionesRepository repositorio = Substitute.For<IEstadisticasInhumacionesRepository>();
        uow.EstadisticasInhumaciones.Returns(repositorio);
        EstadisticasInhumacionesService servicio = new(uow, Substitute.For<IUserContextService>());

        var resultado = servicio.Resumen("2026-01", "2026-01");

        Assert.False(resultado.HayError);
        Assert.Equal(0, resultado.Valor!.Inhumaciones);
        Assert.Equal(0, resultado.Valor.Exhumaciones);
    }
}
