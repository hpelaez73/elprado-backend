[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet('MIG_REPOSITORIO', 'MIG_DEV', 'MIG_PROD_A', 'MIG_PROD_B')]
    [string]$Alias,
    [Parameter(Mandatory)]
    [string]$DatabasePath
)

$expectedRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\..'))
$resolved = [IO.Path]::GetFullPath($DatabasePath)
if (-not $resolved.StartsWith($expectedRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw "Destino fuera del directorio autorizado database/."
}
if ([IO.Path]::GetFileNameWithoutExtension($resolved) -ine $Alias -or [IO.Path]::GetExtension($resolved) -ine '.fdb') {
    throw "La ruta no corresponde al alias autorizado solicitado."
}

[PSCustomObject]@{ Alias = $Alias; Path = $resolved; Authorized = $true }
