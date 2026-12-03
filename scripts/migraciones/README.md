# Validación end-to-end de Migraciones

`Test-MigracionesE2E.ps1` compila y valida localmente la API y tres procesos reales de Agent (.NET 7). No usa Firebird, Seq, servidores externos ni archivos `appsettings` versionados. Cada ejecución genera credenciales efímeras, una clave JWT aleatoria y un puerto HTTPS disponible. La configuración se guarda temporalmente bajo `%TEMP%` para iniciar los procesos y se elimina al finalizar; una interrupción abrupta del script puede dejar esos archivos temporales.

## Requisitos

- Windows y PowerShell 5.1 o posterior.
- SDK compatible con compilación de .NET 7, runtime de .NET 7 y certificado de desarrollo HTTPS válido para `localhost` (`dotnet dev-certs https --check`). Si aún no está confiado: `dotnet dev-certs https --trust`.
- Dependencias restaurables de los proyectos API y Agent.

## Ejecución

Desde la raíz del repositorio:

```powershell
./scripts/migraciones/Test-MigracionesE2E.ps1
```

Parámetros disponibles:

```powershell
./scripts/migraciones/Test-MigracionesE2E.ps1 `
  -StartupTimeoutSeconds 90 `
  -ReconnectTimeoutSeconds 90 `
  -ShutdownTimeoutSeconds 30 `
  -ReconnectIterations 3 `
  -LogDirectory .\artifacts\migraciones-e2e\manual
```

`-SkipBuild` permite repetir la validación sobre binarios Release ya compilados. Los timeouts son explícitos; el script usa polling sobre `/health`, `/agents` y Ping/Pong, no esperas fijas para declarar disponibilidad.

## Cobertura y evidencia

- E01: inicia API y DEV, PROD_A, PROD_B; comprueba presencia simultánea, identidad y Ping/Pong.
- E05: tres ciclos de interrupción individual de DEV sin finalizar su proceso. La interrupción se implementa suspendiendo y reanudando temporalmente sólo ese PID: se verifica baja, reconexión, identidad, ausencia de duplicados en el registro expuesto por `/agents` y Ping/Pong. Ese registro no permite inspeccionar conexiones de transporte que no estén registradas.
- E06: apaga la API mediante Ctrl+C (señal compatible con Generic Host), la reinicia y verifica que los mismos tres PID de Agent se reconectan y responden Ping.
- E14: solicita Ctrl+C a los tres Agent y a la API; verifica terminación dentro del timeout y que el registro de conexiones queda vacío. No utiliza `Stop-Process`, `taskkill /F` ni terminación forzada como evidencia de apagado.

El resto de E02–E04 y E07–E13 no se declara aprobado por este script: no hay un contrato administrativo o mecanismo end-to-end equivalente para provocarlos sin alterar producción. Las pruebas unitarias e integración SignalR existentes constituyen evidencia separada, no sustituto de estas pruebas con procesos independientes.

## Logs y resultados

Los logs de salida estándar y error se guardan por proceso en `artifacts/migraciones-e2e/<marca-de-tiempo>` (o en `-LogDirectory`). El script no muestra secretos ni tokens. Devuelve `0` cuando E01, E05, E06 y E14 se completan; devuelve un valor distinto de cero ante una comprobación fallida o incompleta. Siempre intenta limpiar exclusivamente los procesos que inició; si un apagado controlado no puede verificarse, registra el incidente y la ejecución falla.

Limitación: E05 depende de los timeouts normales de SignalR, por lo que puede consumir hasta el timeout de reconexión configurado por ciclo. La ejecución requiere que el certificado HTTPS local sea confiado por los procesos .NET.
