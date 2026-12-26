<#
.SYNOPSIS
    Tests the solution, packs the two libraries and checks the packages. Never publishes anything.

.DESCRIPTION
    Writes the packages to artifacts/packages, which is not in git. The "Publish NuGet" workflow runs this same script,
    so a package that passes here is built the same way there.

    The version comes from src/common.props.

.PARAMETER ExpectedVersion
    Stops unless src/common.props has exactly this version.

.PARAMETER SkipTests
    Packs without running the tests first.

.EXAMPLE
    .\scripts\pack.ps1
#>
[CmdletBinding()]
param(
    [string] $ExpectedVersion,
    [switch] $SkipTests
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root 'artifacts/packages'
$packageIds = @('EntitleForge', 'EntitleForge.AspNetCore')

function Invoke-DotNet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($args[0]) failed with exit code $LASTEXITCODE."
    }
}

function Get-ProjectPath([string] $Id) {
    return Join-Path $root "src/$Id/$Id.csproj"
}

function Read-ZipText($Zip, [string] $Name) {
    $reader = New-Object System.IO.StreamReader($Zip.GetEntry($Name).Open())
    try {
        return $reader.ReadToEnd()
    }
    finally {
        $reader.Dispose()
    }
}

# Fails on any file that isn't expected, so nothing private can slip into a public package.
function Test-Package([string] $Id, [string] $Version, [string] $Framework) {
    $path = Join-Path $output "$Id.$Version.nupkg"
    $zip = [System.IO.Compression.ZipFile]::OpenRead($path)
    try {
        $files = @($zip.Entries | ForEach-Object { $_.FullName } | Where-Object {
            $_ -notlike 'package/services/metadata/core-properties/*.psmdcp'
        })
        $expected = @(
            '[Content_Types].xml', '_rels/.rels', "$Id.nuspec", 'README.md', 'icon.png',
            "lib/$Framework/$Id.dll", "lib/$Framework/$Id.xml"
        )

        $unexpected = @($files | Where-Object { $expected -cnotcontains $_ })
        $missing = @($expected | Where-Object { $files -cnotcontains $_ })
        if ($unexpected.Count -gt 0) {
            throw "$Id has unexpected files: $($unexpected -join ', ')"
        }
        if ($missing.Count -gt 0) {
            throw "$Id is missing files: $($missing -join ', ')"
        }

        $metadata = ([xml] (Read-ZipText $zip "$Id.nuspec")).package.metadata
        if ($metadata.id -cne $Id -or $metadata.version -cne $Version) {
            throw "$Id has the wrong identity: $($metadata.id) $($metadata.version)"
        }

        if ($Id -eq 'EntitleForge.AspNetCore') {
            $core = @($metadata.GetElementsByTagName('dependency') | Where-Object { $_.GetAttribute('id') -ceq 'EntitleForge' })
            if ($core.Count -ne 1 -or $core[0].GetAttribute('version') -cne $Version) {
                throw "$Id must depend on EntitleForge $Version."
            }
        }
    }
    finally {
        $zip.Dispose()
    }

    Write-Host "OK  $Id $Version"
}

Add-Type -AssemblyName System.IO.Compression.FileSystem

$coreProject = Get-ProjectPath 'EntitleForge'
$version = "$(Invoke-DotNet msbuild $coreProject '-getProperty:Version')".Trim()
$framework = "$(Invoke-DotNet msbuild $coreProject '-getProperty:TargetFramework')".Trim()

if ($version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z][0-9A-Za-z.-]*)?$') {
    throw "The version in src/common.props is not valid: '$version'"
}
if ($ExpectedVersion -and $ExpectedVersion -cne $version) {
    throw "You asked for $ExpectedVersion, but src/common.props has $version."
}

if (-not $SkipTests) {
    Invoke-DotNet test (Join-Path $root 'EntitleForge.slnx') --configuration Release
}

# Remove packages from earlier runs, so only this version is left to check and publish.
New-Item -ItemType Directory -Path $output -Force | Out-Null
Get-ChildItem -Path $output -File | Where-Object { $_.Extension -in '.nupkg', '.snupkg' } | Remove-Item

$ciBuild = if ($env:GITHUB_ACTIONS -eq 'true') { 'true' } else { 'false' }
foreach ($id in $packageIds) {
    Invoke-DotNet pack (Get-ProjectPath $id) --configuration Release --output $output "-p:ContinuousIntegrationBuild=$ciBuild"
}

$expectedPackages = @($packageIds | ForEach-Object { "$_.$version.nupkg"; "$_.$version.snupkg" } | Sort-Object)
$actualPackages = @(Get-ChildItem -Path $output -File | ForEach-Object { $_.Name } | Sort-Object)
if (($expectedPackages -join '|') -cne ($actualPackages -join '|')) {
    throw "Expected these packages: $($expectedPackages -join ', '). Found: $($actualPackages -join ', ')"
}

foreach ($id in $packageIds) {
    Test-Package $id $version $framework
}

Write-Host "Packages are in $output. Nothing was published."
