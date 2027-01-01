param([Parameter(Mandatory)][string]$Folder, [Parameter(Mandatory)][string]$Version)
$ErrorActionPreference = 'Stop'
$exe = Get-Item -LiteralPath (Join-Path $Folder 'Evermore.ConfigManager.exe')
if ($exe.VersionInfo.ProductVersion -ne $Version) { throw 'Unexpected executable version.' }
$binary = [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($exe.FullName))
$identity = [regex]::Match($binary, '<assemblyIdentity[^>]*Evermore\.ConfigManager[^>]*>').Value
if (!$identity.Contains('version="' + $Version + '.0"')) { throw "Unexpected manifest identity: $identity" }
$header = Get-Content -LiteralPath (Join-Path $Folder 'QUICKSTART.txt') -TotalCount 1
if ($header -ne "Evermore Config Manager $Version | Windows x64") { throw "Unexpected guide version: $header" }
Write-Host "Release version $Version passed."
