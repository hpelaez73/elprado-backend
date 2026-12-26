# Runbook de configuración Firebird y rotación

Este procedimiento aplica a `ElPrado.WebApi`, `ElPrado.McpApi`, `ElPrado.Workers` y `Afip.WebApi`. El repositorio no contiene un entorno Staging operativo; las pruebas se hacen en Desarrollo. Producción no se usa para pruebas.

## Estado conocido

- Se quitaron usuario y contraseña de Firebird de los JSON de configuración encontrados en WebApi, McpApi, Workers y Afip.WebApi, incluida la guía de instalación. Esos valores deben considerarse expuestos porque estuvieron en Git y su historial; retirar el texto no rota credenciales.
- Se eliminó `ElPrado.WebApi/appsettings.Staging.json` por solicitud del responsable del repositorio, ya que no se utiliza Staging. Las referencias de código a ambiente Staging y el Dockerfile que selecciona ese ambiente deben revisarse por separado antes de usar esa imagen; este cambio no convierte ese entorno en Desarrollo.
- WebApi y McpApi ya leen `Jwt:Key`, `Jwt:Issuer` y `Jwt:Audience` a través de configuración .NET. Variables compatibles: `Jwt__Key`, `Jwt__Issuer`, `Jwt__Audience`.
- La configuración .NET admite sobreescribir conexiones con `ConnectionStrings__DefaultConnection`. La infraestructura de cada servicio debe comprobar que inyecta esa variable antes de quitar la configuración actual.
- No se verificaron usuarios ni privilegios efectivos de Firebird desde este inventario estático. Eso requiere acceso a la instancia de Desarrollo.

## Carga de configuración comprobada en el repositorio

- **WebApi:** `Program.cs` carga `appsettings.json`, después `appsettings.{ASPNETCORE_ENVIRONMENT}.json` y por último variables de entorno. La captura entregada por el usuario confirma que Visual Studio ejecuta el perfil IIS Express con `ASPNETCORE_ENVIRONMENT=Development`. Existe un `appsettings.Development.json` local ignorado por Git; debe tratarse como configuración local con secretos. La clave JWT local se lee desde ese archivo/configuración y debe migrarse a un almacén local no versionado.
- **McpApi:** carga `appsettings.json`, `appsettings.{EnvironmentName}.json` y variables de entorno. `appsettings.Development.json` sigue rastreado, pero ya no contiene usuario ni contraseña Firebird. La fábrica compartida requiere `FIREBIRD_USER` y `FIREBIRD_PASSWORD`.
- **Workers:** carga `workersettings.json`, `workersettings.{DOTNET_ENVIRONMENT}.json` y variables de entorno. Hay un `workersettings.Development.json` local ignorado; el perfil de Visual Studio usa `DOTNET_ENVIRONMENT=Development`. Su unit file Linux carga `/etc/elprado/firebird.env`.
- **Afip.WebApi:** usa la configuración estándar de `WebApplication.CreateBuilder`, que carga archivos `appsettings` y variables de entorno. Se agregó `appsettings.Development.json` apuntando al archivo local de Desarrollo (mismo destino ya configurado para McpApi), sin usuario/contraseña. Su fábrica requiere `FIREBIRD_USER` y `FIREBIRD_PASSWORD`. No se encontró unit file Linux con configuración externa en este repo.
- **Ejecución local:** existe `.env.local` ignorado por Git, pero no se asumió que Visual Studio lo cargue automáticamente. El usuario confirmó que ya tiene configuradas en el entorno de Windows las variables `FIREBIRD_USER` y `FIREBIRD_PASSWORD`; Visual Studio debe heredar el entorno al iniciarse (si se agregaron después de abrir Visual Studio, reiniciarlo).
- **Docker:** el `Dockerfile` fija el entorno Staging en el entrypoint; si se usa para Desarrollo, debe cambiarse a Development o recibirse el entorno desde el despliegue.
- Todas las fábricas Firebird ahora fallan con error de configuración si falta `FIREBIRD_USER` o `FIREBIRD_PASSWORD`. Instrucciones Windows/Linux para configurarlas están en el README raíz. Los unit files versionados de Workers, McpApi y Afip.WebApi apuntan a `/etc/elprado/firebird.env`.

## Preparación antes de un cambio

1. Confirmar por escrito el servicio y entorno objetivo. Para validación funcional, el destino debe ser Desarrollo y su base de datos debe confirmarse como de desarrollo antes de ejecutar solicitudes que lean o escriban.
2. Revisar configuración efectiva del proceso sin imprimir secretos: nombre de host, ruta/base, usuario Firebird y origen de cada valor (archivo, variable de entorno o almacén de secretos). No registrar claves ni cadenas completas en logs, tickets o consola compartida.
3. En Desarrollo, inventariar permisos efectivos por usuario y las operaciones Firebird que necesita cada servicio. Contrastar permisos con consultas y SP invocados por ese servicio. No crear usuarios ni cambiar grants hasta revisar ese inventario y el comportamiento Delphi/AFIP pertinente.
4. Preparar los secretos fuera del repositorio. En Linux/systemd, usar un `EnvironmentFile` dedicado con permisos `0600` y propietario `root`, o un gestor de secretos equivalente. Inyectar las claves por entorno del servicio; no poner valores en unit files versionados.
5. Mantener disponible la configuración anterior de Desarrollo para rollback, almacenada fuera del repositorio y con acceso restringido.

## Despliegue en Desarrollo

1. Configurar `ConnectionStrings__DefaultConnection` para apuntar exclusivamente a la base de Desarrollo y al usuario asignado a ese servicio. Configurar JWT por entorno y usar valores propios de Desarrollo.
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

- Confirmar en Desarrollo el destino efectivo y los permisos mínimos por servicio.
- Verificar en cada unidad de servicio/host cómo se suministrarán `ConnectionStrings__DefaultConnection` y las claves JWT.
- Retirar credenciales de archivos versionados en un cambio de despliegue coordinado. La limpieza del árbol Git no elimina el secreto del historial; toda credencial expuesta requiere rotación.
- La rotación productiva permanece pendiente de autorización operativa y ventana aprobada.
