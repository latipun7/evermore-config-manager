# Evermore Config Manager architecture

This guide describes the Windows desktop app and its read-only CLI. See
[Product, UI and UX](product-ui-ux.md) for design decisions and planned work.
Start with [the user guide](../README.md) for installation and workflows.

## Projects and dependencies

Arrows represent project references.

```text
Desktop ──────────► Infrastructure ───► Core
    └────────────────────────────────► Core
Smoke ────────────► Infrastructure
    └─────────────► Core
```

| Project | Responsibilities |
| --- | --- |
| [Desktop](../src/Desktop) | .NET 10 Windows x64, WinUI 3, application startup, registry access, pickers, dialogs, view state and CLI routing |
| [Infrastructure](../src/Infrastructure) | Discovery, filesystem traversal, scan limits, persistence, ZIP streams, game checks, archive writes and recovery |
| [Core](../src/Core) | Platform-independent .NET 10 models, JSON parsing, drafts, privacy classification, selection, review, comparison and Markdown |
| [Smoke](../tests/Smoke) | Console test runner, disposable fixtures and optional desktop process checks |

Core uses Newtonsoft.Json for config documents. Infrastructure implements
`ISnapshotSource` for ZIPs and live folders. Desktop coordinates operations in
the partial `MainWindow` class. Smoke can launch a built executable without a
project reference to WinUI.

## Application lifecycle

[App.xaml.cs](../src/Desktop/App.xaml.cs) handles CLI arguments before opening
a window. `--help` prints usage to standard output without scanning for mods.
`--detect` prints detected and active Mods paths and the file count.
`--audit` invokes `ZipAuditCommand`. All three skip desktop data migration.

Normal startup calls `AppStorage.Migrate` before reading preferences. A migration
I/O or access error opens a diagnostic window instead of loading potentially
incomplete privacy settings. The shell applies appearance, opens Home, starts
game monitoring and resolves the Mods location. Debug-only visual checks use
isolated startup paths.

## Discovery and scanning

`SteamLocations` reads Windows installation hints. `ModsDiscovery` resolves
Steam libraries and app manifest 413150, retaining the detected location
independently of the saved choice. An existing manual folder wins. Resetting
the choice writes an empty preference.

`ModsSnapshotSource.ConfigFiles` walks to manifest boundaries. It skips dot
folders, SMAPI directories and linked directories. Live audit uses config
paths without requiring a valid mod ID. `ModScanner` additionally reads
manifest and config bytes, constructs `ModConfig` instances and blocks
duplicate case-sensitive IDs. Unreadable entries can appear as Invalid.

The desktop scan permits 10,000 configs, 16,000,000 bytes per file and
128,000,000 bytes total across configs and manifests. ZIP snapshot reads have
independent limits of 10,000 configs, 16,000,000 bytes per config and
128,000,000 bytes per input. Read entries in place. Reject unsafe or duplicate
config paths, empty config archives and over-limit inputs.

## Configuration editing

`MainWindow.Editor` opens one mod at a time. `SettingsDraft` represents field
edits and undo state. `JsonEditorText` supports original JSON presentation.
Drafts are separate from the scanned bytes. Discard writes nothing. Save
validates the document, builds a single-file edit plan and runs the verified
backup and write path. A rescan refreshes the UI. Validation cannot guarantee
that a particular mod accepts a value.

## Privacy and review decisions

`ModConfig` keeps original bytes and a sanitized document. `Privacy.Review`
classifies credentials, identifiers, paths, URLs and custom matches.
`ExportRules` loads exact key names and substring rules for values.
`ReviewStore` combines persisted decisions with session overrides. Fingerprints
bind a decision to context, property path and value. A changed flagged value
requires another decision. Session-only choices clear corresponding persisted
decisions. Private backups always use original bytes.

Pending findings block the affected config. Exclude removes the property from
the outgoing document. Include can expose its value in the ZIP. Comparison
masks flagged values even when included. Never log raw settings or use a
masked display string as a replacement value.

## Comparison and changelog

| Path | Inputs and output |
| --- | --- |
| CLI audit | `Audit.Compare` compares ZIPs. `Audit.Verify` checks a live folder with optional previous ZIP. Markdown contains paths, statuses and JSON pointers without raw values. |
| ZIP vs active mods | `Changelog.Compare` compares eligible current export data to a reference. Only active rows appear. |
| ZIP vs ZIP | `Changelog.CompareArchives` compares both archives by relative path, including removed entries, with its own row selection. |

Snapshot paths ignore case. Audit distinguishes invalid, absent and present
documents. Arrays compare as whole values. Changelog output includes checked
changes, even hidden rows, and can contain unmasked values. CLI audit creates
a new report exclusively. Exit codes are 0 for a written report, 1 for an
operation failure and 2 for invalid audit arguments.

## Bundle export and reference review

1. `BundleSelection` stores checks separately from filters. On rescan it keeps
   eligible paths within the same root. `PreviousBundle` classifies missing,
   blocked and matched config paths for Add or Replace.
2. `BundleReview` compares each eligible sanitized document to the reference.
   Structural equality precedes masking, so a changed mod may have no visible
   differences. Missing or unreadable reference entries need explicit review
   when the review requirement is enabled.
3. The review dialog tracks approvals and export-only overrides. Compatible
   scalar replacements and omitted new scalars are applied to a copy.
   Changing an override clears approval. Rescan retains decisions only when
   identity, original bytes, sanitized output and review details still match.
4. `ConfigArchive.Export` validates selection, renders reviewed bytes, checks
   size limits and writes a temporary ZIP. It verifies scanned manifests and
   original files before publishing without overwrite. The desktop also
   checks that export rules have not changed. Corrections stay in memory.
5. Only an applied Export reference supplies a `BundleChangelog`. Capture
   the exact bytes written to each ZIP entry in a snapshot. Compare it with
   the loaded reference using `Changelog.CompareArchives` and current rules,
   including removed paths. Publish Markdown separately without overwrite
   and report partial success if the ZIP was saved but Markdown failed.

## Backup, restore and concurrency

`ConfigArchive.Backup` stores valid originals regardless of privacy decisions.
`RestorePlan` derives targets from the scan, checks matching archive entries,
revalidates root and link targets and rejects stale inputs. Linked configs
require the detected Steam Mods root and a target named config.json. Writes
can affect Vortex staging. Edits and restores verify the recovery ZIP before
writing. Restore creates that backup beside the input ZIP.

The desktop moves scans and archive work off the UI thread and disables
conflicting controls during operations. A timer checks game state every three
seconds. The write path checks again before modifying files. A file is opened
exclusively and written in place to preserve hard links. A multi-file restore
can stop between writes. Its private progress journal records START and DONE
per path and COMPLETE on success. After interruption inspect any START without
DONE first. See [recovery instructions](../README.md#restore-and-recovery).

## Local storage

All paths are relative to `%LOCALAPPDATA%\Evermore`.

| Path | Owner and purpose |
| --- | --- |
| mods-folder.txt | ModsDiscovery, manual folder choice |
| appearance.txt | Desktop shell, theme and accent |
| rules.json | ReviewStore, remembered fingerprints and actions |
| export-exclusions.json | ExportRules, plain-text private key and value rules |
| Backups/ | RestorePlan, automatic edit backups and journals |

[AppStorage](../src/Infrastructure/AppStorage.cs) moves recognized files from
the previous versioned directory. Active preferences replace older root copies
with unique .bak backups. An existing Backups directory receives an imported
subdirectory. Completed moves consume their source. Unknown entries remain
in place. Only an empty old directory is removed.

## Build and verification

`Directory.Build.props` provides the three-part version. Desktop generates
the manifest and quick start guide under obj. `Publish.ps1` stages a local
self-contained x64 build, validates layout, notices and version, and writes
a ZIP and SHA-256 checksum. See [the regression guide](../tests/README.md)
for fixture tests, interactive WinUI checks and portable verification.
