using ElPrado.Data.Repositories;

namespace ElPrado.Data.Interfaces
{
    public interface IUnitOfWork : IDisposable
    {
        CampaniasRepository Campanias { get; }
        ClientesRepository Clientes { get; }
        ColaEnvioFacturaRepository ColaEnvioFactura { get; }
        ComentariosObituariosRepository ComentariosObituarios { get; }
        ComprobantesRepository Comprobantes { get; }
        CondolenciasObituariosRepository CondolenciasObituarios { get; }
        ConfigCuotasPeriodicasRepository ConfigCuotasPeriodicas { get; }
        ConfiguracionGeneralRepository ConfiguracionGeneral { get; }
        ContratosRepository Contratos { get; }
        CuentasCorrientesRepository CuentasCorrientes { get; }

        DomiciliosRepository Domicilios { get; }
        IEstadisticasRepository Estadisticas { get; }
        IEstadisticasInhumacionesRepository EstadisticasInhumaciones { get; }
        InhumadosRepository Inhumados { get; }

        LogsRepository LogsRepository { get; }
        MediosCobrosRepository MediosCobros { get; }
        MercadoPagoRepository MercadoPago { get; }
        MovimientosFondosRepository MovimientosFondos { get; }
        ObituariosRepository Obituarios { get; }

        ParcelasRepository Parcelas { get; }
        PlanesVentasRepository PlanesVentas { get; }
        PropuestasRepository Propuestas { get; }
        ProcesosSistemasRepository ProcesosSistemas { get; }

        RefreshTokensRepository RefreshTokens { get; }
        RecuperacionesClaveRepository RecuperacionesClave { get; }
        ServiciosModelosRepository ServiciosModelos { get; }
        ServiciosObituariosRepository ServiciosObituarios { get; }
        SuscripcionesObituariosRepository SuscripcionesObituarios { get; }

        UsuariosRepository Usuarios { get; }
        VariosSeguridadRepository VariosSeguridad { get; }

        void Commit();
        void Rollback();

        Task CommitAsync();
        Task RollbackAsync();
    }
}
