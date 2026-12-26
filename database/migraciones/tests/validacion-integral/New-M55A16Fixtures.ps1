[CmdletBinding()]
param(
    [string]$FixtureDirectory,
    [string]$IsqlPath = 'C:\Program Files\Firebird\Firebird_3_0\isql.exe',
    [string]$GbakPath = 'C:\Program Files\Firebird\Firebird_3_0\gbak.exe'
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($FixtureDirectory)) {
    $FixtureDirectory = Join-Path $PSScriptRoot 'cm1-fixtures-20261222'
}
foreach ($name in 'FB_USER', 'FB_PASSWORD') {
    if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($name))) {
        throw "Falta la configuración externa requerida: $name."
    }
}
foreach ($tool in $IsqlPath, $GbakPath) {
    if (-not (Test-Path -LiteralPath $tool -PathType Leaf)) {
        throw "Herramienta no disponible: $tool"
    }
}

$root = [IO.Path]::GetFullPath($PSScriptRoot)
$target = [IO.Path]::GetFullPath($FixtureDirectory)
if (-not $target.StartsWith($root + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'El directorio de fixtures debe estar bajo validacion-integral/.'
}
if (Test-Path -LiteralPath $target) {
    # Sólo recupera el archivo vacío conocido que dejó una creación fallida.
    $partial = Join-Path $target 'independiente-a.fdb'
    if ((Test-Path -LiteralPath $partial -PathType Leaf) -and (Get-Item -LiteralPath $partial).Length -eq 0) {
        Remove-Item -LiteralPath $partial
    }
    if (@(Get-ChildItem -LiteralPath $target -Force).Count -ne 0) {
        throw "El directorio destino contiene archivos y no se reemplazará: $target"
    }
}
else {
    New-Item -ItemType Directory -Path $target | Out-Null
}

$baseline = Join-Path $PSScriptRoot '..\fixtures\client-baseline.sql'
$data = Join-Path $PSScriptRoot '..\fixtures\client-data.sql'
foreach ($script in $baseline, $data) {
    if (-not (Test-Path -LiteralPath $script -PathType Leaf)) {
        throw "Script de fixture no disponible: $script"
    }
}

$independienteA = Join-Path $target 'independiente-a.fdb'
$independienteB = Join-Path $target 'independiente-b.fdb'
$restaurada = Join-Path $target 'restaurada.fdb'
$backup = Join-Path $target 'independiente-a.fbk'

function Invoke-IsqlInput([string]$database, [string]$inputPath) {
    & $IsqlPath -b -ch UTF8 -sql_dialect 3 -user $env:FB_USER -password $env:FB_PASSWORD -i $inputPath "localhost:$database"
    if ($LASTEXITCODE -ne 0) { throw "Falló isql para $database" }
}

function New-FixtureDatabase([string]$database) {
    "CREATE DATABASE 'localhost:$database' PAGE_SIZE 8192 DEFAULT CHARACTER SET ISO8859_1;`nQUIT;" |
        & $IsqlPath -sql_dialect 3 -user $env:FB_USER -password $env:FB_PASSWORD
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $database -PathType Leaf)) {
        throw "Falló la creación de $database"
    }
}

New-FixtureDatabase $independienteA
New-FixtureDatabase $independienteB

"CREATE TABLE Z_TMP_IDENTIFICADOR (ID INTEGER);`nDROP TABLE Z_TMP_IDENTIFICADOR;`nCOMMIT;`nQUIT;" |
    & $IsqlPath -b -ch UTF8 -sql_dialect 3 -user $env:FB_USER -password $env:FB_PASSWORD "localhost:$independienteB"
if ($LASTEXITCODE -ne 0) { throw 'Falló el desplazamiento de identificadores de la fixture independiente B.' }

foreach ($database in $independienteA, $independienteB) {
    Invoke-IsqlInput $database $baseline
    Invoke-IsqlInput $database $data
}

& $GbakPath -b -user $env:FB_USER -password $env:FB_PASSWORD "localhost:$independienteA" $backup
if ($LASTEXITCODE -ne 0) { throw 'Falló el backup de la fixture independiente A.' }
& $GbakPath -c -user $env:FB_USER -password $env:FB_PASSWORD $backup "localhost:$restaurada"
if ($LASTEXITCODE -ne 0) { throw 'Falló la restauración de la tercera fixture.' }

[PSCustomObject]@{
    FixtureDirectory = $target
    IndependentA = $independienteA
    IndependentB = $independienteB
    Restored = $restaurada
    Backup = $backup
}
