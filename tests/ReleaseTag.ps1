$ErrorActionPreference = 'Stop'
$check = "$PSScriptRoot/../.github/scripts/ReleaseTag.ps1"
$version = ([xml](Get-Content "$PSScriptRoot/../Directory.Build.props" -Raw)).Project.PropertyGroup.Version
& $check -Tag "v$version"
foreach ($tag in @("V$version", "v$version-rc.1", "v$version.0", "v9$version", "v$version/extra")) {
    try { & $check -Tag $tag }
    catch {
        if ($_.Exception.Message -like 'Expected release tag *') { continue }
        throw
    }
    throw "Accepted invalid tag $tag"
}
