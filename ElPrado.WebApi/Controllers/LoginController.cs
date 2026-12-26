using ElPrado.Core;
using ElPrado.Data.Interfaces;
using ElPrado.Dto.Dtos;
using ElPrado.Services;
using ElPrado.Services.Interfaces;
using ElPrado.Services.Services;
using ElPrado.WebApi.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ElPrado.WebApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public sealed class LoginController : ControllerBase
    {
        private readonly WebJwtTokenIssuer _tokenIssuer;
        private readonly IUnitOfWork _uow;
        private readonly IUserContextService _userContext;
        private readonly IRecuperacionClaveEmailService _recuperacionClaveEmail;

        public LoginController(WebJwtTokenIssuer tokenIssuer, IUnitOfWork unitOfWork, IUserContextService userContext, IRecuperacionClaveEmailService recuperacionClaveEmail)
        {
            _tokenIssuer = tokenIssuer;
            _uow = unitOfWork;
            _userContext = userContext;
            _recuperacionClaveEmail = recuperacionClaveEmail;
        }

        [HttpPost("Usuario")]
        [AllowAnonymous]
        public ActionResult<ApiResponse<DtoLogin>> LoginUsuario([FromBody] DtoLoginUsuario alta)
        {
            using LoginService loginService = new(_uow, _userContext);
            ApiResponse<DtoLogin> apiResponse = new();
            DtoLogin? login = loginService.Login(alta.Alias, alta.Clave);
            if (login != null)
            {
                login.Token = _tokenIssuer.Issue(login);
                apiResponse.Data = login;
                return apiResponse;
            }
            else
            {
                apiResponse.Agregar("Clave inválida o usuario inexistente");
                return Unauthorized(apiResponse);
            }
        }

        [HttpPost("Cliente")]
        [AllowAnonymous]
        public ActionResult<ApiResponse<DtoLogin>> LoginCliente([FromBody] DtoLoginCliente alta)
        {
            using LoginService loginService = new(_uow, _userContext);
            ApiResponse<DtoLogin> apiResponse = new();
            DtoLogin? login = loginService.Login(alta.Propuesta, alta.DniCuit, alta.Clave);
            if (login != null)
            {
                login.Token = _tokenIssuer.Issue(login);
                apiResponse.Data = login;
                return apiResponse;
            }
            else
            {
                apiResponse.Agregar("Clave inválida o cliente inexistente");
                return Unauthorized(apiResponse);
            }
        }

        [HttpPost("RenovarToken")]
        [AllowAnonymous]
        public ActionResult<ApiResponse<DtoLogin>> RenovarToken([FromBody] DtoRefreshToken alta)
        {
            using LoginService loginService = new(_uow, _userContext);
            ApiResponse<DtoLogin> apiResponse = new();
            DtoLogin? login = loginService.RenovarToken(alta.RefreshToken);
            if (login != null)
            {
                login.Token = _tokenIssuer.Issue(login);
                apiResponse.Data = login;
                return apiResponse;
            }
            else
            {
                apiResponse.Agregar("Refresh token inválido");
                return Unauthorized(apiResponse);
            }
        }

        [HttpPost("Registrar")]
        [AllowAnonymous]
        public ActionResult<ApiResponse<int>> RegistrarCliente([FromBody] DtoLoginClienteAlta altaCliente)
        {
            using LoginService loginService = new(_uow, _userContext);
            ApiResponse<int> apiResponse = new();
            Resultados resultado = loginService.Registrar(altaCliente);
            if (resultado.HayError)
            {
                apiResponse.Agregar(resultado);
                return BadRequest(apiResponse);
            }
            apiResponse.Message = "Usuario creado exitosamente";
            return apiResponse;
        }

        [HttpPost("SolicitarRecuperacionCliente")]
        [AllowAnonymous]
        public async Task<ActionResult<ApiResponse<int>>> SolicitarRecuperacionCliente([FromBody] DtoSolicitudRecuperacionCliente solicitud)
        {
            const string mensajeGenerico = "Si los datos corresponden a una cuenta recuperable, recibirás un correo con las instrucciones.";
            ApiResponse<int> apiResponse = new()
            {
                Message = mensajeGenerico
            };
            if (solicitud.Propuesta <= 0 || solicitud.DniCuit <= 0) return BadRequest(apiResponse);

            using LoginService loginService = new(_uow, _userContext);
            string? ipSolicitud = HttpContext.Connection.RemoteIpAddress?.ToString();
            Resultados<DtoEmailRecuperacionClave> resultado = await loginService.SolicitarRecuperacionClienteAsync(solicitud, ipSolicitud);
            if (resultado.Valor != null)
            {
                await _recuperacionClaveEmail.EnviarEnlaceAsync(resultado.Valor.Email, resultado.Valor.Token);
            }
            return apiResponse;
        }

        [HttpPost("RestablecerClaveCliente")]
        [AllowAnonymous]
        public async Task<ActionResult<ApiResponse<int>>> RestablecerClaveCliente([FromBody] DtoRestablecerClaveCliente solicitud)
        {
            using LoginService loginService = new(_uow, _userContext);
            ApiResponse<int> apiResponse = new();
            Resultados<DtoEmailAvisoClave> resultado = await loginService.RestablecerClaveClienteAsync(solicitud, HttpContext.Connection.RemoteIpAddress?.ToString());
            if (resultado.HayError)
            {
                apiResponse.Agregar(resultado);
                return BadRequest(apiResponse);
            }

            if (resultado.Valor != null) await _recuperacionClaveEmail.EnviarAvisoAsync(resultado.Valor.Email);
            apiResponse.Message = "La clave fue restablecida correctamente.";
            return apiResponse;
        }

        [HttpDelete("{id}")]
        [Authorize(Policy = "UsuarioInterno")]
        public ActionResult<ApiResponse<int>> BorrarCliente(int id)
        {
            using LoginService loginService = new(_uow, _userContext);
            ApiResponse<int> apiResponse = new();
            Resultados resultado = loginService.BorrarCliente(id);
            if (resultado.HayError)
            {
                apiResponse.Agregar(resultado);
                return BadRequest(apiResponse);
            }
            apiResponse.Data = id;
            apiResponse.Message = "Usuario eliminado";
            return apiResponse;
        }

    }
}
