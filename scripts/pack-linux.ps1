<#
.SYNOPSIS
    Builds the .deb and .rpm packages. Needs Docker. Never publishes anything.

.DESCRIPTION
    Packs the app that scripts/publish-admin.ps1 put in artifacts/admin. Writes the packages, the install script,
    compose.yaml and their checksums to artifacts/linux, which is not in git.

    The packages are made in a container, so they come out the same on Windows, which has no Linux file permissions.
    The version comes from src/common.props.

.PARAMETER Architecture
    The processors to build for. All of them by default.

.PARAMETER Version
    Another version, to test updates with. Its files go to artifacts/linux-<version>, so they can't be released by accident.

.PARAMETER ExpectedVersion
    Stops unless src/common.props has exactly this version.

.EXAMPLE
    .\scripts\publish-admin.ps1 -Runtime linux-x64
    .\scripts\pack-linux.ps1 -Architecture x64
#>
[CmdletBinding()]
param(
    [ValidateSet('x64', 'arm64')]
    [string[]] $Architecture = @('x64', 'arm64'),

    [string] $Version,

    [string] $ExpectedVersion
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# goreleaser/nfpm, December 2026. Pinned, because a tag can be moved to other code.
$nfpm = 'goreleaser/nfpm@sha256:e99e1949b642d2062086ad5d26e83259ff063ee5e05d7dfec2d031af6d3e9c61'

$root = Split-Path -Parent $PSScriptRoot

$released = "$(& dotnet msbuild (Join-Path $root 'src/EntitleForge.Admin/EntitleForge.Admin.csproj') '-getProperty:Version')".Trim()
if ($LASTEXITCODE -ne 0) {
    throw 'Could not read the version.'
}
if ($ExpectedVersion -and $ExpectedVersion -cne $released) {
    throw "You asked for $ExpectedVersion, but src/common.props has $released."
}

$folder = if ($Version) { "linux-$Version" } else { 'linux' }
if (-not $Version) {
    $Version = $released
}
if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.]+)?$') {
    throw "A package can't have version '$Version'. Use three numbers, such as 0.0.1."
}
$output = Join-Path $root "artifacts/$folder"

# Packages of an earlier version must not be released with these.
if (Test-Path -LiteralPath $output) {
    Remove-Item -LiteralPath $output -Recurse -Force
}
New-Item -ItemType Directory -Path $output | Out-Null

$pack = @'
set -eu
mkdir -p /stage/opt
cp -r /app /stage/opt/entitleforge
cp -r /linux/scripts /linux/entitleforge /linux/entitleforge.service /linux/appsettings.json /LICENSE /stage/
cp /linux/appsettings.Production.json /stage/opt/entitleforge/
find /stage/opt -type d -exec chmod 755 {} +
find /stage/opt -type f -exec chmod 644 {} +
chmod 755 /stage/opt/entitleforge/EntitleForge.Admin
[ ! -e /stage/opt/entitleforge/createdump ] || chmod 755 /stage/opt/entitleforge/createdump
for format in deb rpm; do
    nfpm package --config /linux/nfpm.yaml --packager "$format" --target "/output/$PACKAGE_FILE.$format"
done
'@ -replace "`r", ''

foreach ($arch in $Architecture) {
    $app = Join-Path $root "artifacts/admin/linux-$arch"
    if (-not (Test-Path -LiteralPath (Join-Path $app 'EntitleForge.Admin'))) {
        throw "The app isn't in '$app'. Run scripts/publish-admin.ps1 first."
    }

    $packageArch = if ($arch -eq 'x64') { 'amd64' } else { 'arm64' }
    & docker run --rm --entrypoint sh `
        --env "PACKAGE_VERSION=$Version" --env "PACKAGE_ARCH=$packageArch" --env "PACKAGE_FILE=entitleforge-linux-$arch" `
        --volume "${app}:/app:ro" `
        --volume "$(Join-Path $root 'deployment/linux'):/linux:ro" `
        --volume "$(Join-Path $root 'LICENSE'):/LICENSE:ro" `
        --volume "${output}:/output" `
        $nfpm -c $pack
    if ($LASTEXITCODE -ne 0) {
        throw "Packing for $arch failed with exit code $LASTEXITCODE."
    }
}

Copy-Item -LiteralPath (Join-Path $root 'deployment/linux/install.sh') -Destination $output
Copy-Item -LiteralPath (Join-Path $root 'deployment/docker/compose.yaml') -Destination $output

# The format of sha256sum, so that "sha256sum --check SHA256SUMS" works.
$sums = Get-ChildItem -LiteralPath $output -File | Sort-Object Name | ForEach-Object {
    "$((Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant())  $($_.Name)`n"
}
[IO.File]::WriteAllText((Join-Path $output 'SHA256SUMS'), -join $sums)

Get-ChildItem -LiteralPath $output -File | ForEach-Object { Write-Host "OK  $($_.Name)" }
Write-Host "Version $Version is in $output. Nothing was published."
