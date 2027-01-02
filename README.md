# Evermore Config Manager

Manage Stardew Valley mod settings on Windows. Edit a single config, compare
two collection revisions or prepare a bundle without changing your own setup.
Evermore works with any Stardew Valley Mods folder.

![Home with the detected folder, scan counts and quick actions](docs/images/home.png)

[Installation](#installation) · [Edit](#browse-and-edit) · [Compare](#compare-configurations) · [Update a collection](#update-a-collection) · [Recovery](#restore-and-recovery) · [CLI](#command-line-tools-advanced) · [Development](#development)

## Features

- Browse configs by name, relative path or UniqueID.
- Edit individual settings or the original JSON with a verified backup.
- Compare ZIPs or check a ZIP against installed mods and save a Markdown changelog.
- Review potential private values and export selected configs with exclusions.
- Reuse a previous release as a reference and correct outgoing settings independently.

## Installation

Use the portable **Windows x64** ZIP. The package includes the runtimes.
You do not need a .NET SDK, account, companion mod or Evermore Collection.

1. Extract the whole ZIP into a writable folder outside Stardew Valley's Mods
   directory. Keep the executable, libraries and assets together.
2. Run `Evermore.ConfigManager.exe`. Check **Home** for the active folder.
3. Open **Settings → Choose Mods folder** for a custom deployment or **Use Steam**
   to return to automatic detection. An existing manual folder takes priority.
4. Before editing, close Stardew Valley and SMAPI and create a **Private backup**
   under **Backups**. Store it outside the app directory.

To update, close the app and extract the new package into a fresh folder.
Keep the old copy until you have verified the new one. The portable package
includes a [quick start guide](QUICKSTART.txt).

## Browse and edit

Choose **Refresh** on Home after changing files externally. Select a mod in
**Configs**. **Edit settings** opens a visual editor with undo for pending
changes. **Edit original JSON** lets you work directly with the document.
**Preview original JSON** and both editors can reveal private values.

![Configs showing a synthetic privacy finding and editing actions](docs/images/configs.png)

**Save config** validates a single JSON object with unique keys (16 MB maximum),
backs up the original, writes UTF-8 and rescans. It cannot verify mod-specific
constraints. **Discard** closes the draft without writing. If the file changed
externally, preserve any edits you want before discarding and rescanning.
Standard JSON can be reformatted. Relaxed JSON retains its original layout.
Highlighting is limited to 150,000 displayed characters.

## Compare configurations

### Review installed mods and export your selection

1. Open **Configs** to inspect settings and resolve privacy findings.
2. In **Compare**, choose **ZIP vs active mods** and select the previous
   bundle. Filter by **Changed** or **New**, inspect the differences and
   check the mods you want to distribute. Use **Save changelog** if you
   want a Markdown report of the checked changes.
3. Go directly to **Distribution → Export bundle**. The same active mods
   are checked, including any hidden by search. Adjust the selection if
   needed and choose **Export bundle ZIP**. Changes to these checkboxes
   also appear in Compare.

Choosing a ZIP in Compare does not set an Export reference. This workflow
saves only the ZIP unless you already applied **Select from ZIP** in Export.
If an old Export reference is still active, use **Clear ZIP** in Export
before selecting mods in Compare because clearing also unchecks active mods.

### Comparison modes

Choose **ZIP vs active mods** to rescan the active folder and compare eligible
export data with a previous ZIP. This mode only lists active configurations.

Choose **ZIP vs ZIP** to compare a previous archive with a current archive
without a Mods installation. Select the previous ZIP first. Files are matched
by relative config path, ignoring case. A renamed path appears as Removed and New.
Archive selections are independent of the active export selection.

Combine status filters such as Changed and New with search. Clear filters to
show all rows. Select visible and Clear visible leave hidden selections intact.
Use **Clear ZIP** in either comparison mode to return to active mods without
rescanning. This clears the comparison, search, status filters and all active
mod checkboxes, including hidden selections shared with Export.

**Save changelog** includes checked rows (even hidden ones), omitting unchanged
configs. Removed configs are available in ZIP vs ZIP. Use **Open file** or
**Open folder** after saving a changelog, backup or bundle.

For all three actions, leave **File name (optional)** blank for a timestamped
name or enter a custom name such as `Release v1.2`. Check the **Save as**
preview, then click **Choose destination** to select a folder. Evermore adds
`.md` for changelogs or `.zip` for archives if missing. It never replaces an
existing file.

Both sides mask flagged properties, including values approved for export. Changes between masked
values can disappear. Other values are visible, so inspect before sharing.
Recompare after rescanning, changing folders or reviewing keys.

![Compare with previous and current setting values](docs/images/compare.png)

## Back up or share configs

| Action | What the ZIP contains |
| --- | --- |
| **Backups → Private backup** | Original bytes of all valid scanned configs, including duplicates and private values. Filters and checkboxes have no effect. Keep it private. |
| **Distribution → Export bundle → Export bundle ZIP** | Checked eligible configs with exclusions and any export corrections applied. JSON is formatted as UTF-8 without comments. Explicitly included private values remain visible. |

Resolve [privacy findings](#privacy-and-safety) first. Select a row to inspect
its preview and check its box to include it. **Select visible** and **Clear
visible** affect eligible matches only. Check the hidden selection count.
A rescan retains eligible selections by relative path within the same folder.

Default ZIP names start with `Evermore-Private` or `Evermore-Configs`.
Evermore keeps the original relative paths, checks the source configs and manifests
against the scan before publishing the ZIP, and refuses to overwrite an
existing file. If inputs change, rescan and review the selection again.
Test bundles in a separate profile because missing keys may revert to defaults.

## Update a collection

For example, start revision 7 with the configs you distributed in revision 6.

1. Choose **Distribution → Export bundle → Select from ZIP** and open the
   revision 6 bundle. **Replace** selects all eligible matches, including
   hidden ones. **Add** keeps existing selections. Inspect missing and blocked
   paths. Matching ignores case and uses relative paths. Check renamed and new
   mods manually.
2. Choose **Review changes**. Search or filter the selected changes.
   **Previous ZIP** shows the reference, **Current** shows sanitized local
   settings and **Export** shows what the bundle will contain.
3. Choose **Use previous** for a compatible scalar or **Exclude new setting**
   to omit a new scalar. Removed keys stay removed. **Reset decisions** clears
   this mod's corrections. These actions leave your local files untouched.
4. Choose **Approve & next** or confirm **Approve remaining** for all pending
   selections, including hidden ones. **Done** or Escape retains decisions for
   this session. Changing references clears corrections. Recheck changed files
   after rescanning.
5. Choose **Export bundle ZIP**. Check both names in the preview and choose
   a folder. For example, saving `Revision 7.zip` also writes
   `Revision 7-changelog.md` beside it. Review both files before sharing.

Only an active **Select from ZIP** reference triggers the automatic report.
It compares the complete reference with the final exported settings after
corrections, exclusions and masking. A reference config left out of the new
ZIP appears as removed, even if it is still installed. An unchanged bundle
gets a zero-change summary. If either name is taken, choose another name or
folder. If comparison or Markdown writing fails after the ZIP is saved,
Evermore keeps the ZIP and reports the missing changelog.

In Export, **Clear ZIP** removes the reference, approvals and export-only
corrections. It resets search and the ZIP filter and unchecks all active mods,
including hidden rows. Saved files and local settings stay unchanged.

![Review changes with a corrected export value and unchanged local settings](docs/images/review-changes.png)

Review is required by default for selected changes, new configs and unreadable
reference entries. Approval of an unreadable reference accepts current settings.
Turning off **Require review before export** does not override privacy blocks.

## Privacy and safety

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
fingerprints and actions to `%LOCALAPPDATA%\Evermore\rules.json`.
Session only clears saved decisions for those keys and keeps the new choices
until exit.
A changed value requires another decision if still flagged.
**Settings > Manage review decisions** lists session and remembered decisions.
Entries outside the current scan show a fingerprint prefix. Reset one or reset
all across all Mods folders after confirmation. Reset leaves custom rules intact.

The scan permits up to 10,000 configs, 16,000,000 bytes per file and
128,000,000 bytes across manifests and configs combined. These limits apply
to the desktop scanner independently of the ZIP verification limits.

Settings shows built-in checks and the current scan results by mod and property path.
Pending findings block export of that config. Include shares the value, while
Exclude omits the whole property. Custom matches remain hidden on both sides
of comparisons. Reviews leave original files and private backups intact.

Enter one key name or string fragment per line. Entries are trimmed. Keys match
exactly and strings match anywhere, both ignoring case. A matching string in
an array flags the array property. Review custom matches individually. Choose **Save rules and rescan** to apply changes. Rules are stored as
plain text in `%LOCALAPPDATA%\Evermore\export-exclusions.json`. Use key names
for secrets. Never paste credentials into the rules list.

Scanning, comparing, backing up and exporting remain available during play.
Close Stardew Valley and SMAPI before editing or restoring. Pause mod deployment.

## Restore and recovery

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

## Local storage

Settings live under `%LOCALAPPDATA%\Evermore`. The folder contains
`mods-folder.txt`, `appearance.txt`, `rules.json`, `export-exclusions.json`
and the **Backups** directory for automatic edit backups. Use **Backups →
Restore ZIP** to recover an edit. On desktop startup the app moves settings
and backups from the previous versioned folder. It preserves displaced root
preferences as uniquely named `.bak` files. Keep this directory private.

## Command-line tools (advanced)

Open PowerShell in the extracted portable app folder. No SDK or source
checkout is needed. Pipe output to `Out-Host` so PowerShell waits for the
desktop executable to finish before you check `$LASTEXITCODE`.

```powershell
.\Evermore.ConfigManager.exe --help | Out-Host
.\Evermore.ConfigManager.exe --detect | Out-Host
```

`--help` prints the available commands and exits. `--detect` prints the
detected Steam Mods path, active Mods path and discovered config count.
An empty path means no match.

Use **Compare** in the desktop app to inspect setting values and save a
changelog. Use `--audit` for a Markdown report of file paths, statuses and
changed JSON pointers without raw setting values. Replace the sample paths
below with your own and choose a new report filename for each run.

### Check installed mods against a bundle

```powershell
.\Evermore.ConfigManager.exe --audit current.zip "D:\Games\Stardew Valley\Mods" live.md | Out-Host
.\Evermore.ConfigManager.exe --audit current.zip "D:\Games\Stardew Valley\Mods" history.md previous.zip | Out-Host
```

Live audit uses the explicit directory.
It stops at each manifest, skips dot folders, SMAPI directories and linked
directories, and reads linked config files. No game files are changed.
Missing paths may belong to optional mods. Unmanaged means absent from the
current ZIP. A legacy candidate also appeared in the previous ZIP and
may have been regenerated. Never delete a file based on that label alone.

### Compare two bundles

```powershell
.\Evermore.ConfigManager.exe --audit before.zip after.zip report.md | Out-Host
$LASTEXITCODE
```

Each ZIP should contain paths such as `ModFolder/config.json`. Both archives
are read in place. For either audit mode, exit code 0
means the report was created, even when differences exist. Code 1 means
the audit failed and code 2 indicates incorrect audit arguments.
The report lists paths, statuses and changed JSON pointers. Inspect
paths and key names before sharing. Invalid JSON is reported per file.
Duplicate paths, unsafe config paths and exceeded limits abort the audit.
Each input allows 10,000 configs, 16,000,000 bytes per config and
128,000,000 bytes total.

## Development

### Build from source

Use a Windows x64 machine with the .NET 10 SDK specified in [global.json](global.json) and access to NuGet.org
for the first restore. Run these commands from the repository root.

```powershell
dotnet restore Evermore.ConfigManager.slnx
dotnet build Evermore.ConfigManager.slnx --no-restore
dotnet run --project src/Desktop --no-build
```

### Test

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

### Publish a portable build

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

Use a three-part release version. The build generates the application
manifest and versioned quick start guide. Publishing verifies both against
the executable and creates local artifacts only.

### Prepare a GitHub release

The [CI workflow](.github/workflows/ci-cd.yml) tests pull requests, pushes to
`main`, manual runs and pushes of `v*` tags. Use **Run workflow** on `main`
to try the portable build without creating a release. Download the
`evermore-win-x64` artifact within five days.

1. Check new Git author names with `python .github/scripts/ReleaseAuthors.py --strict`
   (Python 3.11+ and full Git history). Add each exact signature and verified
   GitHub username without the leading `@` to `[changelog].authors` in
   [cog.toml](cog.toml). For bots or contributors without GitHub accounts,
   list the exact name on its own line in [plain-authors.txt](.cog/plain-authors.txt).
   CI warns on pull requests and main, and blocks tagged builds for missing names.
   The check covers non-merge commits since the latest reachable stable version
   tag, or all non-merge commits for the first release.
2. Set the three-part version in [Directory.Build.props](Directory.Build.props)
   and merge the change into `main`. Wait for CI to pass.
3. Tag the tested commit with the exact version prefixed by lowercase `v`.
   For example, for version 1.0.0 run `git tag -a v1.0.0 -m "v1.0.0"`
   on that commit, then `git push origin v1.0.0`.
4. Review the draft GitHub Release, including the Cocogitto notes, ZIP and
   SHA-256 file. Follow the [portable checks](tests/README.md#portable-package)
   and verify startup on a clean Windows x64 machine before publishing manually.

CI restores NuGet packages in locked mode. After changing dependencies, run
`dotnet restore Evermore.ConfigManager.slnx --force-evaluate` and commit
the updated lock files with the project changes.

### Contribute

Read [AGENTS.md](AGENTS.md), [Product, UI and UX](docs/product-ui-ux.md)
and [Architecture](docs/architecture.md). Include a focused regression test
for behavioral changes. Use disposable data for tests and screenshots.
All four screenshots above use synthetic mods.

## Credits and support

Created by [Latipun](https://latipun.dev/) for the
[Evermore Collection](https://www.nexusmods.com/games/stardewvalley/collections/rs5pvt).
Check the [Nexus Mods profile](https://www.nexusmods.com/profile/Latipun)
for updates and contact. Include the version and steps to reproduce when
reporting issues. Remove personal paths, credentials and private configs.
