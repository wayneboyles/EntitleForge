#Requires -Version 5.1
<#
.SYNOPSIS
    Tests the Windows installer by really installing it. Only for a spare Windows machine or a virtual one.

.DESCRIPTION
    Installs one version, updates it to another, removes it and installs it again. After each step it checks that the service
    runs and that the key ring still opens. The signing keys are encrypted with that key ring.

    It also checks that a data folder made by someone else is refused, and that an update that fails puts the old version back.

    Whether the key ring opens is shown by a sign-in cookie from before: the app can only read it with the same keys.

    Run it from an elevated PowerShell. It stops if EntitleForge, or its data, is already on the machine. Afterwards the test
    installation is still there.

.PARAMETER OldMsi
    The installer to start with.

.PARAMETER NewMsi
    An installer with a higher version.

.PARAMETER LogFolder
    Where the installer's logs go.

.EXAMPLE
    .\test-msi.ps1 -OldMsi old\entitleforge-windows-x64.msi -NewMsi new\entitleforge-windows-x64.msi
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $OldMsi,

    [Parameter(Mandatory)] [string] $NewMsi,

    [string] $LogFolder = (Join-Path $env:TEMP 'entitleforge-msi-test')
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$app = Join-Path $env:ProgramFiles 'EntitleForge'
$data = Join-Path $env:ProgramData 'EntitleForge'
$command = Join-Path $app 'bin\entitleforge.cmd'
$shortcuts = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\EntitleForge'
$settings = Join-Path $app 'appsettings.Production.json'
# A comment, which the app skips, so the test doesn't depend on which settings the file has.
$settingsMark = '// Changed by test-msi.ps1'
$address = 'http://localhost:7080'
$password = 'Test-Only-Password-1234'
$script:failed = 0

function Test-That {
    param([string] $What, [scriptblock] $Check)

    $detail = ''
    try { $ok = [bool] (& $Check) } catch { $ok = $false; $detail = ": $($_.Exception.Message)" }
    if ($ok) { Write-Host "  ok    $What" } else { Write-Host "  FAIL  $What$detail"; $script:failed++ }
}

function Invoke-Msi {
    param([string] $Action, [string] $Msi, [string] $Name, [int] $ExitCode = 0)

    Write-Host "$Name..."
    $log = Join-Path $LogFolder "$Name.log"
    $process = Start-Process msiexec.exe -ArgumentList "/$Action `"$Msi`" /qn /norestart /l*v `"$log`"" -Wait -PassThru
    Test-That "$Name ends with exit code $ExitCode ($($process.ExitCode))" { $process.ExitCode -eq $ExitCode }
}

function New-BrokenMsi {
    param([string] $Msi, [string] $Path)

    # Creating the service fails, because its account doesn't exist. By then the old version is already gone.
    Copy-Item -LiteralPath $Msi -Destination $Path
    $installer = New-Object -ComObject WindowsInstaller.Installer
    $invoke = { param($Object, $Method, $Arguments) $Object.GetType().InvokeMember($Method, 'InvokeMethod', $null, $Object, $Arguments) }
    $package = & $invoke $installer 'OpenDatabase' @($Path, 1)
    $view = & $invoke $package 'OpenView' @("UPDATE ``ServiceInstall`` SET ``StartName``='NT SERVICE\NoSuchService'")
    [void] (& $invoke $view 'Execute' $null)
    [void] (& $invoke $view 'Close' $null)
    [void] (& $invoke $package 'Commit' $null)
    foreach ($object in $view, $package, $installer) { [void] [Runtime.InteropServices.Marshal]::FinalReleaseComObject($object) }
}

function Get-InstalledVersion {
    Get-ItemProperty HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\* |
        Where-Object { $_.PSObject.Properties['DisplayName'] -and $_.DisplayName -eq 'EntitleForge' } |
        ForEach-Object { $_.DisplayVersion }
}

function Wait-Healthy {
    foreach ($attempt in 1..60) {
        try {
            if ((Invoke-WebRequest "$address/healthz" -UseBasicParsing).Content -eq 'Healthy') { return $true }
        }
        catch { Start-Sleep -Milliseconds 500 }
    }
    return $false
}

function Get-SignedInStatus {
    # 200 when the app can read the cookie. Otherwise it redirects to the sign-in page: 302.
    $request = [Net.HttpWebRequest]::Create("$address/dashboard")
    $request.AllowAutoRedirect = $false
    $request.CookieContainer = $script:session.Cookies
    $response = $request.GetResponse()
    try { return [int] $response.StatusCode } finally { $response.Close() }
}

function Test-Running {
    Test-That 'the app answers' { Wait-Healthy }
    Test-That 'the service runs as NT SERVICE\EntitleForge' {
        $service = Get-CimInstance Win32_Service -Filter "Name='EntitleForge'"
        $service.State -eq 'Running' -and $service.StartName -eq 'NT SERVICE\EntitleForge' -and $service.StartMode -eq 'Auto'
    }
}

function Test-Kept {
    Test-That 'the key ring still opens (the old cookie works)' { (Get-SignedInStatus) -eq 200 }
    Test-That 'no new key was made' { @(Get-ChildItem (Join-Path $data 'dp-keys')).Count -eq 1 }
    Test-That 'changed settings are kept' { [IO.File]::ReadAllText($settings).StartsWith($settingsMark) }
}

$principal = [Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'Run this from an elevated PowerShell (Run as administrator).'
}
if ((Get-Service EntitleForge -ErrorAction SilentlyContinue) -or (Test-Path $app) -or (Test-Path $data)) {
    throw 'EntitleForge or its data is already on this machine. Use a clean one: this test would change it.'
}
$OldMsi = (Resolve-Path $OldMsi).ProviderPath
$NewMsi = (Resolve-Path $NewMsi).ProviderPath
$LogFolder = (New-Item -ItemType Directory -Path $LogFolder -Force).FullName

# Any user can make this folder before EntitleForge is installed.
New-Item -ItemType Directory -Path $data | Out-Null
& icacls.exe $data /setowner '*S-1-5-32-545' | Out-Null
Invoke-Msi i $OldMsi 'install-planted-folder' -ExitCode 1603
Test-That 'nothing was installed' { -not (Get-Service EntitleForge -ErrorAction SilentlyContinue) -and -not (Get-InstalledVersion) }
Test-That 'the event log says why' {
    # Not by asking for the provider: undoing the install also undid its registration.
    Get-WinEvent -LogName Application -MaxEvents 100 |
        Where-Object { $_.ProviderName -eq 'EntitleForge' -and ($_.Properties.Value -join ' ') -like "*$data*belongs to*" }
}
Remove-Item -LiteralPath $data

Invoke-Msi i $OldMsi 'install'
Test-Running
Test-That 'the event log shows the app started' {
    Get-WinEvent -FilterHashtable @{ LogName = 'Application'; ProviderName = 'EntitleForge' } | Where-Object { $_.Message -like '*Now listening on*' }
}
Test-That 'only SYSTEM, Administrators and the service can open the data' {
    $sids = (Get-Acl $data).GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier]) | ForEach-Object { $_.IdentityReference.Value }
    $service = ([Security.Principal.NTAccount] 'NT SERVICE\EntitleForge').Translate([Security.Principal.SecurityIdentifier]).Value
    -not (Compare-Object ($sids | Sort-Object -Unique) ('S-1-5-18', 'S-1-5-32-544', $service | Sort-Object))
}
Test-That 'other users cannot read the settings' {
    -not ((Get-Acl $settings).GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier]) |
        Where-Object { $_.IdentityReference.Value -in 'S-1-5-32-545', 'S-1-5-11', 'S-1-1-0' })
}
Test-That 'there is a setup code' { (Get-Content (Join-Path $data 'entitleforge-setup.txt')) -match '^[A-Z0-9-]{16,}$' }
Test-That 'the entitleforge command shows it' {
    $code = (Get-Content (Join-Path $data 'entitleforge-setup.txt') -Raw).Trim()
    (& $command setup-code | Out-String).Contains($code)
}
Test-That 'the command is on the PATH' { [Environment]::GetEnvironmentVariable('PATH', 'Machine') -like "*$app\bin*" }
Test-That 'the Start menu has both shortcuts' { @(Get-ChildItem $shortcuts).Count -eq 2 }
Test-That 'an Administrator can be made on the command line' {
    # From a file: Windows PowerShell can put a byte order mark before piped text, which would change the first password.
    $answers = Join-Path $LogFolder 'answers.txt'
    [IO.File]::WriteAllText($answers, "$password`r`n$password`r`n")
    $process = Start-Process $command -ArgumentList 'reset-admin tester' -Wait -PassThru -NoNewWindow `
        -RedirectStandardInput $answers -RedirectStandardOutput (Join-Path $LogFolder 'reset-admin.log')
    $process.ExitCode -eq 0
}

$page = Invoke-WebRequest "$address/Account/Login" -UseBasicParsing -SessionVariable session
$form = @{ 'Input.UserName' = 'tester'; 'Input.Password' = $password }
$page.InputFields | Where-Object { $_.PSObject.Properties['type'] -and $_.type -eq 'hidden' } | ForEach-Object { $form[$_.name] = $_.value }
Invoke-WebRequest "$address/Account/Login" -Method Post -Body $form -WebSession $session -UseBasicParsing | Out-Null
$script:session = $session
Test-That 'signing in works' { (Get-SignedInStatus) -eq 200 }
[IO.File]::WriteAllText($settings, "$settingsMark`r`n" + [IO.File]::ReadAllText($settings))

$oldVersion = Get-InstalledVersion
$brokenMsi = Join-Path $LogFolder 'broken.msi'
New-BrokenMsi -Msi $NewMsi -Path $brokenMsi
Invoke-Msi i $brokenMsi 'failed-update' -ExitCode 1603
Test-Running
Test-Kept
Test-That 'the old version is back' { (Get-InstalledVersion) -eq $oldVersion }

Invoke-Msi i $NewMsi 'update'
Test-Running
Test-Kept
Test-That 'only the new version is installed' { @(Get-InstalledVersion).Count -eq 1 -and (Get-InstalledVersion) -ne $oldVersion }

Invoke-Msi x $NewMsi 'remove'
Test-That 'the service is gone' { -not (Get-Service EntitleForge -ErrorAction SilentlyContinue) }
Test-That 'the shortcuts and the PATH entry are gone' {
    -not (Test-Path $shortcuts) -and [Environment]::GetEnvironmentVariable('PATH', 'Machine') -notlike "*$app*"
}
Test-That 'the data is kept' { Test-Path (Join-Path $data 'licenses.db') }
Test-That 'only the settings are left of the app' { (@(Get-ChildItem $app).Name -join ',') -eq 'appsettings.Production.json' }

Invoke-Msi i $NewMsi 'reinstall'
Test-Running
Test-Kept

Write-Host ''
if ($script:failed) {
    throw "$($script:failed) checks failed. The installer's logs are in $LogFolder."
}
Write-Host 'Everything passed.'
