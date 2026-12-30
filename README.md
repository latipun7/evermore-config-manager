# Evermore Config Manager 2.0

This early WinUI 3 rewrite targets Windows x64 and .NET 10. The desktop
shell selects a file and displays its name and path. It does not parse,
modify, or migrate settings from version 1.5.1.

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

## Test the view model

Run the following without launching WinUI or restoring desktop dependencies.

```powershell
dotnet run --project tests/Smoke -c Release
```

This checks the initial state, file selection, and duplicate notifications.
