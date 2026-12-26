[CmdletBinding()]
param(
    [string]$FixtureDirectory,
    [string]$IsqlPath = 'C:\Program Files\Firebird\Firebird_3_0\isql.exe'
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($FixtureDirectory)) {
    $FixtureDirectory = Join-Path $PSScriptRoot 'cm1-fixtures-20261222'
}
foreach ($name in 'FB_USER', 'FB_PASSWORD') {
    if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($name))) { throw "Falta $name." }
}
if (-not (Test-Path -LiteralPath $IsqlPath -PathType Leaf)) { throw 'isql no está disponible.' }
$target = [IO.Path]::GetFullPath($FixtureDirectory)
foreach ($name in 'independiente-a.fdb', 'independiente-b.fdb', 'restaurada.fdb') {
    if (-not (Test-Path -LiteralPath (Join-Path $target $name) -PathType Leaf)) { throw "Falta fixture: $name" }
}

$testsDirectory = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
Push-Location $testsDirectory
try {
    foreach ($name in 'independiente-a.fdb', 'independiente-b.fdb', 'restaurada.fdb') {
        $database = Join-Path $target $name
        & $IsqlPath -b -ch UTF8 -sql_dialect 3 -user $env:FB_USER -password $env:FB_PASSWORD -i '..\client\install.sql' "localhost:$database"
        if ($LASTEXITCODE -ne 0) { throw "Falló la instalación del motor en $name" }
    }
}
finally { Pop-Location }
