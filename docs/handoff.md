# Session handoff — 2026-12-30

## Current state

Custom keys and case-insensitive string fragments now block public export
until reviewed. Configs exposes individual decisions and Settings manages
remembered and session decisions. Debug build, full smoke, desktop CLI and
navigation including opening and closing the manager passed. Review changes,
reset and ZIP contents were checked with disposable fixtures. Exercise the
per-finding buttons and confirmation dialogs manually before packaging.

Smoke now reports managed test failures to stderr with the stack trace and
exits with code 1. Verified with a missing desktop executable and a passing suite.

Export now supports Select from ZIP with Replace/Add, a preview and membership
filters. Matching uses relative paths. Check the native picker, preview and
filter interactions manually with disposable ZIPs before packaging.

2027-01-01 — Configs, Compare and Export now sort by display name ignoring
case, then by path. Debug build, smoke tests including desktop CLI and Windows
navigation passed. Sorting is covered by fixture tests. The portable ZIP
predates this change.

The working release is 2.0.0-alpha.1 for Windows x64. Read
[product decisions](product-ux.md) for intended behavior and
[the regression guide](../tests/README.md) for the test-first workflow.
The user approved the current UI direction. Preserve existing workflows and
ask for feedback on visible changes. Code, UI and docs use English.

- Home, Settings, About, Configs, Compare, Backups and Distribution > Export
  are functional. The user can edit one mod at a time, review privacy, create
  verified backups and compare ZIPs against active Mods or another ZIP.
- Recent work covers status multi-select, output actions, readable JSON and
  Markdown, character fidelity tests and automated Windows navigation.
- The portable publish path now includes App.xbf, MainWindow.xbf and the app
  PRI. A CLI-only check missed this startup failure in the first package.
  Run the extracted ZIP through navigation tests for every release.
- The successful ZIP and extracted app are local in dist, intentionally outside
  Git. Run Publish.ps1 to regenerate them. Check the matching SHA-256 file for
  each build. The alpha is unsigned and has not been uploaded.

## Suggested next work

1. Validate a fresh install on a clean Windows x64 machine without the SDK.
   Check runtime prerequisites, scaling, high contrast, native file pickers,
   clipboard, and file/folder launching. Use only disposable fixtures.
2. Pick the next feature from the roadmap. Pending work includes cross-mod
   drafts and Save all, schema-aware controls, profiles and workspaces,
   three-way merge, command search and optional SMAPI metadata.
3. Confirm release and issue tracker destinations with the owner before
   wiring automated updates. About currently links to the Nexus profile.

No public release or remote push was performed.
