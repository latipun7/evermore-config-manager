# Evermore Config Manager 2.0 architecture

Phase 4.3 design, for implementation in phases 4.4–4.6.
The current shell only selects a file. The [legacy baseline](legacy-1.5.1.md)
defines the behavior to reproduce. Recovery after an interrupted restore
and separate storage for new preferences are proposed changes.

## Dependencies

Keep the existing Core, Desktop and Smoke projects. Add Infrastructure
when the first ZIP reader lands. Create additional projects only when
there is a concrete dependency to isolate.

```text
Desktop (WinUI views, Windows integration, CLI entry point)
    +--> Core (view models, use cases, models and interfaces)
    +--> Infrastructure (file, archive and settings adapters) --> Core
Smoke --> Core
```

An arrow means a project reference. Core targets plain net10.0 and
has no dependency on WinUI, the registry or installed Steam libraries.
Keep MainViewModel there while it uses only standard .NET bindings.
Desktop constructs dependencies at startup and injects them through
constructors. Keep registry reads in Desktop behind a Steam location
provider. Core evaluates candidate locations against fixture data.
Infrastructure implements the storage interfaces defined by Core.
Exercise the adapters with temporary files in integration tests.

| Owner | Responsibilities |
| --- | --- |
| Core / Discovery | Resolve saved and automatic roots independently. Walk manifests and classify scan results. |
| Core / Configuration | Parse JSON, preserve input bytes and compare document values. |
| Core / Audit | Compare snapshots, classify paths and produce value-free Markdown. |
| Core / Privacy | Classify findings, resolve remembered decisions and construct sanitized output. |
| Core / Archives | Plan private backup, bundle export and restore. Enforce eligibility before writes. |
| Core / Presentation | Keep filters, selections, progress, review state and commands independent of controls. |
| Infrastructure | Enumerate files, validate ZIP entries, read bounded streams, persist preferences and execute approved writes. |
| Desktop | Own pickers, dialogs, UI dispatch, startup routing and exit codes. |

These are logical areas. Introduce interfaces at I/O boundaries and keep
deterministic transformations directly callable in tests.

## First implementation slice: compare two ZIPs

Start here because it needs neither an installed game nor permission to
change a profile. Reuse this comparison engine for live verification.

1. Read each archive through a read-only snapshot source. Normalize path
   separators, reject invalid segments and duplicate paths using ordinal
   case-insensitive matching. Enforce 10,000 configs, 16,000,000 bytes
   per config and 128,000,000 bytes per input while reading. Reject an
   empty config ZIP. Never extract entries to disk.
2. Keep invalid documents as entries with a parse error. Reject structural
   archive failures as a whole. Preserve the distinction between invalid,
   absent and present documents. Use Newtonsoft.Json initially to match
   the legacy syntax and date handling. Keep JSON tokens internal to Core.
3. Compare the sorted union of relative paths. Return immutable rows with
   path, status and changed JSON pointers. Escape pointer segments, treat
   arrays as whole values and distinguish explicit null from a missing key.
   An invalid document on either side takes precedence over path status.
4. Give the full result to the report writer and a filtered projection to
   the UI. Exclude raw values and parser messages from reports. Create
   reports exclusively so an existing file survives a name collision.
5. Route `--audit` to the same use case before constructing a window.
   Preserve the argument order and exit codes in the baseline. Test the
   packaged executable's exit status from PowerShell with a waiting caller.

The first slice passes when synthetic inputs reproduce Added, Removed,
Modified, Identical and Invalid, a duplicate path fails the operation,
and a sentinel secret never appears in Markdown. Test exact size limits
and one byte over, pointer escaping, null versus absent and reordered keys.

## State and side effects

**Discovery and scanning.** Keep the chosen root and the independently
detected Steam root separate. An existing saved folder wins at startup.
An audit of live files uses manifest boundaries without requiring a valid
UniqueID. The export scan also checks IDs, duplicates and privacy flags.
Keep scan results immutable. Store selection separately by relative path
within a root. Clear it on root changes and retain only eligible selections
on rescan. Filters never change hidden selections.

**Concurrency.** Run scans and comparisons off the UI thread. Pass a
cancellation token through reads and tag results with a request ID so an
older scan cannot replace a newer result. Serialize writes per active
profile and invalidate the snapshot after restore. Keep raw JSON in the
local preview only. Do not log config contents or decision values.

**Preferences.** Read legacy folder and decision files without rewriting
them. Store new settings under `%LOCALAPPDATA%\Evermore\v2`. Test the
legacy fingerprint inputs and serialization with synthetic fixtures before
honoring saved decisions. Unknown or changed findings require review.

| Operation | Input and safeguards |
| --- | --- |
| Private backup | Preserve original bytes of all readable valid configs, including flagged values. Check for stale files before publishing the ZIP. |
| Bundle export | Use only selected eligible configs. Apply exclusions to a copy and serialize formatted UTF-8. Reject pending decisions, invalid data, duplicate IDs and stale input. |
| Compare ZIP | Keep the selected, masked changelog separate from read-only audit. Omit removed paths as in 1.5.1. |
| Restore | Plan from a fresh scan and matching valid archive entries, independent of selection. Present changed targets and backup location before confirmation. |

**Restore recovery.** Derive destinations from scanned files only. Recheck
root, link targets and file contents before writing. Block linked files
outside the automatically detected Mods root and warn about Vortex staging.
Create and verify the pre-restore ZIP before the first write. Record
progress per file. On failure or cancellation, stop between writes, retain
the backup and report completed and pending paths. Never claim that a
multi-file restore is atomic. Test with disposable profiles only.

## Delivery order after ZIP comparison

1. Add Steam discovery, folder preferences and live audit including
   previous-ZIP classification. Test missing games and custom libraries.
2. Add scanning, preview and privacy review. Port legacy fixtures for
   nested exclusions, changed values and duplicate IDs.
3. Add private backup and bundle export. Reopen output archives and check
   original bytes, sanitized values, relative paths and stale-file refusal.
4. Add masked comparison, changelog and restore. Simulate backup failure,
   changed targets, interruption and linked files before enabling writes.
5. Finish WinUI workflows and verify keyboard navigation, DPI, theme,
   cancellation, CLI behavior and parity against the legacy baseline.
