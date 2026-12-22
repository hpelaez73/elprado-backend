using Dapper;
using ElPrado.Data.Interfaces;
using ElPrado.Dto.Dtos;

namespace ElPrado.Data.Repositories;

public sealed class EstadisticasInhumacionesRepository : RepositoryBase, IEstadisticasInhumacionesRepository
{
    public EstadisticasInhumacionesRepository(DbContext dbContext) : base(dbContext) { }

    public DtoEstadisticasInhumacionesResumenFila? Resumen(DateTime desde, DateTime hasta) =>
        _connection.QuerySingleOrDefault<DtoEstadisticasInhumacionesResumenFila>(
            "SELECT * FROM ESTADISTICAS_INHUMACIONES_RES(@desde, @hasta)",
            new { desde, hasta }, _transaction);

    public List<DtoEstadisticasInhumacionesEvolucionFila> Evolucion(DateTime desde, DateTime hasta) =>
        _connection.Query<DtoEstadisticasInhumacionesEvolucionFila>(
            "SELECT * FROM ESTADISTICAS_INHUMACIONES_EVOL(@desde, @hasta)",
            new { desde, hasta }, _transaction).ToList();
}
