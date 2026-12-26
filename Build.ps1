<#
.SYNOPSIS
    Builds the arcX Browser package for Windows (arcx.live).

.DESCRIPTION
    Compiles the arcX launcher, bundles the BetterTab new tab page and, when a Tor Browser
    portable installer is given, verifies it against the Tor Project's pinned signing key and
    bundles it as the Max Privacy engine. Without -Installer the package still works for the
    Daily, Lite and Power modes (they use the Brave installed on the PC).

.EXAMPLE
    .\Build.ps1
    .\Build.ps1 -Installer .\downloads\tor-browser-windows-x86_64-portable-16.0.4.exe -SigningKey .\downloads\tor-browser-signing-key.asc
#>
[CmdletBinding()]
param(
    [string] $Installer,
    [string] $SigningKey,
    [string] $SevenZip = "$env:ProgramFiles\7-Zip\7z.exe",
    [string] $OutputDirectory = (Join-Path $PSScriptRoot 'dist')
)

$ErrorActionPreference = 'Stop'
$fingerprint = 'EF6E286DDA85EA2A4BA7DE684E2C6E8793298290'   # Tor Browser Developers (signing key)
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$archiver = (Resolve-Path -LiteralPath $SevenZip).Path
$source = (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter *.cs).FullName
$betterTab = Join-Path $PSScriptRoot 'extensions\bettertab'
if ($Installer -and !$SigningKey) { throw 'Pass -SigningKey with -Installer so the Tor package can be verified.' }

function Invoke-Compiler([string] $Output, [string] $Icon) {
    $arguments = @('/nologo', '/warnaserror', '/target:winexe', '/optimize+', "/out:$Output",
        '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Web.Extensions.dll')
    if ($Icon) { $arguments += "/win32icon:$Icon" }
    & $compiler @arguments @source
    if ($LASTEXITCODE) { throw 'Could not compile the arcX launcher.' }
}

function Test-TorInstaller([string] $Path, [string] $Key, [string] $WorkDirectory) {
    # GnuPG reports progress on stderr; success is judged by exit codes and VALIDSIG below.
    $ErrorActionPreference = 'Continue'
    $gpg = (Get-Command gpg.exe -CommandType Application).Source
    $gpgv = Join-Path (Split-Path -Parent $gpg) 'gpgv.exe'
    $cygpath = Join-Path (Split-Path -Parent $gpg) 'cygpath.exe'
    $convert = { param($p) if (Test-Path -LiteralPath $cygpath) { & $cygpath -u $p } else { $p } }

    $signature = (Resolve-Path -LiteralPath "$Path.asc").Path
    $keyHome = Join-Path $WorkDirectory 'gnupg'
    New-Item -ItemType Directory -Path $keyHome | Out-Null
    $gpgHome = & $convert $keyHome
    & $gpg --no-options --batch --homedir $gpgHome --import (& $convert $Key)
    if ($LASTEXITCODE) { throw 'Could not import the Tor Project signing key.' }
    $keyring = Join-Path $keyHome 'tor.gpg'
    & $gpg --no-options --batch --homedir $gpgHome --output (& $convert $keyring) --export $fingerprint
    if ($LASTEXITCODE -or !(Test-Path -LiteralPath $keyring) -or !(Get-Item -LiteralPath $keyring).Length) {
        throw 'The key file does not contain the pinned Tor Browser signing key.'
    }
    $status = & $gpgv --homedir $gpgHome --keyring (& $convert $keyring) --status-fd 1 (& $convert $signature) (& $convert $Path)
    if ($LASTEXITCODE -or !($status -match "^\[GNUPG:\] VALIDSIG .* $fingerprint$")) {
        throw 'Tor Browser signature verification failed.'
    }
}

$stage = Join-Path ([IO.Path]::GetTempPath()) ('arcx-build-' + [guid]::NewGuid().ToString('N').Substring(0, 12))
$package = Join-Path $stage 'arcX'
New-Item -ItemType Directory -Path $package | Out-Null

try {
    # 1. Launcher: compile once to draw the icon, then again with the icon embedded.
    $iconTool = Join-Path $stage 'icon-tool.exe'
    $icon = Join-Path $stage 'arcx.ico'
    Invoke-Compiler $iconTool $null
    $run = Start-Process -FilePath $iconTool -ArgumentList "--write-icon `"$icon`"" -Wait -PassThru
    if ($run.ExitCode -or !(Test-Path -LiteralPath $icon)) { throw 'Could not create the arcX icon.' }
    $launcher = Join-Path $package 'arcX.exe'
    Invoke-Compiler $launcher $icon

    # 2. BetterTab new tab page (Daily and Power modes). Only the extension itself ships.
    if (Test-Path -LiteralPath (Join-Path $betterTab 'manifest.json')) {
        $target = Join-Path $package 'extensions\bettertab'
        New-Item -ItemType Directory -Path $target | Out-Null
        Get-ChildItem -LiteralPath $betterTab -Force |
            Where-Object { $_.Name -notin '.git', '.gitignore' } |
            Copy-Item -Destination $target -Recurse
        Remove-Item -LiteralPath (Join-Path $target 'assets\screenshot.jpg') -ErrorAction SilentlyContinue
    } else {
        Write-Warning 'extensions\bettertab is missing; the package will use Brave''s own new tab page.'
    }

    # 3. Tor engine (Max Privacy), only from a signature-verified upstream installer.
    $flavor = 'NoTor'
    if ($Installer) {
        $installerPath = (Resolve-Path -LiteralPath $Installer).Path
        Test-TorInstaller $installerPath (Resolve-Path -LiteralPath $SigningKey).Path $stage
        & $archiver x -bd -bso0 "-o$(Join-Path $package 'engines\tor')" $installerPath 'Browser\*'
        if ($LASTEXITCODE) { throw 'Could not extract the verified Tor Browser payload.' }
        $check = Start-Process -FilePath $launcher -ArgumentList '--check-install' -Wait -PassThru
        if ($check.ExitCode) { throw 'The package is missing Tor Browser or tor.exe.' }
        $flavor = if ($installerPath -match 'i686') { 'x86' } else { 'x64' }
    }

    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README.md'), (Join-Path $PSScriptRoot 'Check-DnsCache.ps1') -Destination $package

    # 4. Zip and self-test the archive.
    $zip = Join-Path $stage "arcX-Windows-$flavor.zip"
    & $archiver a -tzip -bd -bso0 $zip $package
    if ($LASTEXITCODE) { throw 'Could not create the arcX archive.' }
    & $archiver t -bd -bso0 $zip
    if ($LASTEXITCODE) { throw 'The arcX archive failed its integrity check.' }

    $output = New-Item -ItemType Directory -Force -Path $OutputDirectory
    Copy-Item -LiteralPath $zip -Destination $output.FullName -Force
    Copy-Item -LiteralPath $icon -Destination $output.FullName -Force
    $result = Get-Item -LiteralPath (Join-Path $output.FullName (Split-Path -Leaf $zip))
    $hash = (Get-FileHash -LiteralPath $result.FullName -Algorithm SHA256).Hash
    Set-Content -LiteralPath "$($result.FullName).sha256" -Value "$hash  $($result.Name)" -Encoding ascii
    $result | Select-Object Name, Length, @{ n = 'SHA256'; e = { $hash } }
}
finally {
    # Remove only the uniquely named staging folder this run created.
    if ((Split-Path -Leaf $stage) -like 'arcx-build-*' -and (Test-Path -LiteralPath $stage)) {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}
