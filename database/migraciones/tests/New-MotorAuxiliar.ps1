<#
Crea una base descartable NUEVA bajo database/ e instala el motor central o cliente con isql -b.
Nunca reemplaza un archivo existente. Requiere FIREBIRD_USER y FIREBIRD_PASSWORD.
  .\New-MotorAuxiliar.ps1 -Motor cliente -Nombre AUX_CLIENTE -ConBaseline
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [ValidateSet('central', 'cliente')] [string]$Motor,
    [Parameter(Mandatory)] [ValidatePattern('^[A-Za-z0-9_-]+$')] [string]$Nombre,
    # Sólo cliente: carga antes la baseline y los datos ficticios de fixtures/.
    [switch]$ConBaseline,
    # Crea la base (y la baseline) sin instalar el motor.
    [switch]$SinMotor,
    [string]$IsqlPath = 'C:\Program Files\Firebird\Firebird_3_0\isql.exe'
)

$ErrorActionPreference = 'Stop'
if ($ConBaseline -and $Motor -ne 'cliente') { throw 'ConBaseline sólo corresponde al motor cliente.' }
foreach ($variable in 'FIREBIRD_USER', 'FIREBIRD_PASSWORD') {
    if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($variable))) {
        throw "Falta la configuración externa requerida: $variable."
    }
}
if (-not (Test-Path -LiteralPath $IsqlPath -PathType Leaf)) { throw 'isql no está disponible.' }

$database = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot "..\..\$Nombre.FDB"))
if (Test-Path -LiteralPath $database) { throw "La base ya existe y no se reemplazará: $database" }

$credenciales = '-user', $env:FIREBIRD_USER, '-password', $env:FIREBIRD_PASSWORD
"CREATE DATABASE 'localhost:$database' PAGE_SIZE 4096 DEFAULT CHARACTER SET ISO8859_1;`nQUIT;" |
    & $IsqlPath -q -b -sql_dialect 3 @credenciales | Out-Null
if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $database -PathType Leaf)) { throw "Falló la creación de $database" }

$scripts = @()
if ($ConBaseline) { $scripts += 'fixtures\client-baseline.sql', 'fixtures\client-data.sql' }
if (-not $SinMotor) { $scripts += if ($Motor -eq 'central') { '..\repository\install.sql' } else { '..\client\install.sql' } }

# Los INPUT de los instaladores son relativos a este directorio.
Push-Location $PSScriptRoot
try {
    foreach ($script in $scripts) {
        & $IsqlPath -q -b -ch UTF8 -sql_dialect 3 @credenciales -i $script "localhost:$database"
        if ($LASTEXITCODE -ne 0) { throw "Falló $script en $database" }
    }
}
finally { Pop-Location }

[PSCustomObject]@{ Motor = $Motor; Database = $database; Baseline = [bool]$ConBaseline; MotorInstalado = -not $SinMotor }
