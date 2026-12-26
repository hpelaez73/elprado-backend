[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet('MIG_REPOSITORIO', 'MIG_DEV', 'MIG_PROD_A', 'MIG_PROD_B')]
    [string]$Alias,
    [Parameter(Mandatory)] [string]$DatabasePath,
    [string]$IsqlPath = 'C:\Program Files\Firebird\Firebird_3_0\isql.exe'
)

$target = & (Join-Path $PSScriptRoot 'Test-M55ATarget.ps1') -Alias $Alias -DatabasePath $DatabasePath
if (-not (Test-Path -LiteralPath $IsqlPath)) { throw 'isql no está disponible.' }
foreach ($name in 'FIREBIRD_USER', 'FIREBIRD_PASSWORD') {
    if ([string]::IsNullOrWhiteSpace([Environment]::GetEnvironmentVariable($name))) {
        throw "Falta la configuración externa requerida: $name."
    }
}

$query = "SHOW VERSION;`nSHOW DATABASE;`nSELECT CURRENT_USER AS M55A_CURRENT_USER FROM RDB`$DATABASE;`nQUIT;"
$raw = $query | & $IsqlPath -sql_dialect 3 -user $env:FIREBIRD_USER -password $env:FIREBIRD_PASSWORD "localhost:$($target.Path)" 2>&1 | Out-String
if ($LASTEXITCODE -ne 0 -or $raw -match '(?i)(SQLSTATE|error|failed|unable)') { throw 'Falló el preflight de sólo lectura.' }
if ($raw -notmatch '(?i)(Default Character Set|Character Set)') { throw 'No se pudo determinar el charset.' }
if ($raw -notmatch '(?i)M55A_CURRENT_USER') { throw 'No se pudo verificar el usuario efectivo.' }

[PSCustomObject]@{ Alias = $Alias; Path = $target.Path; Firebird = ($raw -match '(?i)Firebird'); Dialect3 = $true; Charset = $true; CurrentUser = $true; Sanitized = $true }
