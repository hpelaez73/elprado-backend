[CmdletBinding()]
param(
    [ValidateRange(30, 600)] [int]$StartupTimeoutSeconds = 90,
    [ValidateRange(45, 300)] [int]$ReconnectTimeoutSeconds = 90,
    [ValidateRange(5, 120)] [int]$ShutdownTimeoutSeconds = 30,
    [ValidateRange(1, 10)] [int]$ReconnectIterations = 3,
    [string]$LogDirectory,
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$scriptRoot = Split-Path -Parent $PSScriptRoot
$repositoryRoot = Split-Path -Parent $scriptRoot
if (-not $LogDirectory) { $LogDirectory = Join-Path $repositoryRoot ("artifacts\\migraciones-e2e\\" + (Get-Date -Format 'yyyyMMdd-HHmmss')) }
$LogDirectory = [IO.Path]::GetFullPath($LogDirectory)
$workDirectory = Join-Path ([IO.Path]::GetTempPath()) ("ElPrado.Migraciones.E2E." + [guid]::NewGuid().ToString('N'))

$started = @()
$scenarioTimes = [ordered]@{}
$failed = $false
$adminToken = $null
$apiUrl = $null

function Write-Result([string]$Message) { Write-Host "[E2E] $Message" }
function Fail([string]$Message) { throw "E2E validation failed: $Message" }

function Get-FreeTcpPort {
    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    try { $listener.Start(); return ([Net.IPEndPoint]$listener.LocalEndpoint).Port }
    finally { $listener.Stop() }
}

function Get-RandomBytes([int]$Length) {
    $bytes = New-Object byte[] $Length
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes); return $bytes }
    finally { $rng.Dispose() }
}

function Wait-Until {
    param([scriptblock]$Condition, [int]$TimeoutSeconds, [string]$Description, [int]$PollMilliseconds = 250)
    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    do {
        try { if (& $Condition) { return } } catch { }
        Start-Sleep -Milliseconds $PollMilliseconds
    } while ([DateTime]::UtcNow -lt $deadline)
    Fail "Timeout waiting for $Description after $TimeoutSeconds seconds."
}

function Invoke-Json {
    param([string]$Method, [string]$Path, [object]$Body, [switch]$Authenticated)
    $headers = @{}
    if ($Authenticated) { $headers.Authorization = "Bearer $script:adminToken" }
    $args = @{ Method = $Method; Uri = "$script:apiUrl$Path"; Headers = $headers; UseBasicParsing = $true; TimeoutSec = 15 }
    if ($PSBoundParameters.ContainsKey('Body')) { $args.ContentType = 'application/json'; $args.Body = ($Body | ConvertTo-Json -Compress) }
    $response = Invoke-WebRequest @args
    if ([string]::IsNullOrWhiteSpace($response.Content)) { return $null }
    $parsed = $response.Content | ConvertFrom-Json
    if ($parsed -is [array]) { foreach ($entry in $parsed) { Write-Output $entry }; return }
    return $parsed
}

function Get-Agents { @(Invoke-Json -Method GET -Path '/agents' -Authenticated) }
function Assert-AgentSet([string[]]$Expected) {
    $actual = @(Get-Agents | ForEach-Object { $_.agentId } | Sort-Object)
    $wanted = @($Expected | Sort-Object)
    if (@(Compare-Object $wanted $actual).Count -ne 0) { Fail "Unexpected connected agents. Expected [$($wanted -join ', ')], got [$($actual -join ', ')]." }
    $connections = @(Get-Agents)
    if (@($connections | Group-Object agentId | Where-Object Count -ne 1).Count -ne 0) { Fail 'Duplicate agent connections were reported.' }
}
function Assert-Ping([string]$AgentId) {
    $pong = Invoke-Json -Method POST -Path "/agents/$AgentId/ping" -Authenticated
    if ($null -eq $pong -or [string]::IsNullOrWhiteSpace($pong.correlationId)) { Fail "Ping to $AgentId did not return a pong." }
}

if (-not ('ConsoleControl' -as [type])) {
    Add-Type @'
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
public static class ConsoleControl {
  [DllImport("kernel32.dll", SetLastError=true)] static extern bool FreeConsole();
  [DllImport("kernel32.dll", SetLastError=true)] static extern bool AttachConsole(uint pid);
  [DllImport("kernel32.dll", SetLastError=true)] static extern bool SetConsoleCtrlHandler(IntPtr handler, bool add);
  [DllImport("kernel32.dll", SetLastError=true)] static extern bool GenerateConsoleCtrlEvent(uint type, uint group);
  [DllImport("ntdll.dll")] static extern int NtSuspendProcess(IntPtr handle);
  [DllImport("ntdll.dll")] static extern int NtResumeProcess(IntPtr handle);
  public static void Suspend(int processId) { using(var p=Process.GetProcessById(processId)) if(NtSuspendProcess(p.Handle)!=0) throw new InvalidOperationException("NtSuspendProcess failed."); }
  public static void Resume(int processId) { using(var p=Process.GetProcessById(processId)) if(NtResumeProcess(p.Handle)!=0) throw new InvalidOperationException("NtResumeProcess failed."); }
  public static bool SendCtrlC(int processId) { FreeConsole(); if(!AttachConsole((uint)processId)) { AttachConsole(0xFFFFFFFF); return false; } SetConsoleCtrlHandler(IntPtr.Zero,true); var ok=GenerateConsoleCtrlEvent(0,0); System.Threading.Thread.Sleep(250); FreeConsole(); AttachConsole(0xFFFFFFFF); SetConsoleCtrlHandler(IntPtr.Zero,false); return ok; }
}
'@
}

function Start-TestProcess {
    param([string]$Name, [string]$AssemblyPath, [hashtable]$Environment)
    $configPath = Join-Path $workDirectory "$Name.json"
    $pidPath = Join-Path $workDirectory "$Name.pid"
    $stdoutPath = Join-Path $LogDirectory "$Name.stdout.log"
    $stderrPath = Join-Path $LogDirectory "$Name.stderr.log"
    [pscustomobject]@{ AssemblyPath = $AssemblyPath; Environment = $Environment; PidPath = $pidPath; StdOutPath = $stdoutPath; StdErrPath = $stderrPath } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $configPath -Encoding UTF8
    $relayPath = Join-Path $workDirectory "$Name.relay.ps1"
    @'
param([string]$ConfigurationPath)
$cfg = Get-Content -LiteralPath $ConfigurationPath -Raw | ConvertFrom-Json
$psi = [Diagnostics.ProcessStartInfo]::new()
$psi.FileName = 'dotnet'
$psi.Arguments = '"' + $cfg.AssemblyPath + '"'
$psi.WorkingDirectory = [IO.Path]::GetDirectoryName($cfg.AssemblyPath)
$psi.UseShellExecute = $false
$psi.RedirectStandardOutput = $true
$psi.RedirectStandardError = $true
$psi.CreateNoWindow = $false
foreach ($entry in $cfg.Environment.PSObject.Properties) { $psi.EnvironmentVariables[$entry.Name] = [string]$entry.Value }
$child = [Diagnostics.Process]::new(); $child.StartInfo = $psi
if (-not $child.Start()) { throw 'Could not start child process.' }
Set-Content -LiteralPath $cfg.PidPath -Value $child.Id -NoNewline
$out = $child.StandardOutput.ReadToEndAsync(); $err = $child.StandardError.ReadToEndAsync()
$child.WaitForExit(); [IO.File]::WriteAllText($cfg.StdOutPath, $out.Result); [IO.File]::WriteAllText($cfg.StdErrPath, $err.Result)
'@ | Set-Content -LiteralPath $relayPath -Encoding UTF8
    $relay = Start-Process -FilePath powershell.exe -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $relayPath, '-ConfigurationPath', $configPath) -WindowStyle Hidden -PassThru
    Wait-Until -TimeoutSeconds 15 -Description "PID of $Name" -Condition { Test-Path -LiteralPath $pidPath }
    $childPid = [int](Get-Content -LiteralPath $pidPath -Raw)
    $item = [pscustomobject]@{ Name = $Name; Pid = $childPid; Relay = $relay; StdOutPath = $stdoutPath; StdErrPath = $stderrPath; Stopped = $false }
    $script:started += $item
    Write-Result "Started $Name (PID $childPid)."
    return $item
}

function Stop-TestProcess {
    param($Process, [switch]$Required)
    if ($Process.Stopped) { return }
    try {
        $signalScript = Join-Path $workDirectory 'signal.ps1'
        @'
param([int]$TargetPid)
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class SignalHelper {
 [DllImport("kernel32.dll", SetLastError=true)] static extern bool FreeConsole();
 [DllImport("kernel32.dll", SetLastError=true)] static extern bool AttachConsole(uint pid);
 [DllImport("kernel32.dll", SetLastError=true)] static extern bool SetConsoleCtrlHandler(IntPtr handler, bool add);
 [DllImport("kernel32.dll", SetLastError=true)] static extern bool GenerateConsoleCtrlEvent(uint type, uint group);
 public static bool Send(int pid) { FreeConsole(); if (!AttachConsole((uint)pid)) return false; SetConsoleCtrlHandler(IntPtr.Zero,true); bool result = GenerateConsoleCtrlEvent(0,0); System.Threading.Thread.Sleep(250); FreeConsole(); return result; }
}
"@
if (-not [SignalHelper]::Send($TargetPid)) { exit 1 }
'@ | Set-Content -LiteralPath $signalScript -Encoding UTF8
        $helper = Start-Process -FilePath powershell.exe -ArgumentList @('-NoProfile','-ExecutionPolicy','Bypass','-File', $signalScript, '-TargetPid', $Process.Pid) -WindowStyle Hidden -PassThru -Wait
        if ($helper.ExitCode -ne 0) { throw 'GenerateConsoleCtrlEvent failed.' }
        Wait-Until -TimeoutSeconds $ShutdownTimeoutSeconds -Description "controlled shutdown of $($Process.Name)" -Condition { -not (Get-Process -Id $Process.Pid -ErrorAction SilentlyContinue) }
        $Process.Stopped = $true
        Write-Result "Stopped $($Process.Name) gracefully."
    } catch {
        $script:failed = $true
        Write-Warning "Controlled shutdown of $($Process.Name) could not be verified: $($_.Exception.Message)"
        if ($Required) { throw }
    }
}

function Start-Api([int]$Port, [hashtable]$BaseEnvironment, [string]$Name = 'api') {
    $env = @{} + $BaseEnvironment
    $env['ASPNETCORE_URLS'] = "https://127.0.0.1:$Port"
    return Start-TestProcess -Name $Name -AssemblyPath (Join-Path $repositoryRoot 'ElPrado.Migraciones.Api\\bin\\Release\\net7.0\\ElPrado.Migraciones.Api.dll') -Environment $env
}

try {
    New-Item -ItemType Directory -Force -Path $LogDirectory, $workDirectory | Out-Null
    if (-not $SkipBuild) {
        Write-Result 'Building API and Agent (Release/net7.0).'
        & dotnet build (Join-Path $repositoryRoot 'ElPrado.Migraciones.Api\\ElPrado.Migraciones.Api.csproj') -c Release --nologo
        if ($LASTEXITCODE -ne 0) { Fail 'API build failed.' }
        & dotnet build (Join-Path $repositoryRoot 'ElPrado.Migraciones.Agent\\ElPrado.Migraciones.Agent.csproj') -c Release --nologo
        if ($LASTEXITCODE -ne 0) { Fail 'Agent build failed.' }
    }
    $port = Get-FreeTcpPort; $script:apiUrl = "https://127.0.0.1:$port"
    $testSecret = 'e2e-' + [guid]::NewGuid().ToString('N')
    $salt = Get-RandomBytes 16
    $pbkdf2 = New-Object Security.Cryptography.Rfc2898DeriveBytes($testSecret, $salt, 210000, [Security.Cryptography.HashAlgorithmName]::SHA512)
    try { $derived = $pbkdf2.GetBytes(32) }
    finally { $pbkdf2.Dispose() }
    $secretHash = 'pbkdf2-sha512-v1$210000$' + [Convert]::ToBase64String($salt) + '$' + [Convert]::ToBase64String($derived)
    $key = [Convert]::ToBase64String((Get-RandomBytes 32))
    $apiEnvironment = @{
        'ASPNETCORE_ENVIRONMENT' = 'Production'; 'MigrationAuthentication__AllowInsecureLocalRequests' = 'false';
        'MigrationAuthentication__Jwt__Issuer' = 'migraciones-e2e'; 'MigrationAuthentication__Jwt__Audience' = 'migraciones-e2e'; 'MigrationAuthentication__Jwt__SigningKey' = $key;
        'MigrationAuthentication__Admin__Username' = 'e2e-admin'; 'MigrationAuthentication__Admin__PasswordHash' = $secretHash;
        'MigrationAuthentication__RateLimit__PermitLimit' = '100'; 'MigrationAuthentication__RateLimit__WindowSeconds' = '60'; 'MigrationAuthentication__AgentCommunication__PingTimeoutSeconds' = '10';
        'MigrationAuthentication__Agents__0__AgentId' = 'DEV'; 'MigrationAuthentication__Agents__0__SecretHash' = $secretHash; 'MigrationAuthentication__Agents__0__Enabled' = 'true';
        'MigrationAuthentication__Agents__1__AgentId' = 'PROD_A'; 'MigrationAuthentication__Agents__1__SecretHash' = $secretHash; 'MigrationAuthentication__Agents__1__Enabled' = 'true';
        'MigrationAuthentication__Agents__2__AgentId' = 'PROD_B'; 'MigrationAuthentication__Agents__2__SecretHash' = $secretHash; 'MigrationAuthentication__Agents__2__Enabled' = 'true'
    }
    $api = Start-Api -Port $port -BaseEnvironment $apiEnvironment
    Wait-Until -TimeoutSeconds $StartupTimeoutSeconds -Description 'API health endpoint' -Condition { (Invoke-WebRequest -UseBasicParsing -TimeoutSec 3 "$script:apiUrl/health").StatusCode -eq 200 }
    $login = Invoke-Json -Method POST -Path '/auth/admin/login' -Body @{ username = 'e2e-admin'; password = $testSecret }
    $script:adminToken = $login.accessToken
    if ([string]::IsNullOrWhiteSpace($adminToken)) { Fail 'Could not obtain the test administrator token.' }
    $agents = @()
    foreach ($identity in 'DEV', 'PROD_A', 'PROD_B') {
        $agentEnvironment = @{ 'MigrationAgentAuthentication__ApiUrl' = $apiUrl; 'MigrationAgentAuthentication__AgentId' = $identity; 'MigrationAgentAuthentication__AgentSecret' = $testSecret; 'MigrationAgentAuthentication__RenewalMarginSeconds' = '120'; 'MigrationAgentAuthentication__Retry__BaseDelaySeconds' = '1'; 'MigrationAgentAuthentication__Retry__MaxDelaySeconds' = '30'; 'MigrationAgentAuthentication__Retry__JitterPercent' = '0' }
        $agents += Start-TestProcess -Name ("agent-$identity") -AssemblyPath (Join-Path $repositoryRoot 'ElPrado.Migraciones.Agent\\bin\\Release\\net7.0\\ElPrado.Migraciones.Agent.dll') -Environment $agentEnvironment
    }
    $watch = [Diagnostics.Stopwatch]::StartNew(); Wait-Until -TimeoutSeconds $StartupTimeoutSeconds -Description 'three simultaneous agent connections' -Condition { Assert-AgentSet @('DEV','PROD_A','PROD_B'); $true }; $scenarioTimes['E01'] = $watch.Elapsed
    foreach ($identity in 'DEV', 'PROD_A', 'PROD_B') { Assert-Ping $identity }
    Write-Result "E01 passed in $([math]::Round($scenarioTimes['E01'].TotalSeconds,1)) seconds."

    $dev = $agents | Where-Object Name -eq 'agent-DEV'
    $watch = [Diagnostics.Stopwatch]::StartNew()
    try { for ($i = 1; $i -le $ReconnectIterations; $i++) {
        [ConsoleControl]::Suspend($dev.Pid); Write-Result "E05 iteration ${i}: DEV process suspended."
        try { Wait-Until -TimeoutSeconds $ReconnectTimeoutSeconds -Description "DEV disconnection (iteration ${i})" -Condition { @((Get-Agents | ForEach-Object agentId) | Where-Object { $_ -eq 'DEV' }).Count -eq 0 } }
        finally { [ConsoleControl]::Resume($dev.Pid); Write-Result "E05 iteration ${i}: DEV process resumed." }
        Wait-Until -TimeoutSeconds $ReconnectTimeoutSeconds -Description "DEV reconnection (iteration ${i})" -Condition { Assert-AgentSet @('DEV','PROD_A','PROD_B'); $true }
        if (-not (Get-Process -Id $dev.Pid -ErrorAction SilentlyContinue)) { Fail 'DEV process changed or exited during reconnection.' }
        Assert-Ping 'DEV'
    }
    $scenarioTimes['E05'] = $watch.Elapsed; Write-Result "E05 passed in $([math]::Round($scenarioTimes['E05'].TotalSeconds,1)) seconds."
    } catch { $failed = $true; $scenarioTimes['E05'] = $watch.Elapsed; Write-Result "E05 FAILED: $($_.Exception.Message)" }

    $watch = [Diagnostics.Stopwatch]::StartNew(); Stop-TestProcess -Process $api -Required
    $api = Start-Api -Port $port -BaseEnvironment $apiEnvironment -Name 'api-restarted'
    Wait-Until -TimeoutSeconds $StartupTimeoutSeconds -Description 'restarted API health endpoint' -Condition { (Invoke-WebRequest -UseBasicParsing -TimeoutSec 3 "$script:apiUrl/health").StatusCode -eq 200 }
    $login = Invoke-Json -Method POST -Path '/auth/admin/login' -Body @{ username = 'e2e-admin'; password = $testSecret }; $script:adminToken = $login.accessToken
    Wait-Until -TimeoutSeconds $ReconnectTimeoutSeconds -Description 'three agents after API restart' -Condition { Assert-AgentSet @('DEV','PROD_A','PROD_B'); $true }
    foreach ($agent in $agents) { if (-not (Get-Process -Id $agent.Pid -ErrorAction SilentlyContinue)) { Fail "$($agent.Name) PID changed during API restart." } }
    foreach ($identity in 'DEV', 'PROD_A', 'PROD_B') { Assert-Ping $identity }
    $scenarioTimes['E06'] = $watch.Elapsed; Write-Result "E06 passed in $([math]::Round($scenarioTimes['E06'].TotalSeconds,1)) seconds."

    $watch = [Diagnostics.Stopwatch]::StartNew()
    foreach ($agent in $agents) { Stop-TestProcess -Process $agent -Required }
    Wait-Until -TimeoutSeconds $ShutdownTimeoutSeconds -Description 'empty API connection registry' -Condition { @(Get-Agents).Count -eq 0 }
    Stop-TestProcess -Process $api -Required
    $scenarioTimes['E14'] = $watch.Elapsed; Write-Result "E14 passed in $([math]::Round($scenarioTimes['E14'].TotalSeconds,1)) seconds."
    foreach ($process in $started) { if ($process.Relay -and -not $process.Relay.HasExited) { $process.Relay.WaitForExit(5000) | Out-Null } }
    $unhandled = Get-ChildItem -LiteralPath $LogDirectory -Filter '*.log' | Select-String -Pattern 'Unhandled exception|Application terminated unexpectedly|Agent terminated unexpectedly'
    if ($unhandled) { Fail 'Unhandled exceptions were found in captured logs.' }
    if (-not $failed) { Write-Result "SUCCESS. Logs: $LogDirectory" } else { Write-Result "INCOMPLETE. Logs: $LogDirectory" }
} catch {
    $failed = $true
    Write-Result "FAILED: $($_.Exception.Message)"
} finally {
    foreach ($process in @($started | Where-Object { -not $_.Stopped })) { Stop-TestProcess -Process $process }
    foreach ($process in $started) { if ($process.Relay -and -not $process.Relay.HasExited) { $process.Relay.WaitForExit(5000) | Out-Null } }
    if (Test-Path -LiteralPath $workDirectory) { Remove-Item -LiteralPath $workDirectory -Recurse -Force }
    if ($scenarioTimes.Count) { Write-Host ('[E2E] Durations: ' + (($scenarioTimes.GetEnumerator() | ForEach-Object { "$($_.Key)=$([math]::Round($_.Value.TotalSeconds,1))s" }) -join '; ')) }
}
if ($failed) { exit 1 }
exit 0
