using ElPrado.Core;
using ElPrado.Data.Interfaces;
using ElPrado.Dto.Dtos;
using ElPrado.Services;
using ElPrado.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElPrado.WebApi.Controllers;

[Route("api/estadisticas/inhumaciones")]
[Authorize(Policy = "UsuarioInterno")]
public sealed class EstadisticasInhumacionesController : ControladorBase
{
    private EstadisticasInhumacionesService Estadisticas => (EstadisticasInhumacionesService)_servicio;

    public EstadisticasInhumacionesController(IUnitOfWork unitOfWork, IUserContextService userContext) : base(unitOfWork, userContext) { }

    protected override ServiceBase CrearServicio() => new EstadisticasInhumacionesService(_uow, _userContext);

    [HttpGet("resumen")]
    [ProducesResponseType(typeof(ApiResponse<DtoEstadisticasInhumacionesResumen>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<DtoEstadisticasInhumacionesResumen>), StatusCodes.Status400BadRequest)]
    public ActionResult<ApiResponse<DtoEstadisticasInhumacionesResumen>> Resumen([FromQuery] string desde, [FromQuery] string hasta)
    {
        Resultados<DtoEstadisticasInhumacionesResumen> resultado = Estadisticas.Resumen(desde, hasta);
        ApiResponse<DtoEstadisticasInhumacionesResumen> respuesta = new();
        if (resultado.HayError)
        {
            respuesta.Agregar(resultado);
            return BadRequest(respuesta);
        }
        respuesta.Data = resultado.Valor;
        return Ok(respuesta);
    }

    [HttpGet("evolucion")]
    [ProducesResponseType(typeof(ApiResponse<DtoEstadisticasInhumacionesEvolucion>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<DtoEstadisticasInhumacionesEvolucion>), StatusCodes.Status400BadRequest)]
    public ActionResult<ApiResponse<DtoEstadisticasInhumacionesEvolucion>> Evolucion([FromQuery] string desde, [FromQuery] string hasta)
    {
        Resultados<DtoEstadisticasInhumacionesEvolucion> resultado = Estadisticas.Evolucion(desde, hasta);
        ApiResponse<DtoEstadisticasInhumacionesEvolucion> respuesta = new();
        if (resultado.HayError)
        {
            respuesta.Agregar(resultado);
            return BadRequest(respuesta);
        }
        respuesta.Data = resultado.Valor;
        return Ok(respuesta);
    }
}
