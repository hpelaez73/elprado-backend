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

## Disponibilidad y version

Las tres APIs exponen `GET /health` sin autenticacion: `ElPrado.WebApi`,
`ElPrado.McpApi` y `Afip.WebApi`. El endpoint devuelve el estado del proceso,
el nombre del servicio y la version informativa del ensamblado. No consulta
Firebird.

En el despliegue de GitLab, configure la variable no secreta `APP_VERSION` con
una version semantica (por ejemplo, `1.2.3`). La publicacion agrega el SHA corto
del commit a la version informativa que devuelve el endpoint.