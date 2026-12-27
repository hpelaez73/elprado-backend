# Runbook de configuración Firebird y rotación

Este procedimiento aplica a `ElPrado.WebApi`, `ElPrado.McpApi`, `ElPrado.Workers` y `Afip.WebApi`. El repositorio no contiene un entorno Staging operativo; las pruebas se hacen en Desarrollo. Producción no se usa para pruebas.

## Estado conocido

- Se quitaron usuario y contraseña de Firebird de los JSON de configuración encontrados en WebApi, McpApi, Workers y Afip.WebApi, incluida la guía de instalación. Esos valores deben considerarse expuestos porque estuvieron en Git y su historial; retirar el texto no rota credenciales.
- Se eliminó `ElPrado.WebApi/appsettings.Staging.json` por solicitud del responsable del repositorio, ya que no se utiliza Staging. El `Dockerfile` ya no fuerza ese entorno; el despliegue debe definir `ASPNETCORE_ENVIRONMENT` según corresponda.
- WebApi y McpApi ya leen `Jwt:Key`, `Jwt:Issuer` y `Jwt:Audience` a través de configuración .NET. Variables compatibles: `Jwt__Key`, `Jwt__Issuer`, `Jwt__Audience`.
- La configuración .NET admite sobreescribir conexiones con `ConnectionStrings__DefaultConnection`. La infraestructura de cada servicio debe comprobar que inyecta esa variable antes de quitar la configuración actual.
- No se verificaron usuarios ni privilegios efectivos de Firebird desde este inventario estático. Eso requiere acceso a la instancia de Desarrollo.

## Carga de configuración comprobada en el repositorio

- **WebApi:** `Program.cs` carga `appsettings.json`, después `appsettings.{ASPNETCORE_ENVIRONMENT}.json` y por último variables de entorno. La captura entregada por el usuario confirma que Visual Studio ejecuta el perfil IIS Express con `ASPNETCORE_ENVIRONMENT=Development`. Existe un `appsettings.Development.json` local ignorado por Git; debe tratarse como configuración local con secretos. La clave JWT local se lee desde ese archivo/configuración y debe migrarse a un almacén local no versionado.
- **McpApi:** carga `appsettings.json`, `appsettings.{EnvironmentName}.json` y variables de entorno. `appsettings.Development.json` sigue rastreado, pero ya no contiene usuario ni contraseña Firebird. La fábrica compartida requiere `FIREBIRD_USER` y `FIREBIRD_PASSWORD`.
- **Workers:** carga `workersettings.json`, `workersettings.{DOTNET_ENVIRONMENT}.json` y variables de entorno. Hay un `workersettings.Development.json` local ignorado; el perfil de Visual Studio usa `DOTNET_ENVIRONMENT=Development`. Su unit file Linux carga `/etc/elprado/firebird.env`.
- **Afip.WebApi:** usa la configuración estándar de `WebApplication.CreateBuilder`, que carga archivos `appsettings` y variables de entorno. Se agregó `appsettings.Development.json` apuntando al archivo local de Desarrollo (mismo destino ya configurado para McpApi), sin usuario/contraseña. Su fábrica requiere `FIREBIRD_USER` y `FIREBIRD_PASSWORD`. `Afip.WebApi/Instalacion/apiwsfe.service` carga `/etc/elprado/firebird.env`.
- **Ejecución local:** existe `.env.local` ignorado por Git, pero no se asumió que Visual Studio lo cargue automáticamente. El usuario confirmó que ya tiene configuradas en el entorno de Windows las variables `FIREBIRD_USER` y `FIREBIRD_PASSWORD`; Visual Studio debe heredar el entorno al iniciarse (si se agregaron después de abrir Visual Studio, reiniciarlo).
- **Validación desde Visual Studio (2026-12-27):** el usuario confirmó consultas reales en Desarrollo desde la aplicación, tanto autenticado como cliente como usuario interno. Esto confirma que la aplicación probada pudo autenticarse y consultar Firebird con la configuración externa disponible; no se expusieron credenciales ni datos de respuesta en el registro. Afip.WebApi y Workers aún requieren validación propia.
- **Docker:** el `Dockerfile` ya no fija Staging ni un entorno concreto; el contenedor recibe `ASPNETCORE_ENVIRONMENT` desde el despliegue, y la aplicación usa Production como fallback al cargar su archivo de entorno. Las variables Firebird deben inyectarse también desde la configuración de ejecución del contenedor.
- Todas las fábricas Firebird ahora fallan con error de configuración si falta `FIREBIRD_USER` o `FIREBIRD_PASSWORD`. Instrucciones Windows/Linux para configurarlas están en el README raíz. Los unit files versionados de Workers, McpApi y Afip.WebApi apuntan a `/etc/elprado/firebird.env`.

## Preparación antes de un cambio

1. Confirmar por escrito el servicio y entorno objetivo. Para validación funcional, el destino debe ser Desarrollo y su base de datos debe confirmarse como de desarrollo antes de ejecutar solicitudes que lean o escriban.
2. Revisar configuración efectiva del proceso sin imprimir secretos: nombre de host, ruta/base, usuario Firebird y origen de cada valor (archivo, variable de entorno o almacén de secretos). No registrar claves ni cadenas completas en logs, tickets o consola compartida.
3. En Desarrollo, verificar de forma segura qué identidad compartida recibe cada proceso y registrar su alcance efectivo sin exponer nombres/secretos innecesariamente. El responsable decidió mantener una identidad administrativa común para aplicaciones web y Delphi; no se exige mapear grants mínimos por servicio ni crear usuarios separados dentro de esta remediación.
4. Preparar los secretos fuera del repositorio. En Linux/systemd, usar un `EnvironmentFile` dedicado con permisos `0600` y propietario `root`, o un gestor de secretos equivalente. Inyectar las claves por entorno del servicio; no poner valores en unit files versionados.
5. Mantener disponible la configuración anterior de Desarrollo para rollback, almacenada fuera del repositorio y con acceso restringido.

## Inventario preliminar de permisos por servicio

Este mapa sale del registro de dependencias y del SQL visible en el repositorio. Documenta qué datos toca cada servicio y ayuda a evaluar el impacto de la identidad compartida. No es una lista final de `GRANT`; la decisión aceptada es usar una única identidad administrativa compartida, no derivar grants independientes por aplicación.

| Servicio | Acceso observado en código | Alcance mínimo a validar en Desarrollo |
| --- | --- | --- |
| `ElPrado.WebApi` | `IUnitOfWork` expone los repositorios de la API; además lee `CONFIGURACION_LOCAL` y lee/escribe `DP_KEYS` para Data Protection. Las operaciones CRUD construyen SQL para entidades y hay llamadas a procedimientos. | Inventariar endpoints usados y entidades/procedimientos invocados. Conceder `SELECT` y operaciones de escritura sólo sobre esos objetos; `DP_KEYS` requiere `SELECT` e `INSERT`. Revisar `EXECUTE` de cada procedimiento y dependencias internas. |
| `ElPrado.McpApi` | Registra `IUnitOfWork` y los servicios de propuestas, cuentas corrientes, modelos/servicios y comprobantes; `DbContext` construye la conexión. Los endpoints de negocio hacen consultas y algunas operaciones registran acciones o pagos. | Separar consultas de mutaciones por endpoint: `SELECT` para lectura y `EXECUTE`/DML sólo donde el flujo realmente escriba. Revisar además el acceso de autenticación a usuarios. No heredar los grants CRUD de WebApi por compartir `ElPrado.Data`. |
| `ElPrado.Workers` | Lee email desde `CONFIGURACION_LOCAL`; lee `DP_KEYS` y agrega claves; consulta `GET_COLA_ENVIO_FACTURAS` y llama `PUT_COLA_ENVIO_FACTURAS` para actualizar estado/error. | `SELECT` de configuración, `DP_KEYS`, cola (o permiso `EXECUTE` sobre el procedimiento lector si se convierte a SP), `INSERT` en `DP_KEYS` y `EXECUTE` en `PUT_COLA_ENVIO_FACTURAS`. Verificar privilegios que requieren esos procedimientos. |
| `Afip.WebApi` | Lee `CONFIGURACION_LOCAL`, comprobantes/talonarios/clientes y catálogos AFIP; actualiza `COMPROBANTES`, hace `UPDATE OR INSERT` en `AFIP_ULTIMO_COMPROBANTE_EMITIDO` e inserta `AFIP_ERRORES`. | `SELECT` en tablas de lectura; `UPDATE` sólo en columnas AFIP de `COMPROBANTES`; `INSERT`/`UPDATE` en `AFIP_ULTIMO_COMPROBANTE_EMITIDO`; `INSERT` en `AFIP_ERRORES`. Validar si alguna consulta o trigger requiere privilegios adicionales. |

### Evidencia de privilegios en Desarrollo (solo lectura)

El 2026-12-27, una consulta a `RDB$USER_PRIVILEGES` en la base identificada como Desarrollo, ejecutada como el usuario actual (`CURRENT_USER` no era SYSDBA), devolvió grants de lectura/escritura/ejecución en cientos de objetos y más de 68.000 grants `G`. Las variables `FIREBIRD_USER` y `FIREBIRD_PASSWORD` son compartidas por los cuatro servicios; por lo tanto hoy no hay aislamiento de identidad entre ellos. El solicitante decidió mantener una identidad administrativa común también para las aplicaciones Delphi. El responsable acepta el riesgo de que la exposición de esa credencial tenga impacto amplio sobre la base; el conteo de grants no reemplaza la verificación operativa de qué identidad está configurada en cada proceso.

El pendiente de esta spec es verificar que cada despliegue reciba externamente la identidad compartida y completar la rotación de credenciales expuestas según el runbook. No se ejecutaron DDL/DML ni se modificaron grants en esta revisión. La adopción futura de identidades separadas o mínimo privilegio requerirá una nueva decisión del responsable.

## Despliegue en Desarrollo

1. Configurar `ConnectionStrings__DefaultConnection` para apuntar exclusivamente a la base de Desarrollo y suministrar por entorno la identidad Firebird administrativa compartida acordada. Configurar JWT por entorno y usar valores propios de Desarrollo.
2. Reiniciar un servicio por vez y confirmar que inicia, autentica con su configuración JWT y completa sus operaciones esperadas en Desarrollo.
3. Confirmar rechazo de tokens previos y tokens emitidos por la otra fachada cuando se roten claves/issuer/audience.
4. Si una operación legítima falla por permisos, detener la prueba, revisar el permiso mínimo faltante y repetir solo después de aprobar ese grant en Desarrollo.
5. Si falla el arranque o una operación, restaurar la configuración previa de Desarrollo, reiniciar el servicio y documentar el resultado sin copiar secretos.

## Producción: procedimiento futuro sujeto a ventana aprobada

Este runbook no autoriza una rotación productiva. Antes de programarla, confirmar el propietario del servicio, los consumidores activos, respaldo/rollback, el orden de actualización y una ventana aprobada. No reutilizar credenciales previas conocidas o versionadas.

1. Generar credenciales nuevas en el almacén operativo y preparar la configuración externa para todos los consumidores identificados. No pegarlas en Git ni en esta documentación.
2. Aplicar cambios coordinadamente servicio por servicio, validar salud y operaciones permitidas, y observar errores de autenticación/conexión.
3. Rotar claves JWT de WebApi y McpApi de forma independiente; confirmar que los tokens previos se rechazan y los tokens nuevos funcionan únicamente en su fachada.
4. Retirar o revocar la credencial Firebird anterior solo después de confirmar todos los consumidores y procesos programados.
5. Si falla una validación, volver a la configuración compatible con la credencial nueva anterior que siga vigente. No reactivar automáticamente credenciales comprometidas; escalar y decidir una recuperación segura.
6. Registrar fecha, servicios, resultado, responsable y rollback efectuado sin incluir secretos ni tokens.

## Pendientes de evidencia

- Confirmar en Desarrollo el destino efectivo y que cada proceso recibe la identidad compartida desde configuración externa, sin imprimir secretos.
- Verificar en cada unidad de servicio/host cómo se suministrarán `ConnectionStrings__DefaultConnection` y las claves JWT.
- Retirar credenciales de archivos versionados en un cambio de despliegue coordinado. La limpieza del árbol Git no elimina el secreto del historial; toda credencial expuesta requiere rotación.
- La rotación productiva permanece pendiente de autorización operativa y ventana aprobada.
