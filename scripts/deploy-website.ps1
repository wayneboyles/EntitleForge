#requires -Version 7.4
<#
.SYNOPSIS
    Builds the website and puts it on your server over SSH.

.DESCRIPTION
    Builds public/, which also checks its links, and stops if anything fails. Then sends the finished site to the server
    and replaces the old one: new files first, then pages that no longer exist are deleted.

    The server only needs SSH and a web server that serves the folder. public/README.md explains how to set it up once.

.PARAMETER Server
    Where to connect, as for ssh: user@host, a name from your SSH settings, or ssh://user@host:port.

.PARAMETER Path
    The website's folder on the server. It must exist, belong to you, and be empty or hold this website.

.PARAMETER SkipBuild
    Sends the site that is already in public/dist.

.EXAMPLE
    .\scripts\deploy-website.ps1 -Server you@your-server
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[A-Za-z0-9][\w.@:/\[\]-]*$', ErrorMessage = "'{0}' is not a server name.")]
    [string] $Server,

    # At least two folders deep, and without characters that mean something to the server's shell.
    [ValidatePattern('^(/[\w-][\w.-]*){2,}/?$', ErrorMessage = "'{0}' is not a full path such as /var/www/entitleforge.")]
    [string] $Path = '/var/www/entitleforge',

    [switch] $SkipBuild
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$website = Join-Path $root 'public'
$dist = Join-Path $website 'dist'

if (-not $SkipBuild) {
    # Follows package-lock.json. Not "npm ci": that deletes the packages first, which Windows refuses while a preview runs.
    & npm --prefix $website install --no-save --no-fund --no-audit
    if ($LASTEXITCODE -ne 0) {
        throw "Installing the website's packages failed with exit code $LASTEXITCODE. Nothing was sent."
    }
    & npm --prefix $website run build
    if ($LASTEXITCODE -ne 0) {
        throw "Building the website failed with exit code $LASTEXITCODE. Nothing was sent."
    }
}
if (-not (Test-Path -LiteralPath (Join-Path $dist 'index.html'))) {
    throw 'There is no website in public/dist. Run this again without -SkipBuild.'
}

# The server compares this with what arrives, so a broken transfer never replaces the site.
$count = @(Get-ChildItem -LiteralPath $dist -Recurse -File -Force).Count

Write-Host "Sending $count files to ${Server}:$Path"
$remote = 'd=$(mktemp -d) && trap "rm -rf $d" EXIT && tar -xzf - -C $d && sh $d/install-website.sh $d/dist ' + "$Path $count"
& tar -czf - -C $PSScriptRoot install-website.sh -C $website dist | & ssh $Server $remote
if ($LASTEXITCODE -ne 0) {
    throw "Deploying failed with exit code $LASTEXITCODE. See the message above."
}

Write-Host "OK  The website is on $Server, in $Path."
