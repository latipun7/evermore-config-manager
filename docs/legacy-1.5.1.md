# Evermore 1.5.1 migration baseline

Static review of `Evermore-1.5.1-Source.zip` (13 entries). SHA-256
`BCEB1B1A289092FE6B60B08535618624D65ECC88E1733FC8682C0C0D5B5122AB`.
No legacy code was executed. The cases below describe expected behavior,
not passing tests in 2.0.

The legacy build uses a .NET Framework 4.8 WinForms application, a bundled
Newtonsoft.Json assembly and a compiler invocation in `build.cmd`. Three
partial class files share the same form. Keep filesystem and JSON behavior
testable without a window in the new Core project.

## Behavior to preserve

| Area | Observable behavior | Legacy source |
| --- | --- | --- |
| Startup | Prefer an existing saved local Mods directory. Otherwise check Steam uninstall records, registry and fixed-drive locations, libraryfolders.vdf and appmanifest_413150.acf. A missing game must still allow ZIP comparison. | Steam.cs 9–78, README.txt |
| Discovery | Skip dot directories, SMAPI, smapi-internal and linked directories. Stop descending at a manifest even when config.json is absent. Linked config files can be read. | Evermore.cs 80–84 |
| Scan | Use manifest Name or folder name. Missing or SMAPI-prefixed UniqueID and parse failures are Invalid. Block duplicate IDs from export. The legacy ID equality check is case-sensitive. | Evermore.cs 94–108 |
| Selection | Search by name, folder or ID. Selecting visible rows keeps hidden selections. Rescan retains eligible selections by relative path. Preview shows original data. | Evermore.cs 94–108, 169–205, README.txt |
| Privacy | Credentials and webhooks trigger Sensitive. Identifiers, local paths and unfamiliar URLs trigger Review. Pending decisions block export. Include and Exclude resolve individual findings. Ready means no match, with no privacy guarantee. | Evermore.cs 31–71 |
| Private backup | Store original bytes of every successfully scanned config, including flagged values, regardless of selection. Check for changed files before creating the archive. | Evermore.cs 118–121, 194 |
| Bundle | Export selected eligible configs as formatted UTF-8 JSON after removing excluded properties. Preserve relative paths without a wrapper directory. Reject stale data. | Evermore.cs 50–56, 118–121, README.txt |
| Compare ZIP | Compare matching current paths, mark new paths and omit removed paths. The selected changelog masks flagged values, which can hide changes. | Evermore.cs 110–117, 137–153 |
| Restore ZIP | Rescan, ignore selection, compare bytes and replace only changed matching readable configs. Require confirmation and create a timestamped backup beside the ZIP first. Linked files are writable only under the automatically detected root. | Evermore.cs 155–160 |
| UI | Retain DPI scaling, theme support, search, original preview, review decisions and full audit report export. | Evermore.cs 169–289, Audit.cs 127–166 |

## Read-only audit

The audit uses relative paths with case-insensitive matching. It does not
require a valid manifest ID for live comparison. ZIP entries use forward
slashes after normalization. Reject duplicate config paths, unsafe path
segments and inconsistent entry lengths. Enforce per-input limits of
10,000 configs, 16,000,000 bytes each and 128,000,000 bytes total.
These are audit limits. The older restore reader has separate checks.

| Input order | Expected statuses in addition to Identical, Modified and Invalid |
| --- | --- |
| Before ZIP, after ZIP | Added, Removed |
| Current ZIP, active Mods | Missing, Unmanaged |
| Current ZIP, active Mods, previous ZIP | Legacy candidate when an extra active path was valid in the previous ZIP |

Never infer that a legacy candidate should be deleted. Ignore object order
and formatting. Report changed JSON pointers with escaped segments, treat
arrays as whole values and distinguish missing keys from explicit nulls.
Search and status filters affect the display only. The full Markdown
report contains paths and changed keys without setting values.

CLI entry points are `--detect`, `--test` and
`--audit <reference.zip> <other.zip|Mods> <report.md> [previous.zip]`.
The audit creates a new report and refuses to overwrite an existing one.
Exit codes are 0 for report creation even with differences, 1 for failure,
2 for usage errors and 3 for startup errors.
See Audit.cs 12–93 and Evermore.cs 206.

## Compatibility checks before enabling writes

1. Port the fixtures from Evermore.cs 290–296 and Audit.cs 99–125 to
   temporary directories with synthetic data. Include custom Steam paths,
   duplicate ZIP paths, mixed-case names, invalid JSON and report privacy.
2. Test the legacy parser against `{key:'value'}`, comments, duplicate
   properties, trailing content and date-like strings. The fixtures use
   unquoted names and single quotes. A strict parser would reject them.
   Keep the object-root requirement and avoid implicit date conversion.
3. Test saved preferences with copies of `%LOCALAPPDATA%\Evermore\mods-folder.txt`
   and `rules.json`. Rule keys use Base64 SHA-256 of UTF-8 serialized
   context, property path and serialized value. The context joins root,
   ID and relative path with pipes. Preserve exact serialization or ask
   for review again. Never silently include a previously excluded value.
4. Check that modifying a flagged value requires review again. Test nested
   exclusions, array findings, allowed public links and deceptive URLs.
   Compare original private backup bytes against sanitized bundle output.
5. Exercise restore last with disposable fixtures. Verify cancellation,
   failed backup, linked targets, stale scans and interruption after one
   write. Legacy writes are sequential and can leave a partial restore.
   Never run these tests against a deployed Vortex profile.
