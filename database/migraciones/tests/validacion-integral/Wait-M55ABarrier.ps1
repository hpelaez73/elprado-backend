[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string]$Name,
    [ValidateRange(2, 16)] [int]$Participants = 2,
    [Parameter(Mandatory)] [ValidateRange(1, 16)] [int]$Participant,
    [ValidateRange(1, 300)] [int]$TimeoutSeconds = 30
)

$handles = [System.Collections.Generic.List[Threading.EventWaitHandle]]::new()
try {
    if ($Participant -gt $Participants) { throw 'El participante excede el total declarado.' }
    foreach ($number in 1..$Participants) {
        $handles.Add([Threading.EventWaitHandle]::new($false, [Threading.EventResetMode]::ManualReset, "Local\\M55A_$Name`_$number"))
    }
    $handles[$Participant - 1].Set()
    foreach ($handle in $handles) {
        if (-not $handle.WaitOne([TimeSpan]::FromSeconds($TimeoutSeconds))) {
            throw "La barrera '$Name' excedió el tiempo de espera. Use un nombre de ejecución único."
        }
    }
} finally {
    $handles | ForEach-Object Dispose
}
