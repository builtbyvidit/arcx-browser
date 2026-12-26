<#
.SYNOPSIS
    Checks whether a hostname is in the Windows DNS cache, without looking it up.
.EXAMPLE
    .\Check-DnsCache.ps1 -Hostname test.example.org
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $Hostname
)

$ErrorActionPreference = 'Stop'
$trimmed = $Hostname.Trim().TrimEnd('.')
$name = [Globalization.IdnMapping]::new().GetAscii($trimmed).ToLowerInvariant()
if ([Uri]::CheckHostName($name) -ne [UriHostNameType]::Dns -or !$name.Contains('.')) {
    throw 'Enter a domain name such as test.example.org.'
}

$entries = @(Get-DnsClientCache -ErrorAction Stop | Where-Object {
    $entry = ([string]$_.Entry).TrimEnd('.').ToLowerInvariant()
    $entry -eq $name -or $entry.EndsWith(".$name", [StringComparison]::Ordinal)
})

if ($entries.Count) {
    $entries | Select-Object Entry, Type, Status
    Write-Warning 'The Windows DNS cache has a matching entry. Any app on this PC could have caused it.'
    exit 1
}

Write-Output "No entry for $name in the Windows DNS cache right now."
