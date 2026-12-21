using ElPrado.Dto.Dtos;

namespace ElPrado.Data.Interfaces;

public interface IEstadisticasInhumacionesRepository
{
    DtoEstadisticasInhumacionesResumenFila? Resumen(DateTime desde, DateTime hasta);
    List<DtoEstadisticasInhumacionesEvolucionFila> Evolucion(DateTime desde, DateTime hasta);
}
