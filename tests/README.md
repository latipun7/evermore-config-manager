# Regression guide

Run commands from the repository root. Use disposable data for file workflows.
A normal build requires the dependencies described in the root README.

## Test-first workflow

1. Reproduce a bug or specify a new behavior with a focused test. Run it and
   check the failure message. Fix setup errors before changing production code.
2. Implement the behavior. Run the same test and verify it passes.
3. Refactor and run the suites below. Retain regression cases alongside the feature.
   For UI behavior, pair a test of the underlying logic with an observable UI
   assertion where possible. Record the remaining manual checks.

## Commands

```powershell
dotnet run --project tests/Smoke
dotnet build Evermore.ConfigManager.slnx --no-restore
dotnet run --project tests/Smoke --no-build -- --desktop src/Desktop/bin/Debug/net10.0-windows10.0.22621.0/win-x64/Evermore.ConfigManager.exe
.\tests\DesktopNavigation.ps1
```

The last command requires an interactive Windows session. It starts a separate
window, allows the normal read-only startup scan, checks navigation and closes
only that window. Pass `-KeepOpen` to review the build or `-Executable` for a
different output path. Close the game before running restore and save tests
because the live process guard applies even to disposable files.

For the export review popup, run the Debug build with `--test-review` on
an interactive desktop. It skips Mods discovery and uses two in-memory mods
to check popup width, correction, approval, navigation, reopening and
Clear ZIP in Export and both Compare modes.

For accent changes, run the Debug-only WinUI test on an interactive desktop
with Windows high contrast off. It opens a temporary window, skips Mods
discovery and does not persist appearance changes.

```powershell
& .\src\Desktop\bin\Debug\net10.0-windows10.0.22621.0\win-x64\Evermore.ConfigManager.exe --test-accent | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Desktop accent regression" }
```

The test reads template brushes in Light and Dark while switching Evermore →
Windows → Evermore. It checks normal, hover and pressed states for page and
dialog accent buttons, neutral Discard, an About link and a checked radio.

## Coverage

| Suite | Regression checks |
| --- | --- |
| Smoke/CharacterTests.cs | Printable and escaped text, all ASCII characters, Unicode, keys, editor formatting, actual file writes, ZIP export, audit and both changelog sources |
| Smoke/AuditTests.cs | ZIP and live discovery, unsafe inputs, report privacy, optional desktop CLI help and audits |
| Smoke/PrivacyTests.cs | Custom key and substring detection, partial review, persistence, reset, ZIP contents, masked comparisons and legacy decisions |
| Smoke/ArchiveTests.cs | Selection, combined filters, hidden choices, stale inputs, public and private archives |
| Smoke/RestoreTests.cs | Comparison statuses, masking, backup verification, interrupted writes, recovery, links and edit validation |
| Smoke/Program.cs | File selection, nested drafts, numeric validation and undo |
| DesktopNavigation.ps1 | Home, Configs, Compare, Distribution, Export, Backups, Settings and About controls and page boundaries |

Character tests compare parsed JSON keys and values as well as readable output.
A JSON string containing a quote, a backslash or a control character still
requires JSON escaping. Literal backslash-u text must survive without a second
decode. Markdown code spans must preserve punctuation without creating new rows
or columns. Avoid blanket replacements of escape sequences.

The navigation test does not type into live editors, launch external files,
change preferences, or save real configs. Test native control input, visual
highlighting, theme changes, scaling, file pickers and process-state transitions
separately in a disposable workspace. See the [UX checks](../docs/product-ui-ux.md).

## Release version

To check version propagation independently of the current release, run a
temporary Debug build, then rebuild normally before navigation tests.

```powershell
dotnet build src/Desktop --no-restore -p:Version=1.2.3
.\tests\ReleaseVersion.ps1 -Folder src/Desktop/bin/Debug/net10.0-windows10.0.22621.0/win-x64 -Version 1.2.3
dotnet build Evermore.ConfigManager.slnx --no-restore
```

The check reads executable product metadata, embedded application identity
and the generated guide. Portable verification repeats it for the release.

## Portable package

Run `python tests/ReleaseAuthors.py` with Python 3.11+ and Git to check author
warnings, release failures, exceptions and tag ranges in a temporary repository.
With Cocogitto 7 on PATH, add `--render` to verify mentions, scope grouping,
unscoped entries and the Renovate app link. Release notes omit `docs`, `build`
and `ci` commits even when they have a scope.

Run `./tests/ReleaseTag.ps1` to check that only the exact release tag matches
the project version. The CI packaging job runs [Publish.ps1](../Publish.ps1)
with `RestoreLockedMode=true`, verifies the checksum and filename, then checks
the extracted package and runs the desktop CLI suite. Interactive navigation
and clean Windows startup remain manual checks before publishing the draft.

Run `.\Publish.ps1` from the root. Extract the new ZIP to a fresh folder and
set `$folder` to that directory. Verify the extracted files, including the XBF
and application PRI resources required to open the WinUI window.

```powershell
.\tests\Portable.ps1 -Folder $folder
$app = Join-Path $folder 'Evermore.ConfigManager.exe'
dotnet run --project tests/Smoke -- --desktop $app
.\tests\DesktopNavigation.ps1 -Executable $app
```

The CLI can pass even if XAML resources are missing. Run both executable tests.
