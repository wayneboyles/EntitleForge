<#
.SYNOPSIS
    Builds the EntitleForge app for each platform, ready to package. Never publishes anything online.

.DESCRIPTION
    Writes one folder per platform to artifacts/admin, which is not in git. Each includes .NET, so the server doesn't need
    it. The Windows, Linux and Docker packages are all made from these folders.

    The version comes from src/common.props.

.PARAMETER Runtime
    The platforms to build. All of them by default.

.PARAMETER ExpectedVersion
    Stops unless src/common.props has exactly this version.

.EXAMPLE
    .\scripts\publish-admin.ps1 -Runtime win-x64
#>
[CmdletBinding()]
param(
    [ValidateSet('win-x64', 'linux-x64', 'linux-arm64')]
    [string[]] $Runtime = @('win-x64', 'linux-x64', 'linux-arm64'),

    [string] $ExpectedVersion
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src/EntitleForge.Admin/EntitleForge.Admin.csproj'

function Invoke-DotNet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($args[0]) failed with exit code $LASTEXITCODE."
    }
}

# Fails when the app is incomplete, or has files of a developer's own copy that must never reach a server.
function Test-App([string] $Path, [string] $Rid) {
    $executable = if ($Rid -like 'win-*') { 'EntitleForge.Admin.exe' } else { 'EntitleForge.Admin' }
    foreach ($name in $executable, 'appsettings.json', 'wwwroot') {
        if (-not (Test-Path -LiteralPath (Join-Path $Path $name))) {
            throw "$Rid is missing $name."
        }
    }

    $private = @(Get-ChildItem -LiteralPath $Path -Recurse -Force | Where-Object {
        $_.Name -like 'appsettings.*.json' -or $_.Name -like '*.db*' -or $_.Name -in 'dp-keys', 'mail-outbox', 'entitleforge-setup.txt'
    })
    if ($private.Count -gt 0) {
        throw "$Rid has files that must not be released: $(($private | ForEach-Object { $_.Name }) -join ', ')"
    }
}

$version = "$(Invoke-DotNet msbuild $project '-getProperty:Version')".Trim()
if ($ExpectedVersion -and $ExpectedVersion -cne $version) {
    throw "You asked for $ExpectedVersion, but src/common.props has $version."
}

$ciBuild = if ($env:GITHUB_ACTIONS -eq 'true') { 'true' } else { 'false' }
foreach ($rid in $Runtime) {
    $output = Join-Path $root "artifacts/admin/$rid"
    # Files of an earlier version would end up in the package.
    if (Test-Path -LiteralPath $output) {
        Remove-Item -LiteralPath $output -Recurse -Force
    }

    Invoke-DotNet publish $project --configuration Release --runtime $rid --self-contained --output $output "-p:ContinuousIntegrationBuild=$ciBuild"
    Test-App $output $rid
    Write-Host "OK  $rid $version"
}

Write-Host "The app is in $(Join-Path $root 'artifacts/admin'). Nothing was published online."
