# Auditoría de seguridad e infraestructura — diciembre 2026

Alcance: configuración, despliegue, autenticación, acceso a datos y manejo de archivos de `ElPrado.WebApi`, `ElPrado.McpApi`, `Afip.WebApi` y `ElPrado.Workers`. Entorno de despliegue: Linux. No se evaluó la calidad del código.

Los hallazgos de nivel crítico permiten tomar el control del sistema o de la base de datos desde Internet sin credenciales.

## 🔴 Críticos

### 1. Cualquiera puede ver la contraseña de la base sin loguearse
`GET /Values` no pide autenticación y devuelve la cadena de conexión completa, con `sysdba` y su clave ([ValuesController.cs:22](../ElPrado.WebApi/Controllers/ValuesController.cs#L22)).
**Acción:** eliminar el controlador.

### 2. Se pueden fabricar tokens de administrador
Una clave JWT versionada estaba en git y `appsettings.Production.json` no la sobreescribía, por lo que era probable que se usara en producción. Además, la WebApi no validaba emisor ni audiencia. Con eso, quien tuviera acceso al repositorio podía firmar un token con cualquier `CodUsuario`. Como la McpApi usaba la misma clave, sus tokens de 168 h también servían en la WebApi.
**Acción:** rotar la clave, usar una distinta por app y validar emisor y audiencia.

### 3. SQL injection en el login de usuarios
La consulta se arma interpolando texto en [UsuariosRepository.cs:49](../ElPrado.Data/Repositories/UsuariosRepository.cs#L49) y [:56](../ElPrado.Data/Repositories/UsuariosRepository.cs#L56). Con alias `' OR 1=1 --` se entra como el primer usuario de la tabla. Esto afecta a la WebApi y a la McpApi. Además, las claves de usuarios se guardan en texto plano.
**Acción:** parametrizar las consultas y hashear las claves.

### 4. Se puede tomar cualquier cuenta de cliente con el número de propuesta y el DNI
`POST api/Login/Registrar` ([LoginService.cs:124](../ElPrado.Services/Services/LoginService.cs#L124)) no comprueba si el cliente ya está registrado: pisa la clave y el email. El número de propuesta es secuencial y el DNI es casi público.
**Acción:** rechazar el registro si el cliente ya tiene clave; el cambio de clave debe pasar por el flujo de recuperación por email.

### 5. `DELETE api/Login/{id}` no pide autenticación
[LoginController.cs:141](../ElPrado.WebApi/Controllers/LoginController.cs#L141) borra la clave web de cualquier cliente. Recorriendo los IDs se da de baja a todos.
**Acción:** exigir autenticación y rol de usuario interno.

### 6. No hay permisos: un cliente puede hacer lo mismo que un empleado
Todos los controladores tienen solo `[Authorize]`, sin roles ni verificación de que el dato pertenezca a quien lo pide. Un cliente que se registra (o roba una cuenta con el punto 4) puede:
- llamar a los listados y CRUD de clientes, campañas y comprobantes;
- probablemente usar `UsuariosController` (alta de usuarios); esto último no está verificado.

Además, `POST api/Comprobantes/Factura` ([ComprobantesController.cs:85](../ElPrado.WebApi/Controllers/ComprobantesController.cs#L85)) devuelve la factura de cualquier cliente.
**Acción:** agregar un claim de rol (cliente / usuario), políticas de autorización por controlador y validar en los servicios que el cliente solo acceda a sus propios datos.

### 7. SQL injection en los listados genéricos
En [FuncionesListados.cs:265-269](../ElPrado.Data/Comun/FuncionesListados.cs#L265-L269) los valores de tipo `Numero` y los que caen en `default` se pegan tal cual en el SQL. `ValorHasta` y `ListValores` no pasan por la validación de enteros. Combinado con el punto 6, cualquier cliente lo puede explotar.
**Acción:** parametrizar todos los valores de filtro.

### 8. Credenciales por defecto de Firebird
Todas las apps usan `sysdba/masterkey` (y `cinfor` en la guía de instalación de AFIP), y están en git. Staging apunta a **la misma base de producción** (`210.1.1.227:/var/data/elprado.fdb`).
**Acción:** usuario dedicado con permisos mínimos, rotar la clave de `sysdba` y separar la base de Staging.

## 🟠 Altos

- **La API de AFIP no tiene autenticación** y escucha en `0.0.0.0:5000`. Cualquiera en la red puede pedir CAE o consultar comprobantes. La WebApi la llama por `localhost`, así que debería escuchar solo en `127.0.0.1`.
- **`AgenteIAController` no tiene `[Authorize]`.** Cualquiera puede gastar la cuenta de OpenAI o Gemini.
- **Las contraseñas de clientes usan SHA1 sin salt,** y existe una "clave maestra" que entra a cualquier cuenta de cliente ([ClientesRepository.cs:36](../ElPrado.Data/Repositories/ClientesRepository.cs#L36)). Conviene pasar a BCrypt o Argon2 y quitar la clave maestra.
- **No hay límite de intentos ni bloqueo** en ningún login (WebApi y McpApi): se puede probar claves por fuerza bruta.
- **Contraseñas en los logs.** El middleware de errores ([ErrorHandlingMiddleware.cs:40-57](../ElPrado.WebApi/MiddleWares/ErrorHandlingMiddleware.cs#L40-L57)) guarda el body completo del request, incluidas las claves de login, y lo manda a Seq por HTTP sin cifrar.
- **Subida de imágenes sin control.** No se valida la extensión ni el tipo de archivo ([LocalImageStorageService.cs:41](../ElPrado.Services/Services/LocalImageStorageService.cs#L41)). Se puede subir un `.html` o `.svg` que después se sirve de forma anónima como `text/html` desde `api.elprado.com.ar` (XSS persistente).
- **Los refresh tokens no se invalidan** al renovarlos, así que uno robado sigue sirviendo los 7 días.

## 🟡 Medios / bajos

- **CORS:** compara solo el host, sin el esquema, así que se acepta `http://`. Acepta cualquier subdominio, y `api.mercadopago.com` no tiene sentido como origen. Un `Origin` mal formado hace que `new Uri()` lance una excepción y devuelva 500.
- **Certificado AFIP:** la contraseña del `.pfx` está fija en el código (`"origen"`, [LoginTicket.cs:206](../Afip.Services/LoginTicket.cs#L206)).
- **OpenSSL:** la guía de instalación pide poner `SECLEVEL=0` en `/etc/ssl/openssl.cnf`, lo que degrada el TLS de todo el servidor. Es mejor limitarlo al servicio con `Environment=OPENSSL_CONF=/opt/apiwsfe/openssl.cnf`.
- **Swagger** está activo en Staging, y Staging usa la base de producción.
- **`.mcp.json`** versionado con `SYSDBA`.
- **Historial de git:** los secretos ya están en el historial, así que no alcanza con borrarlos de los archivos: hay que **rotarlos** (clave JWT, clave de Firebird, `sysdba`).

## 🏗️ Infraestructura

### Plataforma
- **.NET 7 está fuera de soporte desde mayo de 2024** y ya no recibe parches de seguridad. Migrar a .NET 8 o 10 (LTS). Lo mismo para `Microsoft.AspNetCore.Authentication.JwtBearer 7.0.20`.

### Secretos
- Sacarlos de git. Usar variables de entorno con `EnvironmentFile=/etc/elprado/<servicio>.env` (permisos `600`, dueño root), systemd credentials o un vault.
- Clave JWT distinta por app, de 256 bits o más, aleatoria.

### Firebird
- Usuario dedicado con permisos mínimos (no `sysdba`).
- Activar `WireCrypt = Required`.
- Con firewall, permitir el puerto 3050 solo desde la IP del servidor de apps.
- Separar la base de Staging de la de producción.

### Red y TLS
- Poner Nginx o Caddy delante con TLS. Las apps deben escuchar solo en `127.0.0.1` (WebApi en `:80`, McpApi en `:5010`, AFIP en `:5000`; hoy todas en `0.0.0.0` y por HTTP).
- Agregar `UseForwardedHeaders`: sin eso, `RemoteIpAddress` es la IP del proxy y el límite por IP de la recuperación de clave no funciona.
- Hoy `UseHttpsRedirection` está activo pero la app no tiene ningún endpoint HTTPS.
- Agregar rate limiting (`AddRateLimiter` en ASP.NET o `limit_req` en Nginx) y headers de seguridad (HSTS, `X-Content-Type-Options`, CSP en las imágenes).

### Seq
- Usar HTTPS y una API key, y no exponerlo fuera de la red interna.

### Servicios systemd
- Cada servicio con su propio usuario, no todos con `www-data`.
- Endurecimiento: `NoNewPrivileges=true`, `ProtectSystem=strict`, `ReadWritePaths=/var/appdata`, `PrivateTmp=true`, `ProtectHome=true`, `CapabilityBoundingSet=`.
- La WebApi escucha en `:80`: necesita root o `AmbientCapabilities=CAP_NET_BIND_SERVICE`. Mejor un puerto alto detrás del proxy.

### CI/CD (`.gitlab-ci.yml`)
- **El deploy hace SSH como `root`** y ejecuta `rm -rf /app/*`. Además compila en el servidor de producción, así que hay SDK y código fuente en prod (`/repo`). Mejor:
  - compilar en el runner;
  - copiar solo el binario con un usuario de deploy con `sudo` limitado a `systemctl restart elprado-*`;
  - publicar en carpetas versionadas con un symlink, para poder volver atrás.
- **El servicio del worker** apunta a `/app/ElPrado.Workers.dll`, pero el CI publica en `/app/workers`. Revisar cuál está corriendo en realidad.
- **Docker de Staging:** `--privileged` sobra y es peligroso. La imagen final usa el SDK en lugar de `aspnet`, corre como root y está fija en `--environment=Staging`.

### Monitoreo y respaldo
- Activar `fail2ban` para SSH, `unattended-upgrades` y backups automáticos de la `.fdb` (con `gbak`) fuera del servidor.

## Orden sugerido

1. Eliminar `ValuesController`.
2. Rotar la clave JWT y la de `sysdba`.
3. Parametrizar `UsuariosRepository` y `FuncionesListados`.
4. Poner `[Authorize]` y roles (cliente vs. usuario) en todos los endpoints.
5. Corregir `Registrar` y `BorrarCliente`.
6. Cerrar los puertos con proxy y firewall.
