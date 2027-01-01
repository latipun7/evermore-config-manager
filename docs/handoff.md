# Session handoff — 2026-12-30

## Current state

2027-01-01 — Export > Select from ZIP now supports masked review, approval,
filters and session-only scalar corrections. Build, smoke, desktop CLI and
navigation passed. Navigation with -KeepOpen ends on Export. Archive tests
exercise corrected output, masking and rescan retention with disposable files.
Review changes now opens a responsive modal. Debug --test-review passed
with two synthetic mods, including approval, advancing, reopening and export
readiness. Manual checks remaining: real ZIP picker flow, narrow layouts,
long values, keyboard navigation and display scaling. No automatic revision changelog or persisted draft yet.

All ContentDialogs inherit the active theme and accent. The Debug-only
--test-accent regression check covers Light and Dark, Evermore and Windows
Accent, button states, dialog buttons, Discard, a hyperlink and a checked radio.
It reproduced Windows blue with Evermore Accent selected, then passed after
the fix. Build, smoke, desktop CLI and navigation passed. High contrast
and live OS theme changes still need manual verification.
