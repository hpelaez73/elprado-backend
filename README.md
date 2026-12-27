# El Prado Backend

## Ejecutar `ElPrado.WebApi` en Development

Desde la raíz del repositorio:

```powershell
dotnet run --project .\ElPrado.WebApi\ElPrado.WebApi.csproj --launch-profile http
```

El perfil `http` establece `ASPNETCORE_ENVIRONMENT=Development`, por lo que ASP.NET Core carga `appsettings.json` y luego `appsettings.Development.json`, cuyos valores prevalecen.

La API queda disponible en `http://localhost:5286` y Swagger en `http://localhost:5286/swagger`.

## Credenciales Firebird por variables de entorno

Todos los servicios que usan Firebird requieren `FIREBIRD_USER` y `FIREBIRD_PASSWORD`. Si falta alguna variable o está vacía, la conexión falla con un error de configuración. Los archivos `appsettings*.json` contienen únicamente host, ruta/base y opciones de conexión; nunca agregues usuario ni contraseña ahí.

### Windows / Visual Studio

En PowerShell, define las variables para tu usuario (el valor se conserva para nuevos procesos):

```powershell
[Environment]::SetEnvironmentVariable('FIREBIRD_USER', '<usuario-firebird>', 'User')
[Environment]::SetEnvironmentVariable('FIREBIRD_PASSWORD', '<contraseña-firebird>', 'User')
```

Después cierra y vuelve a abrir Visual Studio para que sus procesos hereden los valores. Para una sola sesión de PowerShell, usa `$env:FIREBIRD_USER` y `$env:FIREBIRD_PASSWORD` antes de ejecutar `dotnet run`. No compartas capturas que muestren esos valores.

### Linux / systemd

Guarda las variables en un archivo local fuera del repositorio, por ejemplo `/etc/elprado/firebird.env`, con permisos restringidos:

```text
FIREBIRD_USER=<usuario-firebird>
FIREBIRD_PASSWORD=<contraseña-firebird>
```

```bash
sudo chown root:root /etc/elprado/firebird.env
sudo chmod 600 /etc/elprado/firebird.env
```

En la sección `[Service]` de cada unit file agrega:

```ini
EnvironmentFile=/etc/elprado/firebird.env
```

Los unit files versionados de Workers, McpApi y Afip.WebApi ya apuntan a esa ruta. Esos servicios reciben la identidad Firebird administrativa compartida definida en [ADR-0001](docs/adr/0001-identidad-firebird-administrativa-compartida.md). El contenedor de WebApi debe recibir las mismas variables desde la configuración de ejecución del contenedor; no se incluyen en la imagen.

En Producción, las unidades systemd están instaladas en `/etc/systemd/system/`:

- `/etc/systemd/system/elprado-workers.service`
- `/etc/systemd/system/elprado-mcpapi.service`
- `/etc/systemd/system/apiwsfe.service`
- `/etc/systemd/system/sicoWeb.service`

Luego recarga systemd y reinicia el servicio:

```bash
sudo systemctl daemon-reload
sudo systemctl restart <nombre-del-servicio>
```

No pongas credenciales en comandos, unit files versionados, `appsettings`, logs ni documentación compartida. La rotación de las credenciales previamente versionadas sigue pendiente y debe coordinarse con los consumidores Delphi y todos los servicios antes de revocar la credencial anterior.

También se puede ejecutar desde el directorio del proyecto:

```powershell
cd .\ElPrado.WebApi
dotnet run --launch-profile http
```

## Configuracion JWT

`ElPrado.WebApi` y `ElPrado.McpApi` requieren `Jwt__Key`, `Jwt__Issuer` y
`Jwt__Audience`. En las variables de entorno de .NET, el doble guion bajo
(`__`) representa los dos puntos de la configuracion (`Jwt:Key`, etc.). La
clave debe tener al menos 32 bytes. Afip.WebApi no usa JWT.

### Desarrollo en Windows

En PowerShell, define los valores en la sesion antes de iniciar una API. Se
limpian al cerrar esa ventana y no quedan guardados en el repositorio. Usa
valores distintos para WebApi y McpApi:

```powershell
$jwtBytes = New-Object byte[] 48
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($jwtBytes)
$rng.Dispose()
$env:Jwt__Key = [Convert]::ToBase64String($jwtBytes)
$env:Jwt__Issuer = 'elprado-webapi-dev'
$env:Jwt__Audience = 'elprado-webapi-dev'
dotnet run --project .\ElPrado.WebApi\ElPrado.WebApi.csproj --launch-profile http
```

Para McpApi, en otra sesion de PowerShell genera otra clave y usa sus propios
valores:

```powershell
$jwtBytes = New-Object byte[] 48
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($jwtBytes)
$rng.Dispose()
$env:Jwt__Key = [Convert]::ToBase64String($jwtBytes)
$env:Jwt__Issuer = 'elprado-mcpapi-dev'
$env:Jwt__Audience = 'elprado-mcpapi-dev'
dotnet run --project .\ElPrado.McpApi\ElPrado.McpApi.csproj
```

`Jwt__AccessTokenLifetimeHours` es opcional. WebApi usa 24 horas por defecto;
McpApi fija actualmente 168 horas en `appsettings.json`. Se puede sobreescribir
por entorno cuando corresponda. No compartas la clave ni la agregues a un
archivo versionado.

### Produccion en Linux con systemd

Guarda JWT en archivos separados de `firebird.env` y con una clave distinta
para cada API. Crea un archivo por servicio con permisos restringidos:

```bash
sudo touch /etc/elprado/webapi.jwt.env /etc/elprado/mcpapi.jwt.env
sudo chown root:root /etc/elprado/webapi.jwt.env /etc/elprado/mcpapi.jwt.env
sudo chmod 600 /etc/elprado/webapi.jwt.env /etc/elprado/mcpapi.jwt.env
sudoedit /etc/elprado/webapi.jwt.env
sudoedit /etc/elprado/mcpapi.jwt.env
```

Genera una clave independiente para cada API con `openssl rand -base64 48` y
pega cada resultado como el valor de `Jwt__Key` en su archivo. No copies las
claves a comandos, logs o archivos versionados.

Cada archivo debe contener las variables correspondientes, sin `export` ni
valores entre marcadores:

```text
Jwt__Key=<clave-secreta-de-al-menos-32-bytes>
Jwt__Issuer=<emisor-propio-de-la-api>
Jwt__Audience=<audiencia-propia-de-la-api>
```

En `/etc/systemd/system/sicoWeb.service`, agrega a `[Service]` la referencia
al archivo de WebApi. En `/etc/systemd/system/elprado-mcpapi.service`, agrega
la referencia al archivo de McpApi. Conserva también la referencia existente
a `/etc/elprado/firebird.env` donde el servicio necesite Firebird:

```ini
EnvironmentFile=/etc/elprado/webapi.jwt.env
```

```ini
EnvironmentFile=/etc/elprado/mcpapi.jwt.env
```

Después de guardar los archivos y editar las unidades, recarga systemd y
reinicia las APIs:

```bash
sudo systemctl daemon-reload
sudo systemctl restart sicoWeb.service elprado-mcpapi.service
sudo systemctl status sicoWeb.service elprado-mcpapi.service --no-pager
```

No agregues JWT a `apiwsfe.service`: Afip.WebApi no los consume. No imprimas
el contenido de los archivos de entorno ni la lista completa de variables del
servicio, porque pueden incluir secretos.

## Disponibilidad y version

Las tres APIs exponen `GET /health` sin autenticacion: `ElPrado.WebApi`,
`ElPrado.McpApi` y `Afip.WebApi`. El endpoint devuelve el estado del proceso,
el nombre del servicio y la version informativa del ensamblado. No consulta
Firebird.

En el despliegue de GitLab, configure la variable no secreta `APP_VERSION` con
una version semantica (por ejemplo, `1.2.3`). La publicacion agrega el SHA corto
del commit a la version informativa que devuelve el endpoint.
