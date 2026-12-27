# Remediación de hallazgos críticos de seguridad

**Estado:** Completado
**Fecha:** 2026-12-23
**Autor:** Codex
**Aprobación:** Versión inicial aprobada explícitamente el 2026-12-23. Ajuste de alcance aprobado por el solicitante el 2026-12-26 al indicar que avancemos con las tareas pendientes tras confirmar que no dispone de Staging.

## Contexto y objetivo

La auditoría `docs/auditoria-seguridad-2026-12.md` identifica ocho exposiciones críticas: divulgación de credenciales, falsificación de JWT, inyección SQL, toma de cuentas de clientes, eliminación anónima de credenciales, ausencia de autorización por perfil/propiedad, inyección en listados y acceso Firebird privilegiado compartido.

El objetivo es cerrar esos vectores sin alterar la separación existente entre WebApi, McpApi y Afip.WebApi. La entrega se divide en contención inmediata y remediación coordinada para minimizar la ventana de exposición y permitir rotaciones reversibles de binarios, sin reactivar secretos comprometidos.

## Alcance

- Incluido:
  - Eliminar la respuesta que expone configuración sensible en `GET /Values`.
  - Reemplazar la configuración y validación JWT de WebApi y McpApi, con secretos independientes por fachada y tokens no interoperables.
  - Definir los perfiles `Cliente` y `UsuarioInterno`, aplicar políticas y validar la pertenencia de recursos en la capa de servicios/datos.
  - Parametrizar el inicio de sesión interno y los filtros de listados genéricos.
  - Impedir el alta que sobrescribe cuentas de clientes y restringir la baja de una clave web a usuarios internos.
  - Preparar la configuración de despliegue sin secretos versionados, relevar privilegios Firebird y documentar rotación/rollback. No se requiere disponer de Staging para cerrar esta spec.
- Excluido:
  - Hallazgos clasificados como altos o menores: hash SHA-1 de clientes, refresh tokens, AFIP expuesta, IA sin autorización, archivos, CORS, logs, TLS, CI/CD y actualización de .NET.
  - Una nueva jerarquía de administrador; los flags de administración actuales no se redefinen en este cambio.

## Requerimientos funcionales

| ID | Comportamiento verificable |
|---|---|
| RF-01 | `GET /Values` deja de existir y no se expone configuración ni cadena de conexión mediante otro endpoint de diagnóstico. |
| RF-02 | WebApi y McpApi solo aceptan JWT firmados con su propia clave, emisor y audiencia configurados; un token emitido por una fachada es rechazado por la otra. |
| RF-03 | Todo JWT emitido contiene exactamente uno de los roles `Cliente` o `UsuarioInterno`; los claims de identidad existentes (`CodCliente`, `CodPropuesta`, `CodUsuario`) se preservan según el perfil. |
| RF-04 | Un `Cliente` solo puede acceder a la autogestión de su propuesta, deuda/cuotas, pagos y comprobantes que correspondan a sus claims; los CRUD, listados genéricos y operaciones administrativas requieren `UsuarioInterno`. |
| RF-05 | La pertenencia se comprueba del lado servidor antes de devolver, generar, modificar o descargar recursos; un identificador enviado por el cliente no amplía sus permisos. |
| RF-06 | `DELETE api/Login/{id}` requiere el rol `UsuarioInterno`; anónimos y clientes reciben rechazo de autorización. |
| RF-07 | El registro de cliente rechaza una cuenta ya registrada sin modificar su email ni su clave; la recuperación se realiza exclusivamente por el flujo de email existente. |
| RF-08 | Las búsquedas de usuarios usan parámetros Dapper. La migración de contraseñas internas a BCrypt queda fuera de esta spec y se definirá en una especificación posterior compatible con los consumidores Delphi. |
| RF-09 | Los valores de filtros, rangos y listas de `FuncionesListados` se entregan como parámetros Dapper; los nombres de campo, operadores y ordenamientos continúan restringidos a las listas blancas de configuración. |
| RF-10 | Las aplicaciones no almacenan credenciales Firebird en archivos versionados y las reciben desde configuración externa. Por decisión aceptada, las aplicaciones de El Prado y Delphi comparten una única identidad Firebird con privilegios administrativos; esta spec no exige mínimo privilegio ni identidades separadas. El riesgo de que una credencial comprometida habilite cambios administrativos en la base se registra explícitamente. Los cambios operativos en Producción requieren una ventana y autorización explícitas. No se exige Staging. |

## Restricciones y decisiones

- Los secretos se suministran fuera del repositorio mediante variables de entorno, systemd credentials o `EnvironmentFile` con permisos restrictivos. No se escriben valores reales en código, documentación, pruebas ni scripts versionados.
- La decisión de usar una única identidad Firebird administrativa compartida por aplicaciones web y Delphi está registrada en [ADR-0001](../../docs/adr/0001-identidad-firebird-administrativa-compartida.md). Es una aceptación explícita de riesgo operativo; no debe describirse como mínimo privilegio. La cuenta concreta y su mecanismo de provisión se administran fuera del repositorio.
- WebApi y McpApi tendrán claves de al menos 256 bits, `Issuer` y `Audience` propios. La validación JWT exige firma, emisor, audiencia y vencimiento. Rotar claves invalida los tokens anteriores.
- `Cliente` conserva exclusivamente las rutas de autogestión acordadas. Las rutas internas y los listados genéricos se protegen por política, y la autorización de propiedad se aplica también en servicios/repositorios para impedir bypass desde rutas futuras.
- La parametrización de listados deberá conservar los contratos de respuesta y la paginación vigente. Los fragmentos estructurales de SQL solo pueden provenir de la configuración interna validada.
- Antes de crear o cambiar cuentas Firebird, se relevarán roles, permisos efectivos, objetos y operaciones usando evidencia disponible en Desarrollo. No se aplicará DDL/DML ni se rotará una clave real de Producción sin autorización operativa explícita. Desarrollo es el único entorno de validación disponible; nunca se usa Producción para pruebas.
- No hay fase de roadmap aplicable. La documentación operativa duradera se consolidará al cierre mediante `$sdd-close` si la implementación es aprobada y completada.

## Casos de error y flujo

- Configuración JWT incompleta, vacía o débil: la aplicación falla al iniciar, sin registrar el secreto.
- JWT con firma, emisor, audiencia o vencimiento inválidos: respuesta 401. Rol insuficiente: 403. Recurso ajeno: 404, sin revelar su existencia ni sus datos.
- Alta de cliente para una cuenta existente: error de negocio sin mutaciones. Los datos inexistentes también deben evitar revelar si una cuenta se encuentra registrada.
- La autenticación interna preserva temporalmente el contrato actual de clave hasta que la futura spec de BCrypt, incluida su migración coordinada con Delphi, sea aprobada e implementada.
- Filtro no permitido, tipo inválido, rango inválido o paginación fuera de límite: se rechaza antes de ejecutar SQL.
- Si no puede verificarse en Desarrollo el alcance de permisos requerido, la creación de cuentas/rotación se registra como bloqueada y no se ejecuta parcialmente. La ausencia de Staging se documenta como limitación aceptada, no como criterio fallido.

## Diseño técnico y componentes

- Centralizar emisión y validación JWT de WebApi en opciones tipadas equivalentes a las ya presentes en McpApi. Registrar políticas de autorización y un servicio de contexto que exponga el perfil autenticado.
- Emitir rol desde `LoginController` para clientes y usuarios internos, y desde `McpJwtTokenIssuer` para usuarios internos. Mantener McpApi autenticada únicamente con su configuración JWT propia.
- Declarar explícitamente las políticas por controlador/acción. En los servicios que reciben propuesta, cliente, cuota o comprobante, derivar el alcance desde `IUserContextService`, en vez de confiar en IDs del request.
- Reemplazar `UsuariosRepository.Buscar` por consultas parametrizadas, preservando el contrato actual de credenciales hasta la futura spec de BCrypt.
- Cambiar `FuncionesListados` para producir SQL parametrizado y una colección de parámetros única, reutilizada tanto para el conteo como para la consulta paginada.
- Eliminar secretos de configuraciones rastreadas y documentar un runbook de preflight, migración de cuentas Firebird, rotación, comprobación y rollback de binarios.

## Esquema de datos

- No se modifica el esquema de credenciales de clientes en esta especificación.

## Tests esperados / criterios de aceptación

| ID | RF relacionado | Condición / resultado esperado |
|---|---|---|
| T-01 | RF-01 | Solicitar `/Values` retorna 404 y ninguna respuesta de diagnóstico contiene una cadena de conexión. |
| T-02 | RF-02, RF-03 | Tokens con clave, emisor, audiencia o vencimiento incorrectos retornan 401; un token MCP es rechazado por WebApi y viceversa; los tokens válidos incluyen un único rol esperado. |
| T-03 | RF-04, RF-05, RF-06 | Cliente puede operar únicamente sobre recursos propios; el mismo cliente recibe rechazo al solicitar un recurso ajeno, CRUD/listados internos o `DELETE api/Login/{id}`. UsuarioInterno conserva las rutas internas autorizadas. |
| T-04 | RF-07 | Registrar un cliente existente no cambia email, clave ni hash; la cuenta no registrada conserva el comportamiento de alta previsto. |
| T-05 | RF-08 | Alias, contraseña e ID con payloads de inyección no alteran la consulta ni el contrato vigente de autenticación interna. |
| T-06 | RF-09 | Valores maliciosos en valor, hasta y lista no se interpolan; filtros válidos mantienen total, orden y paginación esperados. |
| T-07 | RF-10 | La configuración versionada no contiene credenciales Firebird y los despliegues previstos admiten secretos externos. En Desarrollo se verifica que los servicios reciban la identidad Firebird administrativa compartida desde configuración externa, sin imprimir sus valores. La aceptación de esta identidad compartida y su riesgo quedan registrados en ADR-0001; no se exige crear cuentas separadas ni grants de mínimo privilegio. No se usa Producción como sustituto de Staging. |

## Preguntas abiertas

Ninguna bloqueante para iniciar la implementación. El preflight técnico y la autorización operativa son condiciones de ejecución de la migración Firebird, no decisiones de producto pendientes.

## Historia de cambios de la spec

- 2026-12-23 — Creación en estado Borrador a partir de la auditoría de seguridad y las decisiones de alcance acordadas.
- 2026-12-23 — Aprobación humana explícita e inicio de la ejecución.
- 2026-12-25 — El solicitante retira BCrypt y toda modificación de esquema de `USUARIOS` de esta spec para resolverlos en una especificación posterior compatible con Delphi. Se conserva únicamente la parametrización de búsquedas de usuarios.
- 2026-12-26 — A pedido del solicitante, se retira Staging como prerrequisito: el equipo trabaja únicamente con Desarrollo y Producción. La validación se limita a Desarrollo; Producción requiere autorización y ventana operativa explícitas. Ajuste aprobado al instruir continuar con las tareas pendientes.
- 2026-12-27 — El solicitante decide usar una única identidad Firebird con privilegios administrativos en aplicaciones web y Delphi. Se retira de RF-10/T-07 el requisito de mínimo privilegio y segregación por servicio; el riesgo residual queda registrado en ADR-0001.
- 2026-12-27 — Cierre SDD: tareas y criterios de la spec completados con validación en Desarrollo. La rotación de credenciales históricas en Producción y cualquier cambio operativo productivo permanecen fuera del cierre, pendientes de ventana y autorización.
