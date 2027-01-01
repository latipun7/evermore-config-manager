# Evermore product and UX decisions

This is the agreed design direction from seven discovery rounds. Use it across sessions when designing, implementing or reviewing features. A decision describes intended behavior. Check the implementation and tests before claiming that a feature ships. Record later changes here with their rationale.

## 1. Audience and identity

Serve casual players, advanced modders and collection creators. Start with the Evermore creator workflow and progressively disclose technical controls. The app belongs to the Evermore Collection ecosystem and works with any Stardew Valley Mods folder. Require no collection marker, account or companion. Keep code, UI and project documentation in English.

## 2. Visual direction and comparison

Combine native Windows 11 WinUI 3 and Fluent controls with a clean productivity layout, Mica where available, subtle rounding, clear hierarchy and restrained Stardew-inspired artwork. Keep working surfaces quiet. Use these latipun.dev colors as the foundation.

| Role | Light | Dark |
| --- | --- | --- |
| Background | #FAF9F5 | #13161E |
| Text | #191E27 | #F6F5F0 |
| Secondary text | #505968 | #BCC2CF |
| Brand | #BF2145 | #FF879D |
| Border | #D9DBDE | #353948 |

Use dark text on signature pink. Dark semantic starting colors are success #7DD3A8, warning #F5C76B, danger #FF746C, information #89B9FF, addition #85D9A3, deletion #FF917E and modification #EAC580. Test both themes, contrast themes, DPI and keyboard access. Pair color with labels, signs or icons, especially around destructive actions.

Compare a clearly named baseline with the current configuration. In Settings view, tint Previous red and Current green, including text and background where legible. Show added and removed badges, read-only boolean indicators and hide unchanged settings by default. In Code view, follow GitHub and git-delta conventions with unified and split layouts, JSON highlighting, line and intra-line changes, folded context, sticky mod headings, counts and next/previous navigation. Both views share comparison semantics and respect privacy masking. Explain when masking can hide changes. Never infer a raw source diff from masked values.

## 3. Home, workspace and write protection

Open Home first. Extend the landscape to the top and both side edges of the workspace and fade its bottom into the themed surface. Show the current Mods path and discovery source on Home. Keep folder selection and Steam reset in Settings only, with a folder icon on the picker. When detection fails, link directly to Settings. Separate the mod name, secondary path and status badge. Reserve bulk selection for Compare and Export. Show the collection landscape, game and Mods status, scan counts, changes against an identified baseline, privacy findings, quick access to browsing, backup and restore, and recent activity. Use honest empty states when data is unavailable. Combine global navigation with a focused mod workspace. Direct editing should bring the convenience of Generic Mod Config Menu (GMCM) to desktop.

While Stardew Valley or SMAPI is running, lock live editing, saves, resets, profile application and ZIP restore across UI and CLI. Keep disabled actions visible with an explanation. Monitor game state without requiring restart and recheck immediately before each write. Scanning, viewing, comparison, privacy review, private backups and public exports remain available. Detect external changes before overwrite. Back up before writes and retain restore recovery information. Keep private originals separate from reviewed distribution bundles.

## 4. Editor (Q4–Q7)

- Infer switches, numbers, text, colors, keybinds, arrays and nested objects. Prefer schema metadata for labels, descriptions, groups, defaults, constrained choices, sliders, validation and localization. Offer safe fallback controls when meaning is ambiguous.
- Stage edits across mods. Support Save per mod, Save all with diff review, undo and discard. Prompt before losing pending work. Provide a JSON tab with syntax highlighting and validation without requiring an advanced mode.
- Build standalone editing first. Investigate an optional SMAPI companion to cache GMCM metadata for offline use. Verify feasibility and version compatibility before relying on it. The companion never bypasses the game lock.

## 5. Profiles and updates (Q8–Q11)

- A workspace is a saved Mods location with independent profiles, history and preferences. Switch quickly between workspaces. A profile contains configurations only. Support full and partial profiles, create, clone, edit, compare and apply. Leave unrelated configs untouched.
- Merge trusted old defaults, personal values and incoming defaults per setting. Take incoming updates where personal values are unchanged, retain personal edits where defaults are unchanged, accept identical edits and resolve divergent edits interactively. Use manual comparison without a trusted baseline.
- Scan on launch, refresh manually and monitor incrementally in the background. Offer Review changes, Reload and Keep my edits on external modifications. Keeping pending edits does not authorize overwriting unseen disk changes.

## 6. Navigation and interaction (Q12–Q17)

- Collapsible sidebar with workspace switcher, Home, Configs with pending mod count, Compare, Profiles, Backups, collapsible Distribution (Export and Import), game status, Settings and About. No creator-mode gate.
- Keep local search alongside Ctrl+K global search for mods, setting names and commands. Use adaptive list and detail panes with an optional resizable inspector for metadata, descriptions, validation, JSON path, defaults and previous values. Remember widths and density. Default to Comfortable with Compact available.
- Use nonblocking save feedback with Undo when safe, backup notifications with Open folder, inline validation, persistent game lock banner, restore summary and confirmation, dedicated conflict resolution, subtle scan progress, detailed long-operation progress and notification history.
- Close exits by default with a pending-edit prompt. Offer optional minimize to tray with monitoring. Launch at startup is off by default.

## 7. Branding and motion (Q18–Q24)

Use Evermore Config Manager as the official name, Evermore as the wordmark and Config Manager as subtitle. Retain the v1.5.1 icon. Use the existing collection cover for visual continuity. The local cover has not been verified against the live [collection](https://www.nexusmods.com/games/stardewvalley/collections/rs5pvt).

Use artwork on Home, onboarding, empty states, About and selected success states. Aim for roughly 85% native interface and 15% cozy personality. Target morning mist, daylight greenery, pink sunset and starry night variants by local time for 2.0. Seasonal variations can follow. Use Manrope ExtraBold for the wordmark, Bold and SemiBold for headings, Segoe UI Variable for controls and body, Cascadia Mono for JSON, diffs and technical values.

Default to System with Evermore Accent. Support Light, Dark and Windows Accent independently. Apply the chosen accent to primary controls, hover and pressed states, checkboxes and selection indicators. Keep the mod list and actions stationary when selection changes. Blend Home artwork across the full hero width with a gradient behind the wordmark. The native title bar, caption buttons and inactive window must follow the effective theme, including live system changes. Respect high contrast. Curated themes can follow later.

Use subtle navigation fades, sliding inspector, smooth pane resizing, native toggles, save checkmarks, initial counter transitions, loading skeletons when useful and brief diff highlights. Keep ambient animation lightweight and pause it while inactive. Honor Windows reduced motion.

### Reusing an export selection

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

## Delivery and checks

Prioritize Home and Configs, then standalone editing and comparison. The broader roadmap includes profiles, merge, multiple workspaces and companion research. The full scope has no single release commitment.

For appearance changes, launch in System, switch Windows between light and dark, force the opposite app theme, change Windows again, deactivate and reactivate the window, then restart. Verify caption text, controls, hover states, contrast themes and independent accent selection. Check narrow and wide windows, keyboard focus, scaling and reduced motion. Exercise safety checks with disposable fixtures only.

## Review follow-up — privacy, JSON and About

Keep Settings focused on the Mods location, appearance and export privacy. Show
built-in detection categories, actual findings and exclusions without exposing
raw values. Custom private keys match exact names and private strings match
substrings, both case-insensitively. Identify the finding source explicitly.
Block public export of the affected config until reviewed. Allow Include with
risk confirmation, Exclude to omit the property, or editing and rescanning.
Show the source, decision and persistence per finding in Configs. Support
reviewing, changing, resetting and editing individual findings. Settings
lists remembered and session decisions with confirmed individual and global
reset actions. Keep custom matches hidden on both sides of comparisons. Keep
private backups complete. The prototype file picker has no role in Settings.

Use a shared monospace, syntax-highlighted view for original JSON preview and
editing. Preserve comments and avoid writes on open or discard. About identifies
Latipun, version and platform, links to latipun.dev, the Nexus profile and
Evermore Collection, and explains local storage, backup recovery and credits.

Distribution is an expand/collapse group only. Keep the current page active until
a child is selected. Place Export bundle ZIP above search, aligned with Compare ZIP.
About includes release notes, manual update checking, issue reporting guidance
and copyable diagnostics limited to version, runtime, OS and appearance. Until a
dedicated release feed and tracker are configured, use the creator's Nexus profile
for manual checks and contact. Never report update status without a verified source.

Configs owns editing and privacy review. Compare is read-only and uses its right
pane for the selected mod's masked setting diff, with ZIP and current values
clearly labeled. Explain missing baselines, blocked configs, new files and no
visible changes. Automatically focus the first visible changed mod after a
comparison without altering the checked rows used for changelog export.

Use the active accent for Save config and a neutral style for Discard. Export
uses a bundle preview instead of editing controls. Show selected totals, excluded
keys, per-mod eligibility and review decisions. Show masked changes when a reference is active. Allow adding
or removing eligible configs and direct blocked items to Configs. On Compare,
combine text search with any subset of Changed, New, Removed and Unchanged.
No status selection shows all. Removed applies only to ZIP vs ZIP.
Bulk selection affects visible rows only, with hidden selections counted separately.

Compare offers ZIP vs active mods and ZIP vs ZIP. Pick the previous ZIP first,
then the current ZIP. Use relative config paths and isolated archive selections.
Apply masking and exclusions to both sides. Keep JSON quotes readable in
Markdown. After saving a changelog, private backup or public bundle, offer
Open file and Open folder with icons for the latest successful result per page.

## Accent behavior

Apply the selected accent to primary buttons, dialog actions, links, checked
radio buttons, checkboxes, toggles, selection indicators and hover and pressed
states. Dialogs follow the app theme and accent. Keep Discard neutral. Preserve
Windows high contrast. The Debug desktop accent regression check covers both
app themes and switching between Evermore and Windows accents.
