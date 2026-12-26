using ElPrado.Core;
using ElPrado.Data.Interfaces;
using ElPrado.Dto.Documents;
using ElPrado.Dto.Dtos;
using ElPrado.Reports.Interfaces;
using ElPrado.Services;
using ElPrado.Services.Interfaces;
using ElPrado.Services.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElPrado.WebApi.Controllers
{
    public class ComprobantesController : ControladorBase
    {
        private ComprobantesService comprobantesService => (_servicio as ComprobantesService)!;
        private readonly IPdfStorageService _pdfStorageService;
        private readonly IPdfService _pdfService;
        private readonly IReportImageService _reportImageService;
        private readonly IAfipWsfeGateway _afipWsfeGateway;

        public ComprobantesController(IUnitOfWork unitOfWork, IUserContextService userContext, IPdfStorageService pdfStorageService, IPdfService pdfService, IReportImageService reportImageService, IAfipWsfeGateway afipWsfeGateway) : base(unitOfWork, userContext)
        {
            _pdfStorageService = pdfStorageService;
            _pdfService = pdfService;
            _reportImageService = reportImageService;
            _afipWsfeGateway = afipWsfeGateway;
        }

        protected override ServiceBase CrearServicio()
        {
            return new ComprobantesService(_uow, _userContext);
        }

        [HttpPost("Visualizar")]
        [Authorize(Policy = "UsuarioInterno")]
        public async Task<ActionResult<ApiResponse<DtoComprobantes>>> VisualizarAsync([FromBody] DtoComprobanteReq dtoComprobante)
        {
            ApiResponse<DtoComprobantes> apiResponse = new();
            DtoComprobantes? comprobante = await comprobantesService.VisualizarAsync(dtoComprobante.CodTalonario, dtoComprobante.NroComprobante);
            if (comprobante == null)
            {
                apiResponse.Agregar("No se encontró el comprobante");
                return NotFound(apiResponse);
            }
            apiResponse.Data = comprobante;
            return apiResponse;
        }

        [HttpGet("PeriodosFacturacion")]
        [Authorize(Policy = "Autogestion")]
        public async Task<ActionResult<ApiResponse<List<int>>>> PeriodosFacturacionAsync()
        {
            ApiResponse<List<int>> apiResponse = new();

            List<int> listPeriodos = await comprobantesService.PeriodosFacturacionAsync();
            if (listPeriodos.Count == 0)
            {
                apiResponse.Agregar("No hay periodos facturados");
                return NotFound(apiResponse);
            }
            apiResponse.Data = listPeriodos;
            return apiResponse;
        }

        [HttpGet("Facturas/{periodo}")]
        [Authorize(Policy = "Autogestion")]
        public async Task<ApiResponse<IEnumerable<DtoComprobantesFacturasElectronicas>>> FacturasAsync(int periodo)
        {
            ApiResponse<IEnumerable<DtoComprobantesFacturasElectronicas>> apiResponse = new()
            {
                Data = await comprobantesService.FacturasAsync(periodo)
            };
            return apiResponse;
        }

        [HttpGet("Factura/{year}/{fileName}")]
        [Authorize(Policy = "UsuarioInterno")]
        public IActionResult DescargarFactura(string year, string fileName)
        {
            if (!_pdfStorageService.Exists(fileName, year))
                return NotFound("Archivo no encontrado.");

            var fileBytes = _pdfStorageService.ReadFile(fileName, year);
            return File(fileBytes, "application/pdf", fileName);
        }

        [HttpPost("Factura")]
        [Authorize(Policy = "Autogestion")]
        public async Task<IActionResult> DescargarFacturaAsync([FromBody] DtoComprobanteReq dtoComprobante)
        {
            DocFactura? factura = await comprobantesService.FacturaPdfAsync(dtoComprobante.CodTalonario, dtoComprobante.NroComprobante);

            if (factura == null)
            {
                return NotFound("Archivo no encontrado.");
            }

            factura.Imagenes = new DocImagenesFactura
            {
                LogoArca = _reportImageService.GetLogoArca(),
                LogoEmpresa = _reportImageService.GetLogoEmpresa(),
                SelloPagado = _reportImageService.GetSelloPagado()
            };

            var pdf = _pdfService.GenerarFactura(factura);
            return File(pdf, "application/pdf");
        }

        [AllowAnonymous]
        [HttpGet("Public/{id}")]
        public async Task<IActionResult> DescargarFacturaPublicaAsync(string id)
        {
            DtoComprobantesFacturasPublicas? dtoFactura = await comprobantesService.BuscarLinkPublicoPdfAsync(id);
            if (dtoFactura == null) return NotFound("Factura no encontrada");
            if (!dtoFactura.Activo) return NotFound("Enlace inactivo");

            /*
            if (!_pdfStorageService.Exists(dtoFactura.NombrePdf, dtoFactura.Anio.ToString()))
                return NotFound("Archivo no encontrado.");

            var fileBytes = _pdfStorageService.ReadFile(dtoFactura.NombrePdf, dtoFactura.Anio.ToString());
            return File(fileBytes, "application/pdf", dtoFactura.NombrePdf);
            */
            DtoComprobanteReq dtoComprobante = new DtoComprobanteReq
            {
                CodTalonario = dtoFactura.CodTalonario,
                NroComprobante = dtoFactura.NroComprobante
            };
            return await DescargarFacturaAsync(dtoComprobante);
        }

        #region Envio de facturas
        [HttpPost("ListadoFacturasEnviar")]
        [Authorize(Policy = "UsuarioInterno")]
        public async Task<ApiResponseListado<IEnumerable<dynamic>>> ListadoFacturasEnviarAsync([FromBody] DtoOpcionesListados opcionesListado)
        {
            return await comprobantesService.ListadoFacturasEnviarAsync(opcionesListado);
        }

        [HttpPost("RegistrarEnvio")]
        [Authorize(Policy = "UsuarioInterno")]
        public async Task<ActionResult<ApiResponse<int>>> RegistrarEnvioAsync([FromBody] DtoRegistrarEnvioListReq listSolicitud)
        {
            ApiResponse<int> apiResponse = new();
            Resultados resultado = await comprobantesService.RegistrarEnvioAsync(listSolicitud);
            if (resultado.HayError)
            {
                apiResponse.Agregar(resultado);
                return BadRequest(apiResponse);
            }
            apiResponse.Message = "Envio registrado";
            return apiResponse;
        }

        [HttpPost("ListadoColaEnvioEstados")]
        [Authorize(Policy = "UsuarioInterno")]
        public async Task<ApiResponseListado<IEnumerable<dynamic>>> ListadoColaEnvioEstadosAsync([FromBody] DtoOpcionesListados opcionesListado)
        {
            return await comprobantesService.ListadoColaEnvioEstadosAsync(opcionesListado);
        }

        #endregion

        [HttpPost("ListadoComprobantesPropuesta")]
        [Authorize(Policy = "UsuarioInterno")]
        public async Task<ApiResponseListado<IEnumerable<dynamic>>> ListadoComprobantesPropuestaAsync([FromBody] DtoOpcionesListados opcionesListado)
        {
            return await comprobantesService.ListadoComprobantesPropuestaAsync(opcionesListado);
        }

        [HttpGet("ComprobantesSinCae")]
        [Authorize(Policy = "UsuarioInterno")]
        public async Task<ApiResponse<IEnumerable<DtoComprobantesSinCae>>> ComprobantesSinCaeAsync()
        {
            ApiResponse<IEnumerable<DtoComprobantesSinCae>> apiResponse = new()
            {
                Data = await comprobantesService.ComprobantesSinCaeAsync(_afipWsfeGateway)
            };
            return apiResponse;
        }

        [HttpPost("SolicitarCae")]
        [Authorize(Policy = "UsuarioInterno")]
        public async Task<ActionResult<ApiResponse<int>>> SolicitarCaeAsync()
        {
            ApiResponse<int> apiResponse = new();
            Resultados resultado = await comprobantesService.SolicitarCaeAsync(_afipWsfeGateway);
            if (resultado.HayError)
            {
                apiResponse.Agregar(resultado);
                return BadRequest(apiResponse);
            }
            apiResponse.Message = "CAE solicitado";
            return Ok(apiResponse);
        }

        #region AFIP

        [HttpGet("Afip/EstadoServicio")]
        [Authorize(Policy = "UsuarioInterno")]
        public async Task<ApiResponse<DtoAfipWsfe>> AfipEstadoServicioAsync()
        {
            return await _afipWsfeGateway.ConsultarEstadoServicioAsync();
        }

        [HttpGet("Afip/UltimoComprobante")]
        [Authorize(Policy = "UsuarioInterno")]
        public async Task<ApiResponse<DtoAfipWsfe>> AfipUltimoComprobanteAsync([FromBody] DtoAfipWsfeUltimoReq dtoUltimoReq)
        {
            return await _afipWsfeGateway.ConsultarUltimoComprobanteAsync(dtoUltimoReq.CodTipoComprobante, dtoUltimoReq.CodTalonario);
        }

        [HttpPost("Afip/ActualizarCAE")]
        [Authorize(Policy = "UsuarioInterno")]
        public async Task<ApiResponse<DtoAfipWsfe>> AfipActualizarCAEAsync([FromBody] DtoAfipWsfeSolicitarReq dtoAfipWsfe)
        {
            return await _afipWsfeGateway.ActualizarCAEAsync(dtoAfipWsfe.CodTalonario, dtoAfipWsfe.NroComprobante);
        }

        [HttpPost("Afip/SolicitarCAE")]
        [Authorize(Policy = "UsuarioInterno")]
        public async Task<ApiResponse<DtoAfipWsfe>> AfipSolicitarCAEAsync([FromBody] DtoAfipWsfeSolicitarReq dtoAfipWsfe)
        {
            return await _afipWsfeGateway.SolicitarCAEAsync(dtoAfipWsfe.CodTalonario, dtoAfipWsfe.NroComprobante);
        }

        [HttpPost("Afip/Comprobante")]
        [Authorize(Policy = "UsuarioInterno")]
        public async Task<ApiResponse<DtoAfipWsfeConsultaDetalle>> AfipComprobanteAsync([FromBody] DtoAfipWsfeSolicitarReq dtoAfipWsfe)
        {
            ApiResponse<DtoAfipWsfeConsultaDetalle> respuesta = await _afipWsfeGateway.ConsultarComprobanteAsync(dtoAfipWsfe.CodTalonario, dtoAfipWsfe.NroComprobante);
            if (!respuesta.Success || respuesta.Data == null)
            {
                return respuesta;
            }
            await comprobantesService.EnriquecerComprobanteAfipAsync(dtoAfipWsfe.CodTalonario, dtoAfipWsfe.NroComprobante, respuesta.Data);
            return respuesta;
        }

        #endregion

    }
}
