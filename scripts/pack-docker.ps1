<#
.SYNOPSIS
    Builds the Docker image for this computer's Docker. Needs Docker. Never publishes anything.

.DESCRIPTION
    Packs the app that scripts/publish-admin.ps1 put in artifacts/admin. The image is tagged with the version in
    src/common.props and with "latest", under the name that deployment/docker/compose.yaml uses.

.PARAMETER Architecture
    The processor to build for. This computer's Docker must be able to run it to try the image.

.PARAMETER ExpectedVersion
    Stops unless src/common.props has exactly this version.

.EXAMPLE
    .\scripts\publish-admin.ps1 -Runtime linux-x64
    .\scripts\pack-docker.ps1
#>
[CmdletBinding()]
param(
    [ValidateSet('x64', 'arm64')]
    [string] $Architecture = 'x64',

    [string] $ExpectedVersion
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$image = 'ghcr.io/wayneboyles/entitleforge'
$root = Split-Path -Parent $PSScriptRoot

$version = "$(& dotnet msbuild (Join-Path $root 'src/EntitleForge.Admin/EntitleForge.Admin.csproj') '-getProperty:Version')".Trim()
if ($LASTEXITCODE -ne 0) {
    throw 'Could not read the version.'
}
if ($ExpectedVersion -and $ExpectedVersion -cne $version) {
    throw "You asked for $ExpectedVersion, but src/common.props has $version."
}
if (-not (Test-Path -LiteralPath (Join-Path $root "artifacts/admin/linux-$Architecture/EntitleForge.Admin"))) {
    throw "The app for linux-$Architecture isn't in artifacts/admin. Run scripts/publish-admin.ps1 first."
}

$platform = if ($Architecture -eq 'x64') { 'linux/amd64' } else { 'linux/arm64' }
# --pull gets the base image's latest security updates.
& docker buildx build --pull --load --platform $platform `
    --file (Join-Path $root 'deployment/docker/Dockerfile') `
    --tag "${image}:$version" --tag "${image}:latest" `
    --label "org.opencontainers.image.title=EntitleForge" `
    --label "org.opencontainers.image.version=$version" `
    --label "org.opencontainers.image.source=https://github.com/wayneboyles/EntitleForge" `
    --label "org.opencontainers.image.licenses=Apache-2.0" `
    $root
if ($LASTEXITCODE -ne 0) {
    throw "Building the image failed with exit code $LASTEXITCODE."
}

Write-Host "OK  ${image}:$version for $platform. It is only in this computer's Docker."
