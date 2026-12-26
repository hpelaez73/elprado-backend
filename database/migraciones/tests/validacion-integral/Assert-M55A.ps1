[CmdletBinding()]
param(
    [Parameter(Mandatory)] [bool]$Condition,
    [Parameter(Mandatory)] [string]$Message
)

if (-not $Condition) {
    [Console]::Error.WriteLine("ASSERTION FAILED: $Message")
    exit 1
}
Write-Output "ASSERTION PASSED: $Message"
