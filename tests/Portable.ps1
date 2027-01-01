param([Parameter(Mandatory)][string]$Folder)
$ErrorActionPreference = 'Stop'
foreach ($file in @(
    'Evermore.ConfigManager.exe', 'Evermore.ConfigManager.dll', 'Evermore.ConfigManager.Core.dll',
    'Evermore.ConfigManager.Infrastructure.dll', 'Evermore.ConfigManager.runtimeconfig.json',
    'coreclr.dll', 'hostfxr.dll', 'Microsoft.UI.Xaml.dll', 'Microsoft.WindowsAppRuntime.dll',
    'App.xbf', 'MainWindow.xbf', 'Evermore.ConfigManager.pri',
    'Microsoft.UI.pri', 'Assets\Evermore.ico', 'Assets\Valley.png', 'Assets\Manrope.ttf',
    'Assets\OFL.txt', 'QUICKSTART.txt', 'Notices\Newtonsoft.Json-LICENSE.md',
    'Notices\WindowsAppSDK-NOTICE.txt', 'Notices\WebView2-LICENSE.txt', 'Notices\dotnet-LICENSE.txt'
)) {
    if (!(Test-Path -LiteralPath (Join-Path $Folder $file) -PathType Leaf)) { throw "Missing package file: $file" }
}
$version = ([xml](Get-Content "$PSScriptRoot\..\Directory.Build.props" -Raw)).Project.PropertyGroup.Version
& "$PSScriptRoot\ReleaseVersion.ps1" -Folder $Folder -Version $version
$config = Get-Content -Raw -LiteralPath (Join-Path $Folder 'Evermore.ConfigManager.runtimeconfig.json') | ConvertFrom-Json
if ($config.runtimeOptions.includedFrameworks.name -notcontains 'Microsoft.NETCore.App') {
    throw 'The published app does not include the .NET runtime.'
}
$private = Get-ChildItem -LiteralPath $Folder -File -Recurse -Force | Where-Object {
    $_.Name -in 'mods-folder.txt','appearance.txt','rules.json','export-exclusions.json','config.json' -or
        $_.Extension -in '.zip','.pdb','.user'
}
if ($private) { throw "Unexpected files in package: $($private.Name -join ', ')" }
Write-Host 'Portable package layout passed.'
