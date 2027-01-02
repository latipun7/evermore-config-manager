# Creates a local, unsigned Windows x64 ZIP. No upload or installation.
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $project = 'src/Desktop/Desktop.csproj'
    $version = ([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Version
    $name = "Evermore-Config-Manager-$version-win-x64"
    $dist = [IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'dist')).FullName
    $stem = Join-Path $dist $name
    if (Test-Path -LiteralPath "$stem.zip") {
        $stem += '-' + (Get-Date -Format 'yyyyMMdd-HHmmssfff')
    }
    $stage = Join-Path $PSScriptRoot ("src\Desktop\bin\Portable\" + [guid]::NewGuid().ToString('N'))
    # Desktop.csproj sets win-x64. Passing -r also changes the library lock files.
    dotnet publish $project -c Release --self-contained true -p:DebugType=None -p:DebugSymbols=false -o $stage
    if ($LASTEXITCODE -ne 0) { throw 'Release publish failed.' }
    $notices = New-Item -ItemType Directory -Path (Join-Path $stage 'Notices')
    $assets = Get-Content src/Desktop/obj/project.assets.json -Raw | ConvertFrom-Json
    $runtime = Get-Content (Join-Path $stage 'Evermore.ConfigManager.runtimeconfig.json') -Raw | ConvertFrom-Json
    $dotnet = ($runtime.runtimeOptions.includedFrameworks | Where-Object name -eq 'Microsoft.NETCore.App').version
    $packages = @{
        'Newtonsoft.Json' = @('LICENSE.md')
        'Microsoft.WindowsAppSDK' = @('LICENSE.txt', 'NOTICE.txt')
        'Microsoft.Web.WebView2' = @('LICENSE.txt', 'NOTICE.txt')
        'Microsoft.NETCore.App.Runtime.win-x64' = @('LICENSE.txt', 'THIRD-PARTY-NOTICES.txt')
    }
    foreach ($id in $packages.Keys) {
        $package = $assets.libraries.PSObject.Properties.Name | Where-Object { $_ -like "$id/*" } | Select-Object -First 1
        if ($id -eq 'Microsoft.NETCore.App.Runtime.win-x64') { $package = "$id/$dotnet" }
        if (!$package) { throw "No resolved dependency for $id" }
        $label = $id.Replace('Microsoft.', '').Replace('Web.WebView2','WebView2').Replace('NETCore.App.Runtime.win-x64','dotnet')
        foreach ($file in $packages[$id]) {
            $source = $assets.packageFolders.PSObject.Properties.Name | ForEach-Object {
                Join-Path $_ "$package/$file"
            } | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
            if (!$source) { throw "Missing $package/$file" }
            Copy-Item -LiteralPath $source -Destination (Join-Path $notices.FullName "$label-$file")
        }
    }
    & .\tests\Portable.ps1 -Folder $stage
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory($stage, "$stem.zip")
    $hash = (Get-FileHash -LiteralPath "$stem.zip" -Algorithm SHA256).Hash
    "$hash  $([IO.Path]::GetFileName("$stem.zip"))" | Set-Content -LiteralPath "$stem.zip.sha256" -Encoding Ascii
    Write-Host "ZIP: $stem.zip"
    Write-Host "SHA256: $hash"
}
finally { Pop-Location }
