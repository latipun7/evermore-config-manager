# Evermore Config Manager 2.0

This early WinUI 3 rewrite targets Windows x64 and .NET 10. The desktop
shell selects a file and displays its name and path. The command line
supports read-only ZIP comparison and live Mods verification. Restore
and privacy decision migration are still pending.

See the [2.0 architecture and implementation plan](docs/architecture.md)
and the [1.5.1 compatibility baseline](docs/legacy-1.5.1.md).

## Build and run

Use a Windows x64 machine with the .NET 10 SDK and access to NuGet.org
for the first restore. Run these commands from the repository root.

```powershell
dotnet restore Evermore.ConfigManager.slnx
dotnet build Evermore.ConfigManager.slnx --no-restore
dotnet run --project src/Desktop --no-build
```

The desktop app runs unpackaged and includes the Windows App SDK runtime.
Choose a local file and verify its name and full path. Open the picker
again and cancel. The previous selection should remain visible.

## Locate and verify Mods

At startup, the app checks Steam installation records, library folders
and the Stardew Valley manifest (413150). Use **Choose Mods folder** for
a custom deployment or **Use Steam** to return to automatic discovery.
An existing manual selection wins. A missing selection falls back to Steam.
The app reads the legacy folder preference until a v2 choice exists.
Changes go only to `%LOCALAPPDATA%\Evermore\v2\mods-folder.txt`.

After a Debug build, run these examples from PowerShell. Replace the Mods
path and ZIP names with your own. Use a fresh report path each time.

```powershell
$app = 'src/Desktop/bin/Debug/net10.0-windows10.0.22621.0/win-x64/Evermore.ConfigManager.exe'
& $app --detect | Out-Host
dotnet run --project src/Desktop --no-build -- --audit current.zip "D:\Games\Stardew Valley\Mods" live.md
dotnet run --project src/Desktop --no-build -- --audit current.zip "D:\Games\Stardew Valley\Mods" history.md previous.zip
```

Detection prints the Steam path, active path and discovered config count.
An empty path means no match. Live audit uses the explicit directory.
It stops at each manifest, skips dot folders, SMAPI directories and linked
directories, and reads linked config files. No game files are changed.
Missing paths may belong to optional mods. Unmanaged means absent from the
current ZIP. A legacy candidate also appeared in the previous ZIP and
may have been regenerated. Never delete a file based on that label alone.

## Compare configuration ZIPs

From the repository root after a Debug build, run the following in PowerShell.

```powershell
dotnet run --project src/Desktop --no-build -- --audit before.zip after.zip report.md
$LASTEXITCODE
```

Use a fresh report name. Each ZIP should contain paths such as
`ModFolder/config.json`. Both archives are read in place. Exit code 0
means the report was created, even when differences exist. Code 1 means
the audit failed and code 2 indicates incorrect audit arguments.
The report lists paths, statuses and changed JSON pointers. Inspect
paths and key names before sharing. Invalid JSON is reported per file.
Duplicate paths, unsafe config paths and exceeded limits abort the audit.
Each input allows 10,000 configs, 16,000,000 bytes per config and
128,000,000 bytes total.

## Run regression tests

Run the following without launching WinUI or restoring desktop dependencies.

```powershell
dotnet run --project tests/Smoke -c Release
```

This checks file selection and ZIP audit behavior using temporary fixtures.
To include the desktop executable after a Debug build, run

```powershell
dotnet run --project tests/Smoke -- --desktop src/Desktop/bin/Debug/net10.0-windows10.0.22621.0/win-x64/Evermore.ConfigManager.exe
```
