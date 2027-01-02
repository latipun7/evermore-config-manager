# Evermore Config Manager · Product, UI and UX

Use this document to decide how the app should behave. See
[Architecture](architecture.md) for implementation boundaries and the
[README](../README.md) for user instructions. Keep decisions with their
rationale when revising a workflow.

| Status | Meaning |
| --- | --- |
| Implemented | Available in the current app. Check code and tests for edge cases. |
| Planned | Accepted direction without a release commitment. |
| Research | Feasibility or compatibility still needs investigation. |

## Product vision and audience

Serve casual players, advanced modders and collection creators. Start with the Evermore creator workflow and progressively disclose technical controls. The app belongs to the Evermore Collection ecosystem and works with any Stardew Valley Mods folder. Require no collection marker, account or companion. Keep code, UI and project documentation in English.

## Design principles

- Put inspection before changes. Opening a preview or discarding a draft must
  leave deployed files intact.
- Distinguish private originals, sanitized settings and outgoing corrections.
  Let creators prepare a release without changing their personal setup.
- Keep hidden selections predictable. Show totals and explain blocked actions.
- Give each page one job. Keep editing in Configs and comparison read-only.

## Visual identity

Combine native Windows 11 WinUI 3 and Fluent controls with a clean productivity layout, Mica where available, subtle rounding, clear hierarchy and restrained Stardew-inspired artwork. Keep working surfaces quiet. Use these latipun.dev colors as the foundation.

| Role | Light | Dark |
| --- | --- | --- |
| Background | #FAF9F5 | #13161E |
| Text | #191E27 | #F6F5F0 |
| Secondary text | #505968 | #BCC2CF |
| Brand | #BF2145 | #FF879D |
| Border | #D9DBDE | #353948 |

Use dark text on signature pink. Dark semantic starting colors are success #7DD3A8, warning #F5C76B, danger #FF746C, information #89B9FF, addition #85D9A3, deletion #FF917E and modification #EAC580. Test both themes, contrast themes, DPI and keyboard access. Pair color with labels, signs or icons, especially around destructive actions.

**Implemented.** Use Evermore Config Manager as the official name, Evermore
as the wordmark and Config Manager as the subtitle. Retain the existing icon,
collection cover, Manrope ExtraBold wordmark, Manrope Bold and SemiBold headings,
Segoe UI Variable controls and Cascadia Mono for JSON and technical values.
Blend the landscape into the Home surface with a gradient behind the wordmark.
Use Mica where available. Keep the mod list stationary when selection changes.

Default to System with Evermore Accent. Support Light, Dark and Windows Accent
independently. Apply the selected accent to primary buttons, dialog actions, links, checked
radio buttons, checkboxes, toggles, selection indicators and hover and pressed
states. Dialogs follow the app theme and accent. Keep Discard neutral. Preserve
Windows high contrast. The Debug desktop accent regression check covers both
app themes and switching between Evermore and Windows accents.

## Navigation and Home

**Implemented.** Start on Home. The sidebar includes Home, Configs, Compare,
Backups, Distribution, Settings and About. Expanding Distribution leaves the
current page active until Export bundle is selected. Reserve bulk selection for
Compare and Export. Separate mod name, relative path and status badge.

Show the active Mods path, detection source, game status, scan totals and quick
actions over a landscape-led layout. Link missing-folder guidance to Settings.
Keep manual selection and Steam reset in Settings. Use a folder icon on the
picker. Distinguish absent data from a zero count.

## Configs and editing

**Implemented.** Search by name, path or ID. Inspect a mod, its privacy findings
and its original JSON. Offer a visual settings draft with undo and a separate
JSON editor. Use syntax highlighting for preview and editing within the display
limit. Preserve comments in relaxed JSON. Use the active accent for Save config
and a neutral Discard. Recheck the file and verify a backup before writing.

## Compare

**Implemented.** Compare offers ZIP vs active mods and ZIP vs ZIP. Pick the previous ZIP first,
then the current ZIP. Use relative config paths and isolated archive selections.
Apply masking and exclusions to both sides. Keep JSON quotes readable in
Markdown. For changelogs, private backups and public bundles, preview the
final filename before folder selection. Allow an optional name per save,
default to a timestamp and disable confirmation for invalid Windows names.
Never overwrite an existing file. After saving, offer
Open file and Open folder with icons for the latest successful result per page.

Show **Clear ZIP** in the Compare or Export toolbar only while that page has
a ZIP loaded. Return to the unfiltered active list without rescanning. Clear
search and shared active checkboxes, including hidden rows. Compare drops
both archive paths, results and status filters. Export drops its reference,
membership filter, approvals and corrections. Preserve the other page's ZIP.

Share active checkboxes across ZIP vs active mods and Export so users can
review Configs, compare and export their selection directly. A Compare ZIP
never sets the Export reference. ZIP vs ZIP keeps independent checks.

Configs owns editing and privacy review. Compare is read-only and uses its right
pane for the selected mod's masked setting diff, with ZIP and current values
clearly labeled. Explain missing baselines, blocked configs, new files and no
visible changes. Automatically focus the first visible changed mod after a
comparison without altering the checked rows used for changelog export.

Combine local search with Changed, New, Removed and Unchanged. No status
selection shows all. Removed applies only to ZIP vs ZIP. Bulk selection changes
visible eligible rows only. Count hidden selections separately. Mask sensitive
values and explain that masking can hide differences. Pair previous and current
values with explicit labels and red and green backgrounds where legible.

## Backups and write protection

**Implemented.** Keep original-byte backups private. Before restoring, show
the target summary and backup location. Allow stopping between files. Report
partial completion and retain the recovery journal.

While Stardew Valley or SMAPI runs, disable editing, saving and restore. Explain
the lock, monitor game state and recheck before writing. Keep scanning, preview,
comparison, privacy review, backup and export available. Apply the same guard
to any future reset, profile or CLI operation that writes live configs.

## Distribution and export review

**Implemented.** Position Export bundle ZIP above search. Show selected totals,
exclusions and eligibility. Allow adding or removing eligible configs and
direct blocked items to Configs. Keep corrections in a dedicated dialog so
long values have room and selection can finish first.

Export > Select from ZIP matches relative config paths case-insensitively.
Preview eligible matches, missing paths, blocked paths with reasons and the
count outside the ZIP. Replace defaults to all eligible matches across hidden
and visible rows. Add preserves existing checks. Cancel and zero eligible
matches leave checks unchanged. After applying, filter by ZIP membership
alongside search. Use the ZIP as a session reference. Compare sanitized settings with the reference
and mask private values in the export preview. Require approval by default for
selected changed, new or unreadable reference entries. Allow bulk approval.
Open review only from Review changes. Use a 90% modal with its own search,
status filter and progress. Keep the mod list beside the comparison or above
it at narrow widths. Show previous, current and outgoing values. Approve & next
advances within the filtered list. Done and Escape keep session decisions.
Allow export-only overrides for compatible nonprivate scalar values and omission
of new scalar settings. Never restore removed keys. Clear corrections when
switching references or when the corresponding config changes. Renamed folders
require manual selection.

With an applied Export reference, preview both names and automatically save
a sibling `-changelog.md` comparing the full reference with the final ZIP.
Report any Markdown failure separately from ZIP success. Without a reference,
export only the ZIP. Keep manual Save changelog available in Compare.

Use text and color for Added, Changed and Removed. Let users expand long
values. Show review progress in both the preview and dialog. Confirm approval
of remaining rows, including hidden selections. Preserve decisions across
unchanged rescans. Approval never overrides a privacy block.

## Settings and privacy

**Implemented.** Keep Settings focused on the Mods location, appearance and export privacy. Show
built-in detection categories, actual findings and exclusions without exposing
raw values. Custom private keys match exact names and private strings match
substrings, both case-insensitively. Identify the finding source explicitly.
Block public export of the affected config until reviewed. Allow Include with
risk confirmation, Exclude to omit the property, or editing and rescanning.
Show the source, decision and persistence per finding in Configs. Support
reviewing, changing, resetting and editing individual findings. Settings
lists remembered and session decisions with confirmed individual and global
reset actions. Keep custom matches hidden on both sides of comparisons. Keep
private backups complete.

## About and support

**Implemented.** Identify Latipun, the installed version and platform. Link to
latipun.dev, the Nexus profile and Evermore Collection. Explain storage, recovery
and credits. Include release notes, manual update checks, issue reporting and
copyable diagnostics limited to version, runtime, OS and appearance. Use the
creator's Nexus profile until a dedicated release feed and tracker exist.
Never report update status without a verified source.

## Future direction

### Planned · Workspace and navigation

Add a workspace switcher, pending edit count, Profiles and Distribution import.
On Home, include changes against a named baseline, privacy findings and recent
activity.

- Keep local search alongside Ctrl+K global search for mods, setting names and commands. Use adaptive list and detail panes with an optional resizable inspector for metadata, descriptions, validation, JSON path, defaults and previous values. Remember widths and density. Default to Comfortable with Compact available.

- Use nonblocking save feedback with Undo when safe, backup notifications with Open folder, inline validation, persistent game lock banner, restore summary and confirmation, dedicated conflict resolution, subtle scan progress, detailed long-operation progress and notification history.

- Close exits by default with a pending-edit prompt. Offer optional minimize to tray with monitoring. Launch at startup is off by default.

### Planned · Editing, profiles and updates

Bring the convenience of Generic Mod Config Menu to desktop. Expand the
existing controls and review flow as follows.

- Infer switches, numbers, text, colors, keybinds, arrays and nested objects. Prefer schema metadata for labels, descriptions, groups, defaults, constrained choices, sliders, validation and localization. Offer safe fallback controls when meaning is ambiguous.
- Stage edits across mods. Support Save per mod, Save all with diff review, undo and discard. Prompt before losing pending work. Provide a JSON tab with syntax highlighting and validation without requiring an advanced mode.

- A workspace is a saved Mods location with independent profiles, history and preferences. Switch quickly between workspaces. A profile contains configurations only. Support full and partial profiles, create, clone, edit, compare and apply. Leave unrelated configs untouched.
- Merge trusted old defaults, personal values and incoming defaults per setting. Take incoming updates where personal values are unchanged, retain personal edits where defaults are unchanged, accept identical edits and resolve divergent edits interactively. Use manual comparison without a trusted baseline.
- Extend startup and manual scans with incremental background monitoring. Offer Review changes, Reload and Keep my edits on external modifications. Keeping pending edits does not authorize overwriting unseen disk changes.

### Planned · Comparison and visual polish

Compare a clearly named baseline with the current configuration. In Settings view, tint Previous red and Current green, including text and background where legible. Show added and removed badges, read-only boolean indicators and hide unchanged settings by default. In Code view, follow GitHub and git-delta conventions with unified and split layouts, JSON highlighting, line and intra-line changes, folded context, sticky mod headings, counts and next/previous navigation. Both views share comparison semantics and respect privacy masking. Explain when masking can hide changes. Never infer a raw source diff from masked values.

Use artwork for onboarding, empty states and selected success states. Aim for
roughly 85% native interface and 15% cozy personality. Add morning mist,
daylight greenery, pink sunset and starry night variants by local time.
Seasonal variations and curated themes can follow later.

Use subtle navigation fades, sliding inspector, smooth pane resizing, native toggles, save checkmarks, initial counter transitions, loading skeletons when useful and brief diff highlights. Keep ambient animation lightweight and pause it while inactive. Honor Windows reduced motion.

### Research · Optional companion

Build standalone editing first. Investigate an optional SMAPI companion to cache GMCM metadata for offline use. Verify feasibility and version compatibility before relying on it. The companion never bypasses the game lock.

## Accessibility and verification

Treat the palette as design targets. Pair colors with labels or icons. Keep
keyboard focus visible and respect high contrast and reduced motion. Native
caption buttons and inactive windows should follow the effective theme.

For appearance changes, launch in System, switch Windows between light and dark, force the opposite app theme, change Windows again, deactivate and reactivate the window, then restart. Verify caption text, controls, hover states, contrast themes and independent accent selection. Check narrow and wide windows, keyboard focus, scaling and reduced motion. Exercise safety checks with disposable fixtures only.

See the [regression guide](../tests/README.md) for automated checks and
remaining manual coverage.
