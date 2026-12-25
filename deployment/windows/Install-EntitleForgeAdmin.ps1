#Requires -Version 5.1
<#
.SYNOPSIS
Installs EntitleForge Admin as a Windows Service, or updates it.

.DESCRIPTION
Run it from an elevated PowerShell. Running it again with newer files updates the app and keeps its settings and data.

The service runs as its own account, NT SERVICE\EntitleForgeAdmin. Windows manages that account; it has no password and
isn't an administrator. Only that account, SYSTEM and Administrators can open the app, its settings and its data.

.PARAMETER SourcePath
The published app: the output folder of "dotnet publish".

.PARAMETER InstallPath
Where the app goes. An update replaces everything in this folder except appsettings.Production.json.

.PARAMETER DataPath
Where the database, key ring and unsent mail go. Only used by the first install; afterwards it is read from
appsettings.Production.json.

.EXAMPLE
.\Install-EntitleForgeAdmin.ps1 -SourcePath C:\Temp\EntitleForgeAdmin
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string] $SourcePath,

    [string] $InstallPath = (Join-Path $env:ProgramFiles 'EntitleForge\Admin'),

    [string] $DataPath = (Join-Path $env:ProgramData 'EntitleForge\Admin')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# The service's account and its encryption keys belong to this name. Renaming the service makes the signing keys unreadable.
$serviceName = 'EntitleForgeAdmin'
$account = "NT SERVICE\$serviceName"
$exeName = 'EntitleForge.Admin.exe'
$settingsName = 'appsettings.Production.json'
$eventSource = 'EntitleForge.Admin'

function Invoke-Native {
    param([string] $Command, [string[]] $Arguments, [int] $MaxExitCode = 0)

    $output = & $Command @Arguments
    if ($LASTEXITCODE -gt $MaxExitCode) {
        throw "$Command failed with exit code ${LASTEXITCODE}: $($output -join ' ')"
    }
}

function Get-FullPath {
    param([string] $Path)

    # Resolves against PowerShell's current folder, which .NET doesn't know about.
    $full = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Path)
    return $full.TrimEnd([IO.Path]::DirectorySeparatorChar)
}

function Test-SameOrInside {
    param([string] $Path, [string] $Folder)

    $separator = [IO.Path]::DirectorySeparatorChar
    return "$Path$separator".StartsWith("$Folder$separator", [StringComparison]::OrdinalIgnoreCase)
}

function Assert-SafePaths {
    param([string] $Source, [string] $Install, [string] $Data)

    if (-not (Test-Path -LiteralPath (Join-Path $Source $exeName))) {
        throw "$exeName is not in '$Source'. Publish the app for win-x64 first."
    }
    foreach ($path in $Install, $Data) {
        if (-not (Split-Path -Path $path -Parent)) {
            throw "'$path' is the root of a drive. Choose a folder of its own."
        }
    }
    if ((Test-SameOrInside $Source $Install) -or (Test-SameOrInside $Install $Source)) {
        throw 'SourcePath and InstallPath must be separate folders.'
    }
    if ((Test-SameOrInside $Data $Install) -or (Test-SameOrInside $Install $Data)) {
        throw 'DataPath and InstallPath must be separate folders, because an update replaces the files in InstallPath.'
    }

    # An update deletes files that are no longer part of the app, so never do that to a folder holding something else.
    if ((Test-Path -LiteralPath $Install) -and
        (Get-ChildItem -LiteralPath $Install -Force | Select-Object -First 1) -and
        -not (Test-Path -LiteralPath (Join-Path $Install $exeName))) {
        throw "'$Install' has files in it but isn't an EntitleForge Admin folder. Choose another InstallPath."
    }
}

function Assert-NewDataFolder {
    param([string] $Data)

    # This script replaces the folder's permissions, so it must not be pointed at a folder used for something else.
    if ((Test-Path -LiteralPath $Data) -and
        (Get-ChildItem -LiteralPath $Data -Force | Select-Object -First 1) -and
        -not (Test-Path -LiteralPath (Join-Path $Data 'licenses.db'))) {
        throw "'$Data' has files in it but no licenses.db. Choose another DataPath."
    }
}

function New-Settings {
    param([string] $Path, [string] $Data)

    $settings = [ordered]@{
        Admin   = [ordered]@{ DataPath = $Data }
        Api     = [ordered]@{ KnownProxies = @() }
        Logging = [ordered]@{
            EventLog = [ordered]@{
                LogLevel = [ordered]@{
                    'Default'                       = 'Information'
                    'Microsoft.AspNetCore'          = 'Warning'
                    'Microsoft.EntityFrameworkCore' = 'Warning'
                }
            }
        }
    }
    [IO.File]::WriteAllText($Path, ($settings | ConvertTo-Json -Depth 6))
}

function Read-DataPath {
    param([string] $Path)

    $settings = Get-Content -LiteralPath $Path -Raw | ConvertFrom-Json
    $admin = $settings.PSObject.Properties['Admin']
    if (-not $admin -or -not $admin.Value.PSObject.Properties['DataPath'] -or -not $admin.Value.DataPath) {
        throw "Admin:DataPath is missing from '$Path'."
    }
    return [string] $admin.Value.DataPath
}

$principal = [Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Run this from an elevated PowerShell (Run as administrator).'
}

$SourcePath = Get-FullPath $SourcePath
$InstallPath = Get-FullPath $InstallPath
$settingsPath = Join-Path $InstallPath $settingsName
$exePath = Join-Path $InstallPath $exeName

if (Test-Path -LiteralPath $settingsPath) {
    $existing = Get-FullPath (Read-DataPath $settingsPath)
    if ($PSBoundParameters.ContainsKey('DataPath') -and (Get-FullPath $DataPath) -ne $existing) {
        throw "The installed app uses '$existing'. To move the data, follow deployment/README.md."
    }
    $DataPath = $existing
}
else {
    $DataPath = Get-FullPath $DataPath
}

Assert-SafePaths -Source $SourcePath -Install $InstallPath -Data $DataPath
Assert-NewDataFolder -Data $DataPath

$service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
if ($service -and $service.Status -ne 'Stopped') {
    Write-Host 'Stopping the service...'
    Stop-Service -Name $serviceName
    $service.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(60))
}

Write-Host "Copying the app to $InstallPath..."
# Robocopy's exit codes below 8 mean success.
Invoke-Native robocopy.exe @(
    $SourcePath, $InstallPath, '/MIR', '/XF', $settingsName, '/R:5', '/W:2', '/NFL', '/NDL', '/NJH', '/NJS', '/NP'
) -MaxExitCode 7

if (-not $service) {
    Write-Host 'Creating the service...'
    New-Service -Name $serviceName -DisplayName 'EntitleForge Admin' -StartupType Automatic `
        -Description 'Issues and manages EntitleForge licenses.' -BinaryPathName "`"$exePath`"" | Out-Null
    Invoke-Native sc.exe @('failure', $serviceName, 'reset=', '86400', 'actions=', 'restart/5000/restart/5000/restart/60000')
}
# Every time, so a first install that stopped halfway never leaves the service running as SYSTEM.
Invoke-Native sc.exe @('config', $serviceName, 'obj=', $account)

if (-not (Test-Path -LiteralPath $settingsPath)) {
    New-Settings -Path $settingsPath -Data $DataPath
}
New-Item -ItemType Directory -Path $DataPath -Force | Out-Null

Write-Host 'Setting permissions...'
# S-1-5-18 is SYSTEM and S-1-5-32-544 is Administrators, whatever language Windows is in.
Invoke-Native icacls.exe @(
    $DataPath, '/inheritance:r', '/grant:r', '*S-1-5-18:(OI)(CI)F', '*S-1-5-32-544:(OI)(CI)F', "${account}:(OI)(CI)M"
)
# Folders outside Program Files often let any user change files, and so replace the app.
Invoke-Native icacls.exe @(
    $InstallPath, '/inheritance:r', '/grant:r', '*S-1-5-18:(OI)(CI)F', '*S-1-5-32-544:(OI)(CI)F', "${account}:(OI)(CI)RX"
)
# The settings file may hold the SMTP password.
Invoke-Native icacls.exe @(
    $settingsPath, '/inheritance:r', '/grant:r', '*S-1-5-18:F', '*S-1-5-32-544:F', "${account}:R"
)

if (-not [Diagnostics.EventLog]::SourceExists($eventSource)) {
    [Diagnostics.EventLog]::CreateEventSource($eventSource, 'Application')
}

Write-Host 'Starting the service...'
Start-Service -Name $serviceName

Write-Host ''
Write-Host "EntitleForge Admin is running as $account." -ForegroundColor Green
Write-Host "  App:      $InstallPath"
Write-Host "  Data:     $DataPath"
Write-Host "  Settings: $settingsPath"
Write-Host '  Log:      Event Viewer, Windows Logs, Application, source EntitleForge.Admin'
Write-Host 'On a new install, open http://localhost:7080/Account/Setup to create the first Administrator.'
Write-Host "It asks for the setup code in $(Join-Path $DataPath 'entitleforge-setup.txt'). Open that file as an administrator."
