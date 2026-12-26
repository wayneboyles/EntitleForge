#Requires -Version 5.1
<#
.SYNOPSIS
Installs EntitleForge Admin as a Windows Service, or updates it.

.DESCRIPTION
Run it from an elevated PowerShell. Running it again with newer files updates the app and keeps its settings and data.

The service runs as its own account, NT SERVICE\EntitleForgeAdmin. Windows manages that account; it has no password and
isn't an administrator. Only that account, SYSTEM and Administrators can open the app, its settings and its data.

A first install refuses folders that belong to anyone else, because their owner could keep access to them.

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

# The same whatever language Windows is in.
$systemSid = 'S-1-5-18'
$administratorsSid = 'S-1-5-32-544'
$trustedInstallerSid = 'S-1-5-80-956008885-3418522649-1831038044-1853292631-2271478464'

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

function Get-ServiceSid {
    param([string] $Name)

    # Windows derives the account's SID from the service name, so this works before the service exists.
    $output = & sc.exe showsid $Name
    if ("$output" -notmatch 'S-1-5-80(-\d+){5}') {
        throw "Could not find the account of service '$Name': $output"
    }
    return $Matches[0]
}

function Assert-TrustedItem {
    param([IO.FileSystemInfo] $Item, [string[]] $TrustedSids)

    # A link could lead the installer, or the app, to a folder that somebody else controls.
    if ($Item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw "'$($Item.FullName)' is a link to another place. Use a folder that isn't, and has no links above it."
    }
    $owner = (Get-Acl -LiteralPath $Item.FullName).GetOwner([Security.Principal.SecurityIdentifier])
    if ($TrustedSids -notcontains $owner.Value) {
        $name = try { $owner.Translate([Security.Principal.NTAccount]).Value } catch { $owner.Value }
        throw ("'$($Item.FullName)' belongs to $name, who could keep access to it after the install. " +
            'Move it away and run this again, or choose another folder. See deployment/README.md.')
    }
}

function Assert-TrustedFolder {
    param([string] $Path, [string[]] $TrustedSids)

    # The owner of any folder above could swap this one for another. The root of the drive can't be swapped.
    $folder = [IO.DirectoryInfo] $Path
    while ($folder.Parent) {
        if ($folder.Exists) {
            Assert-TrustedItem -Item $folder -TrustedSids $TrustedSids
        }
        $folder = $folder.Parent
    }

    # Any user can add files to a new folder in ProgramData, such as a database with an account of their own.
    if (Test-Path -LiteralPath $Path) {
        Get-ChildItem -LiteralPath $Path -Recurse -Force | ForEach-Object {
            Assert-TrustedItem -Item $_ -TrustedSids $TrustedSids
        }
    }
}

function New-FolderSecurity {
    param([string] $ServiceSid, [Security.AccessControl.FileSystemRights] $ServiceRights)

    $security = New-Object Security.AccessControl.DirectorySecurity
    $security.SetAccessRuleProtection($true, $false)
    $security.SetOwner([Security.Principal.SecurityIdentifier] $administratorsSid)
    $rights = [ordered]@{ $systemSid = 'FullControl'; $administratorsSid = 'FullControl'; $ServiceSid = $ServiceRights }
    foreach ($sid in $rights.Keys) {
        $security.AddAccessRule((New-Object Security.AccessControl.FileSystemAccessRule(
            [Security.Principal.SecurityIdentifier] $sid, [Security.AccessControl.FileSystemRights] $rights[$sid],
            'ContainerInherit, ObjectInherit', 'None', 'Allow')))
    }
    return $security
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
$serviceSid = Get-ServiceSid $serviceName
$trustedSids = $systemSid, $administratorsSid, $trustedInstallerSid, $serviceSid
$isFirstInstall = -not $service
if ($isFirstInstall) {
    Assert-TrustedFolder -Path $InstallPath -TrustedSids $trustedSids
    Assert-TrustedFolder -Path $DataPath -TrustedSids $trustedSids
}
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

if (-not (Test-Path -LiteralPath $settingsPath)) {
    New-Settings -Path $settingsPath -Data $DataPath
}
New-Item -ItemType Directory -Path $DataPath -Force | Out-Null

Write-Host 'Setting permissions...'
# These replace every permission the folders had and make Administrators the owner, whoever created them.
Set-Acl -LiteralPath $DataPath -AclObject (New-FolderSecurity -ServiceSid $serviceSid -ServiceRights Modify)
# Folders outside Program Files often let any user change files, and so replace the app.
Set-Acl -LiteralPath $InstallPath -AclObject (New-FolderSecurity -ServiceSid $serviceSid -ServiceRights ReadAndExecute)

if ($isFirstInstall) {
    # Again, now that nobody else can add anything: a file may have been slipped in since the first check.
    Assert-TrustedFolder -Path $InstallPath -TrustedSids $trustedSids
    Assert-TrustedFolder -Path $DataPath -TrustedSids $trustedSids
}

# Only now, so running this again after the check above failed is still a first install, and checks again.
if (-not $service) {
    Write-Host 'Creating the service...'
    New-Service -Name $serviceName -DisplayName 'EntitleForge Admin' -StartupType Automatic `
        -Description 'Issues and manages EntitleForge licenses.' -BinaryPathName "`"$exePath`"" | Out-Null
    Invoke-Native sc.exe @('failure', $serviceName, 'reset=', '86400', 'actions=', 'restart/5000/restart/5000/restart/60000')
}
# Every time, so a first install that stopped halfway never leaves the service running as SYSTEM.
Invoke-Native sc.exe @('config', $serviceName, 'obj=', $account)
# The settings file may hold the SMTP password. It already has the folder's permissions; icacls only knows the account by now.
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
