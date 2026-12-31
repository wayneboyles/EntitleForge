#Requires -Version 7
<#
.SYNOPSIS
    Runs scripts/test-msi.ps1 in a new Windows Sandbox, and closes the sandbox afterwards.

.DESCRIPTION
    The results and the installer's logs go to artifacts/sandbox/out, which is replaced each time.

    The sandbox has no network and is deleted when it closes, so nothing is installed on this computer. Needs Windows 11 24H2 or
    later, with the feature Windows Sandbox turned on. Only one sandbox can run at a time.

    Inside the sandbox only, this turns off Smart App Control. In a new Windows it is in evaluation mode, and then makes every
    install of a package it doesn't know wait two minutes. So this doesn't test what Smart App Control does with the installer.

.PARAMETER OldMsi
    The installer to start with. Make it with: .\scripts\pack-msi.ps1 -Version 0.0.1

.PARAMETER NewMsi
    An installer with a higher version.

.PARAMETER TimeoutMinutes
    When to give up.

.PARAMETER KeepOpen
    Leaves the sandbox open afterwards, to look around in it.

.EXAMPLE
    .\scripts\pack-msi.ps1 -Version 0.0.1
    .\scripts\pack-msi.ps1
    .\scripts\test-msi-sandbox.ps1
#>
[CmdletBinding()]
param(
    [string] $OldMsi = (Join-Path $PSScriptRoot '../artifacts/windows-0.0.1/entitleforge-windows-x64.msi'),

    [string] $NewMsi = (Join-Path $PSScriptRoot '../artifacts/windows/entitleforge-windows-x64.msi'),

    [int] $TimeoutMinutes = 45,

    [switch] $KeepOpen
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

if (-not (Get-Command wsb.exe -ErrorAction SilentlyContinue)) {
    throw 'Windows Sandbox is missing. Turn on the Windows feature "Windows Sandbox". It needs Windows 11 24H2 or later.'
}
foreach ($msi in $OldMsi, $NewMsi) {
    if (-not (Test-Path -LiteralPath $msi)) { throw "'$msi' doesn't exist. Run scripts/pack-msi.ps1 first." }
}

function Get-Sandbox { @((& wsb.exe list --raw | ConvertFrom-Json).WindowsSandboxEnvironments | ForEach-Object { $_.Id }) }

if (Get-Sandbox) { throw 'A Windows Sandbox is already open. Close it first.' }

$work = Join-Path (Split-Path -Parent $PSScriptRoot) 'artifacts/sandbox'
if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
$in = (New-Item -ItemType Directory -Path (Join-Path $work 'in')).FullName
$out = (New-Item -ItemType Directory -Path (Join-Path $work 'out')).FullName
Copy-Item -LiteralPath $OldMsi -Destination (Join-Path $in 'old.msi')
Copy-Item -LiteralPath $NewMsi -Destination (Join-Path $in 'new.msi')
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'test-msi.ps1') -Destination $in

# Runs inside the sandbox.
Set-Content -LiteralPath (Join-Path $in 'run.ps1') -Value @'
$log = 'C:\out\test.log'
try {
    Set-ItemProperty HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy VerifiedAndReputablePolicyState 0 -Type DWord -ErrorAction Stop
    & "$env:SystemRoot\System32\CiTool.exe" --refresh --json | Out-Null
    "Smart App Control is off in this sandbox (CiTool: $LASTEXITCODE)." | Set-Content $log
    Copy-Item C:\in C:\work -Recurse
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\work\test-msi.ps1 -OldMsi C:\work\old.msi -NewMsi C:\work\new.msi -LogFolder C:\out\logs *>&1 |
        ForEach-Object { "$_" | Add-Content $log }
    $code = $LASTEXITCODE
}
catch {
    "$_" | Add-Content $log
    $code = 1
}
Set-Content C:\out\exit-code.txt $code
'@

$escape = { param($Path) [Security.SecurityElement]::Escape($Path) }
# Without vGPU: with it, the sandbox closes by itself on some computers.
$config = Join-Path $work 'test.wsb'
Set-Content -LiteralPath $config -Value @"
<Configuration>
  <vGPU>Disable</vGPU>
  <Networking>Disable</Networking>
  <MemoryInMB>4096</MemoryInMB>
  <MappedFolders>
    <MappedFolder><HostFolder>$(& $escape $in)</HostFolder><SandboxFolder>C:\in</SandboxFolder><ReadOnly>true</ReadOnly></MappedFolder>
    <MappedFolder><HostFolder>$(& $escape $out)</HostFolder><SandboxFolder>C:\out</SandboxFolder></MappedFolder>
  </MappedFolders>
  <LogonCommand><Command>powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\in\run.ps1</Command></LogonCommand>
</Configuration>
"@

$time = [Diagnostics.Stopwatch]::StartNew()
Start-Process -FilePath $config
Write-Host 'Starting Windows Sandbox...'
$log = Join-Path $out 'test.log'
$done = Join-Path $out 'exit-code.txt'
$shown = 0
$id = $null
try {
    do {
        Start-Sleep -Seconds 1
        $finished = Test-Path -LiteralPath $done
        if (-not $id) { $id = Get-Sandbox | Select-Object -First 1 }
        elseif (-not $finished -and -not (Get-Sandbox)) { throw 'The sandbox was closed before the test finished.' }
        if (Test-Path -LiteralPath $log) {
            # The sandbox may be writing to it.
            $lines = @(try { Get-Content -LiteralPath $log -ErrorAction Stop } catch { })
            if ($lines.Count -gt $shown) { $lines[$shown..($lines.Count - 1)] | Write-Host; $shown = $lines.Count }
        }
        if ($time.Elapsed.TotalMinutes -gt $TimeoutMinutes) { throw "The test didn't finish in $TimeoutMinutes minutes." }
    } until ($finished)
}
finally {
    if ($id -and -not $KeepOpen) { & wsb.exe stop --id $id | Out-Null }
}

Write-Host ('Took {0:m\:ss}. Logs: {1}' -f $time.Elapsed, $out)
if ("$(Get-Content -LiteralPath $done)".Trim() -ne '0') { throw 'The test failed.' }
