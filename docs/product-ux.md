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

Open Home first. Show the collection landscape, game and Mods status, scan counts, changes against an identified baseline, privacy findings, quick access to browsing, backup and restore, and recent activity. Use honest empty states when data is unavailable. Combine global navigation with a focused mod workspace. Direct editing should bring the convenience of Generic Mod Config Menu (GMCM) to desktop.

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

Default to System with Evermore Pink. Support Light, Dark and Windows accent independently. The native title bar, caption buttons and inactive window must follow the effective theme, including live system changes. Respect high contrast. Curated themes can follow later.

Use subtle navigation fades, sliding inspector, smooth pane resizing, native toggles, save checkmarks, initial counter transitions, loading skeletons when useful and brief diff highlights. Keep ambient animation lightweight and pause it while inactive. Honor Windows reduced motion.

## Delivery and checks

Prioritize Home and Configs, then standalone editing and comparison. The broader roadmap includes profiles, merge, multiple workspaces and companion research. The full scope has no single release commitment.

For appearance changes, launch in System, switch Windows between light and dark, force the opposite app theme, change Windows again, deactivate and reactivate the window, then restart. Verify caption text, controls, hover states, contrast themes and independent accent selection. Check narrow and wide windows, keyboard focus, scaling and reduced motion. Exercise safety checks with disposable fixtures only.
