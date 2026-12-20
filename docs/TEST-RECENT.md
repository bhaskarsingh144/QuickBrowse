# Manual test matrix — Recent flyout

Run `scripts\test.ps1` then `scripts\build.ps1` / launch `bin\QuickBrowse.exe`.

**Source:** Windows Recent Items (`%AppData%\Microsoft\Windows\Recent`). Executables are filtered (OS + QB). Not recent apps.

**Jump lists:** Folder browse also writes Explorer Automatic Destinations (`SHARD_APPIDINFO` + `Microsoft.Windows.Explorer`). Opening a file via **default Open**, **typed path**, **Recent flyout**, or **catalog Open with** writes system Recent plus the handler app’s AppUserModelID destinations (taskbar jump list for Explorer / VLC / PotPlayer / etc. when resolvable). The Windows **Choose another app…** dialog only bumps system Recent (chosen app is unknown to QB). AUMIDs come from a curated map, then a background Start Menu `.lnk` index when warm.

**UI:** Dense list flyout beside the rail (Pins-like), with date section headers, relative time on each row, and scroll when tall. Not a pane-sized icon grid.

## Automated gate

- [ ] `scripts\test.ps1` — AppIdResolverTests + RecentSourceTests (buckets, relative time, cap, notify guards, stamp cache) + PinSessionTests

## Rail

- [ ] Top chips are **Pins** then **Recent**, then system places
- [ ] Pins and Recent are mutually exclusive
- [ ] Opening either closes the Explorer pane first

## Recent list

- [ ] Flyout sits beside the rail (wider than Pins); not the browse-pane slot
- [ ] Opening Recent paints immediately from the last snapshot (no 2–3s stall vs Pins)
- [ ] Sections: **Today** / **Yesterday** / **Earlier this week** / **Older** as needed
- [ ] Each row: shell icon + title + relative time (right); tooltip = full path; title and time do not overlap
- [ ] Scroll works cleanly (no smear / stuck headers)
- [ ] Folder → pane; file → default app; flyout closes
- [ ] Empty state readable; no `.exe` entries
- [ ] Right-click a Recent item → managed QuickBrowse menu (same as folder view: icon row, Open, Open with, Pin, Send to, Compress/Extract, copy verbs, Duplicate, shortcut, Terminal, Run as admin, Show in Explorer, Properties)
- [ ] Right-click a Recent folder vs a file shows type-appropriate verbs (Pin / Terminal on folders; Open with / SHA-256 on files; Extract on archives)

## Pins regression

- [ ] Pins chip still slim list; Open / Unpin

## Taskbar jump lists

- [ ] Browse into a normal folder in QuickBrowse → pin File Explorer on the taskbar → jump list / Frequent shows that folder (may need a moment / re-open jump list)
- [ ] Open a video via default Open or catalog Open with → VLC / PotPlayer → that player’s taskbar jump list includes the file
- [ ] Type a file path in the path bar and Enter → file opens and appears in Recent / handler jump list
- [ ] Open a document via catalog Open with → editor → that app’s jump list updates
- [ ] Choose another app… → system Recent updates; app-specific jump list may not until that app registers the open itself
- [ ] Opening `.exe` never adds Recent / jump destinations
- [ ] Items opened in Explorer appear in QuickBrowse Recent after reopen / ≤5s while flyout is open

## Coexistence

- [ ] Idle ~30s / park / Esc close Recent
- [ ] QuickView unaffected; JumpDock picks up AutomaticDestinations after Reload or jump-menu refresh (media tiles need JumpDock PR)
