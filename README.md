# Evermore Config Manager 2.0

This early WinUI 3 rewrite targets Windows x64 and .NET 10. The desktop
app opens on Home and scans the active Mods folder. The command line
supports read-only ZIP comparison and live Mods verification. The desktop
app scans configs, reviews privacy findings and creates private backups
and public bundles, compares settings and restores trusted ZIPs.

Read the [product and UX decisions](docs/product-ux.md) before planning or changing workflows. See the [2.0 architecture and implementation plan](docs/architecture.md)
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
Open Settings to configure the Mods folder, appearance and export privacy.

## Publish a portable Windows x64 build

Run `.\Publish.ps1` in PowerShell from the repository root with the .NET 10 SDK
installed. The script builds Release, includes the .NET and Windows App SDK
runtimes, copies third-party notices and QUICKSTART.txt, checks the layout,
then creates a ZIP and SHA-256 checksum in `dist\`. Existing ZIPs are kept.
Each build uses a fresh staging folder under `src\Desktop\bin\Portable`.
Set the release version in Directory.Build.props before publishing a new version.

Extract the ZIP into a fresh folder outside Mods. Launch
`Evermore.ConfigManager.exe` with the other files in place. Share the whole
ZIP and checksum. Never package your Mods folder, preferences or backups.
The script does not sign binaries, create an installer or upload releases.
Check the extracted build on a clean Windows x64 machine before public release.
See [the regression guide](tests/README.md) and [quick start](QUICKSTART.txt).

## Locate and verify Mods

At startup, the app checks Steam installation records, library folders
and the Stardew Valley manifest (413150). In Settings, use **Choose Mods folder** for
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

## Review configurations

Choose **Refresh** on Home to read manifests and configuration files from the
active folder. Search by name, relative path or UniqueID. **Preview original
JSON** shows unfiltered local data, including excluded values. Avoid screen
sharing while previewing. Review never edits deployed files.

| Status | Meaning |
| --- | --- |
| Invalid | Unreadable or invalid document, missing ID or internal SMAPI ID |
| Duplicate | Multiple entries share the same case-sensitive ID |
| Sensitive | A potential credential or webhook requires a decision |
| Review | Other findings include identifiers, paths and unfamiliar URLs |
| Reviewed | Every finding has a decision for the current value |
| Ready | No rule matched. Inspect the original before sharing. |

Select a finding in **Configs** to review it, change a decision, reset it to
Pending or edit the config. **Review keys** steps through all findings.
Sensitive and custom inclusions require a second confirmation. Cancel
discards all proposed decisions for the current config. Remember saves
fingerprints and actions to `%LOCALAPPDATA%\Evermore\v2\rules.json`.
Session only clears saved decisions for those keys and keeps the new choices
until exit. The app reads legacy rules until the first v2 rules file exists.
A changed value requires another decision if still flagged.
**Settings > Manage review decisions** lists session and remembered decisions.
Entries outside the current scan show a fingerprint prefix. Reset one or reset
all across all Mods folders after confirmation. Reset leaves custom rules intact.

The scan permits up to 10,000 configs, 16,000,000 bytes per file and
128,000,000 bytes across manifests and configs combined. These limits apply
to the desktop scanner independently of the ZIP verification limits.

## Save a private backup or export a bundle

Scan first. Select a row to inspect it and use its checkbox to include it
in a bundle. **Select visible** and **Clear visible** affect only eligible
rows matching the current search. Check the hidden selection count before
exporting. Rescanning keeps eligible selections by relative path within
the same Mods folder.

| Action | Contents |
| --- | --- |
| Private backup | Every valid scanned config in its original bytes, including duplicates, pending findings and excluded values. Checkboxes and filters have no effect. Keep the ZIP private. |
| Export bundle ZIP | Checked Ready and Reviewed configs only, formatted as UTF-8 JSON without comments or excluded properties. Explicitly included values remain visible. Inspect before sharing. |

Confirm the action and choose a destination folder. Evermore uses a
timestamped filename starting with `Evermore-Private` or `Evermore-Configs`.
It keeps the original relative paths, checks the source configs and manifests
against the scan before publishing the ZIP, and refuses to overwrite an
existing file. If inputs change, rescan and review the selection again.
Test bundles in a separate profile because missing keys may revert to defaults.

## Compare a baseline and save a changelog

Choose **ZIP vs active mods** to rescan the active folder and compare eligible
export data with a previous ZIP. This mode only lists active configurations.

Choose **ZIP vs ZIP** to compare a previous archive with a current archive
without a Mods installation. Select the previous ZIP first. Files are matched
by relative config path, ignoring case. A renamed path appears as Removed and New.
Archive selections are independent of the active export selection.

Combine status filters such as Changed and New with search. Clear filters to
show all rows. Select visible and Clear visible leave hidden selections intact.
**Save changelog** includes checked rows (even hidden ones), omitting unchanged
configs. Removed configs are available in ZIP vs ZIP. Use **Open file** or
**Open folder** after saving a changelog, backup or bundle.

Both sides mask flagged
properties, including values approved for export. Changes between masked
values can disappear. Other values are visible, so inspect before sharing.
Recompare after rescanning, changing folders or reviewing keys.

## Restore or recover a deployment

1. Close the game and pause deployment. Select the correct Mods folder.
   Choose **Restore ZIP** and open only a trusted configuration archive.
2. Review the target count, sample paths and backup location. Restore ignores
   checkboxes and privacy decisions. It replaces only existing valid matching
   configs with different bytes. It never creates missing mods. A malformed
   matching ZIP config aborts preparation.
3. On confirmation, Evermore writes a private `Evermore-before-*.zip` beside
   the input ZIP and verifies its contents against the scan before writing.
   Keep the backup and its `.progress.txt` journal private. Linked config
   files can change Vortex staging data. File symlinks require the detected
   Steam Mods folder and a final target named `config.json`. Linked mod
   directories are skipped.
4. **Stop after current file** stops between files. Completed changes remain
   in place. Check the journal's ordered plan and DONE lines. To undo the
   changes, select the verified backup in **Restore ZIP** after checking
   that no other edits have been made to the affected files.

Restore writes in place to preserve hard links. A crash or power loss during
a write can leave the current file incomplete. For a START without DONE,
inspect that path first. If the current JSON is unreadable, normal restore
skips it. Recover that specific file manually from the corresponding entry
in the verified backup, preserving any Vortex links. There is no automatic
rollback of the whole deployment.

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

This exercises discovery, privacy, selection, editing, character fidelity,
ZIP comparisons, backups, exports and recovery with temporary fixtures.
See the [regression guide](tests/README.md) for desktop navigation tests,
coverage and the test-first workflow.
To include the desktop executable after a Debug build, run

```powershell
dotnet run --project tests/Smoke -- --desktop src/Desktop/bin/Debug/net10.0-windows10.0.22621.0/win-x64/Evermore.ConfigManager.exe
```

## Edit a single configuration

In Configs, select a mod row and choose **Edit original JSON**. The editor
shows original private values, including fields excluded from exports.
Close Stardew Valley and SMAPI before editing. Save validates a single
JSON object with unique keys (16 MB maximum) and writes UTF-8. Validation
does not check mod-specific settings. Discard closes the draft without saving.

Each save verifies a private ZIP in %LOCALAPPDATA%\Evermore\v2\Backups
before writing, then rescans. Keep backups private. If the file changed
externally, copy any edits you need to keep before discarding and rescanning.
Use Backups > Restore ZIP with the corresponding backup to recover the original.

## Export privacy

Settings shows built-in checks and the current scan results by mod and property path.
Pending findings block export of that config. Include shares the value, while
Exclude omits the whole property. Custom matches remain hidden on both sides
of comparisons. Reviews leave original files and private backups intact.

Enter one key name or string fragment per line. Entries are trimmed. Keys match
exactly and strings match anywhere, both ignoring case. A matching string in
an array flags the array property. Existing rules now require review instead
of automatically excluding matches. Choose **Save rules and rescan** to apply changes. Rules are stored as
plain text in `%LOCALAPPDATA%\Evermore\v2\export-exclusions.json`. Use key names
for secrets. Never paste credentials into the rules list.

Preview and Edit show original private data. Standard JSON is indented for display.
Editing and saving can reformat the file. Relaxed JSON keeps its original formatting.
Highlighting is limited to 150,000 displayed characters.
