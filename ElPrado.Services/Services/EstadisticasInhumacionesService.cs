using ElPrado.Core;
using ElPrado.Data.Interfaces;
using ElPrado.Dto.Dtos;
using System.Globalization;

namespace ElPrado.Services.Services;

public sealed class EstadisticasInhumacionesService : ServiceBase
{
    private const int MaximoMeses = 120;

    public EstadisticasInhumacionesService(IUnitOfWork unitOfWork, IUserContextService userContext) : base(unitOfWork, userContext) { }

    public Resultados<DtoEstadisticasInhumacionesResumen> Resumen(string desdeTexto, string hastaTexto)
    {
        Resultados<DtoEstadisticasInhumacionesResumen> resultado = new();
        if (!TryValidarRango(desdeTexto, hastaTexto, out DateTime desde, out DateTime hasta, out string error))
        {
            resultado.Agregar(error);
            return resultado;
        }

        DtoEstadisticasInhumacionesResumenFila fila = _uow.EstadisticasInhumaciones.Resumen(desde, hasta) ?? new();
        resultado.Valor = new DtoEstadisticasInhumacionesResumen
        {
            Desde = desde.ToString("yyyy-MM"),
            Hasta = hasta.ToString("yyyy-MM"),
            Inhumaciones = fila.Inhumaciones,
            Exhumaciones = fila.Exhumaciones,
            VariacionNeta = fila.VariacionNeta,
            InhumadosActuales = fila.InhumadosActuales
        };
        return resultado;
    }

    public Resultados<DtoEstadisticasInhumacionesEvolucion> Evolucion(string desdeTexto, string hastaTexto)
    {
        Resultados<DtoEstadisticasInhumacionesEvolucion> resultado = new();
        if (!TryValidarRango(desdeTexto, hastaTexto, out DateTime desde, out DateTime hasta, out string error))
        {
            resultado.Agregar(error);
            return resultado;
        }

        List<DtoEstadisticasInhumacionesEvolucionFila> filas = _uow.EstadisticasInhumaciones.Evolucion(desde, hasta);
        resultado.Valor = new DtoEstadisticasInhumacionesEvolucion
        {
            Desde = desde.ToString("yyyy-MM"),
            Hasta = hasta.ToString("yyyy-MM"),
            Observaciones = filas
                .OrderBy(x => x.Anio)
                .ThenBy(x => x.Mes)
                .Select(x => new DtoEstadisticasInhumacionesObservacion
                {
                    Periodo = new DateTime(x.Anio, x.Mes, 1).ToString("yyyy-MM"),
                    Inhumaciones = x.Inhumaciones,
                    Exhumaciones = x.Exhumaciones
                })
                .ToList()
        };
        return resultado;
    }

    private static bool TryValidarRango(string desdeTexto, string hastaTexto, out DateTime desde, out DateTime hasta, out string error)
    {
        bool desdeValido = TryPeriodo(desdeTexto, out desde);
        bool hastaValido = TryPeriodo(hastaTexto, out hasta);
        if (!desdeValido || !hastaValido)
        {
            error = "Los períodos desde y hasta deben tener formato YYYY-MM.";
            return false;
        }
        if (desde > hasta)
        {
            error = "El período desde no puede ser posterior a hasta.";
            return false;
        }
        if (((hasta.Year - desde.Year) * 12) + hasta.Month - desde.Month + 1 > MaximoMeses)
        {
            error = $"El rango no puede superar {MaximoMeses} meses.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool TryPeriodo(string texto, out DateTime periodo) =>
        DateTime.TryParseExact(texto, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out periodo);
}
