param([Parameter(Mandatory)][string]$Tag)
$ErrorActionPreference = 'Stop'
$version = ([xml](Get-Content "$PSScriptRoot/../../Directory.Build.props" -Raw)).Project.PropertyGroup.Version
if ($version -notmatch '^[0-9]+\.[0-9]+\.[0-9]+$' -or $Tag -cne "v$version") {
    throw "Expected release tag v$version (vMAJOR.MINOR.PATCH), got $Tag."
}
