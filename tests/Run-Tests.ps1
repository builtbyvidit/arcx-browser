# Runs every arcX test. Needs Python 3 and Brave. Temporary site rules and browser registration are removed again.
$ErrorActionPreference = 'Stop'
$work = Join-Path ([IO.Path]::GetTempPath()) ('arcx-test-' + [guid]::NewGuid().ToString('N').Substring(0, 12))
New-Item -ItemType Directory -Path $work | Out-Null
try {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $source = (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot '..\src') -Filter *.cs).FullName
    $references = '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Web.Extensions.dll'
    & $compiler /nologo /target:winexe "/out:$work\arcX.exe" @references @source
    & $compiler /nologo /main:T "/out:$work\LinksTest.exe" @references @source (Join-Path $PSScriptRoot 'LinksTest.cs')
    if ($LASTEXITCODE) { throw 'Could not compile the tests.' }
    & "$work\LinksTest.exe"
    if ($LASTEXITCODE) { throw 'Link tests failed.' }
    $env:PYTHONIOENCODING = 'utf-8'
    python (Join-Path $PSScriptRoot 'agent_test.py') "$work\arcX.exe" "$work\agent.jpg"
    if ($LASTEXITCODE) { throw 'AI browser tests failed.' }
}
finally { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
