<#
.SYNOPSIS
    Builds the Windows installer. Runs on Windows. Never publishes anything, and doesn't sign it.

.DESCRIPTION
    Packs the app that scripts/publish-admin.ps1 put in artifacts/admin/win-x64, and Caddy, which it downloads from Caddy's GitHub
    releases to artifacts/caddy the first time. Writes the .msi to artifacts/windows, which is
    not in git. The version comes from src/common.props.

.PARAMETER Version
    Another version, to test updates with. Its file goes to artifacts/windows-<version>, so it can't be released by accident.

.PARAMETER ExpectedVersion
    Stops unless src/common.props has exactly this version.

.EXAMPLE
    .\scripts\publish-admin.ps1 -Runtime win-x64
    .\scripts\pack-msi.ps1
#>
[CmdletBinding()]
param(
    [string] $Version,

    [string] $ExpectedVersion
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# To update Caddy, change both. The checksum is in caddy_<version>_checksums.txt of its release.
$caddyVersion = '2.11.9'
$caddySha512 = '98753d5d42650383d00619ac70917a217141f9e92314185bf6c1b8b439cfcfdf8393da0ebb4675c8cb3b23d29a19aabe99dc5aca64fa1bfc3a1ba22509b06871'

$root = Split-Path -Parent $PSScriptRoot
$app = Join-Path $root 'artifacts/admin/win-x64'

$released = "$(& dotnet msbuild (Join-Path $root 'src/EntitleForge.Admin/EntitleForge.Admin.csproj') '-getProperty:Version')".Trim()
if ($LASTEXITCODE -ne 0) {
    throw 'Could not read the version.'
}
if ($ExpectedVersion -and $ExpectedVersion -cne $released) {
    throw "You asked for $ExpectedVersion, but src/common.props has $released."
}

$folder = if ($Version) { "windows-$Version" } else { 'windows' }
if (-not $Version) {
    $Version = $released
}
# Windows Installer only compares three numbers, so it would treat 1.2.0-beta.1 and 1.2.0 as the same version.
if ($Version -notmatch '^\d{1,3}\.\d{1,3}\.\d{1,5}$') {
    throw "An installer can't have version '$Version'. Use three numbers, without a suffix such as -beta.1."
}
if (-not (Test-Path -LiteralPath (Join-Path $app 'EntitleForge.Admin.exe'))) {
    throw "The app isn't in '$app'. Run scripts/publish-admin.ps1 first."
}

$output = Join-Path $root "artifacts/$folder"
$work = Join-Path $root "artifacts/obj/$folder"
# Always from scratch: WiX doesn't notice that the app or the license changed, and would pack the old ones again.
foreach ($old in $output, $work) {
    if (Test-Path -LiteralPath $old) {
        Remove-Item -LiteralPath $old -Recurse -Force
    }
}
New-Item -ItemType Directory -Path $work | Out-Null
# The setup screens can only show RTF, in a narrow box, so its lines are joined into paragraphs.
$license = [IO.File]::ReadAllText((Join-Path $root 'LICENSE')).Trim() -replace '\r', '' -replace '(?<=[^\n])\n[ \t]*(?=\S)', ' '
$license = $license -replace '(?m)^[ \t]+', '' -replace '([\\{}])', '\$1' -replace '\n', "\par`r`n"
$licenseRtf = Join-Path $work 'license.rtf'
[IO.File]::WriteAllText($licenseRtf, "{\rtf1\ansi\deff0{\fonttbl{\f0 Tahoma;}}\fs16`r`n$license}", [Text.Encoding]::ASCII)

$caddyZip = Join-Path $root "artifacts/caddy/caddy-$caddyVersion.zip"
if (-not (Test-Path -LiteralPath $caddyZip)) {
    New-Item -ItemType Directory -Path (Split-Path -Parent $caddyZip) -Force | Out-Null
    Invoke-WebRequest "https://github.com/caddyserver/caddy/releases/download/v$caddyVersion/caddy_${caddyVersion}_windows_amd64.zip" -OutFile "$caddyZip.part"
    Move-Item -LiteralPath "$caddyZip.part" -Destination $caddyZip
}
# Every time, not only after downloading.
if ((Get-FileHash -LiteralPath $caddyZip -Algorithm SHA512).Hash -ne $caddySha512) {
    throw "'$caddyZip' has another checksum than Caddy $caddyVersion. Delete it and try again."
}
$caddy = Join-Path $work 'caddy'
Expand-Archive -LiteralPath $caddyZip -DestinationPath $caddy

$actions = Join-Path $work 'actions'
& dotnet build (Join-Path $root 'deployment/windows/msi/actions/EntitleForge.SetupActions.csproj') --configuration Release `
    "-p:OutputPath=$actions/" "-p:BaseIntermediateOutputPath=$work/actions-obj/"
if ($LASTEXITCODE -ne 0) {
    throw "Building the setup screens' code failed with exit code $LASTEXITCODE."
}

& dotnet build (Join-Path $root 'deployment/windows/msi/EntitleForge.wixproj') --configuration Release `
    "-p:ProductVersion=$Version" "-p:AppFolder=$app" "-p:LicenseRtf=$licenseRtf" `
    "-p:CaddyFolder=$caddy" "-p:SetupActions=$(Join-Path $actions 'EntitleForge.SetupActions.CA.dll')" `
    "-p:OutputPath=$output/" "-p:IntermediateOutputPath=$work/"
if ($LASTEXITCODE -ne 0) {
    throw "Building the installer failed with exit code $LASTEXITCODE."
}
# WiX makes a folder for the language.
Move-Item -LiteralPath (Join-Path $output 'en-US/entitleforge-windows-x64.msi') -Destination $output
Remove-Item -LiteralPath (Join-Path $output 'en-US') -Recurse

Write-Host "OK  $(Join-Path $output 'entitleforge-windows-x64.msi') $Version. Nothing was published."
