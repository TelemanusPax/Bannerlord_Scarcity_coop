# Handoff: arena-info ("EZ Arena Info", TW5-TW10)

> Superseded in 1.4.0: the popup became a panel beside the arena's menu that tracks any number of towns (DECISIONS
> TW11-TW13). The current design is in `docs/features/towns.md`; this page records the 1.2.0 hand-over.

The user: pressing "Go to the arena" should tell you where all the active arenas are, and pressing a town in the list
should track it, so you don't have to enter the arena to ask the tournament master.

What was built (details in `docs/features/towns.md`):

- `towns.arena_info.enabled` (Bool, on) and `towns.arena_info.popup_on_enter` (Bool, on), area Towns.
- `src/ScarcityAndSteel/Features/Towns/ArenaInfoFeature.cs`: `ArenaInfoFeature`, `ArenaInfoBehavior` (events only, no
  Harmony patch, saves nothing) and `ArenaInfoPopup` (the game's multi-selection popup, the tracker, the arena option
  *Tournaments elsewhere (N)*).
- `src/ScarcityAndSteel.Core/Towns/ArenaList.cs`: ordering, travel time, labels, tooltips, messages, the
  once-per-visit gate. Tests: `tests/ScarcityAndSteel.Tests/Towns/ArenaListTests.cs`.

Still for the lead: run `tools/gen-docs.ps1` (two new keys for docs/SETTINGS.md, the README settings block and the
workshop description), bump the version, rebuild the setup exe.

## DECISIONS.md (after TW4)

| TW5 | The tournament list pops up on the player's own choice of *Go to the arena* (`CampaignEvents.GameMenuOptionSelectedEvent`, menu `town`, option `town_arena`), not when the arena's menu opens; a once-per-visit gate backs it up; the arena option *Tournaments elsewhere (N)* reopens it at will. | The game re-runs a menu's init after every fight, tournament round, conversation, refresh and load, so an init trigger would bring the list back again and again. The event is raised only by the player's choice, after the arena's menu has opened, on each player's own game (Coop's incidents hooks rely on it there). No Harmony patch. |
| TW6 | Distance = travel time at the party's current speed, as the game's own "distance by time" texts compute it (path distance between the two towns over the speed, rounded up to the hour); half days on the list's lines, days and hours in the tooltip, map units only when the speed is unknown. Nearest first. | Time is what a player plans a trip with; the game's own formula and town-to-town distance (the one its arena master's "tournament soon" uses) keep it consistent with the rest of the game's UI. |
| TW7 | Picking a town tracks it with the game's own `VisualTrackerManager` exactly as the encyclopedia's and the map's *Track* / *Untrack* do (register when untracked, a normal removal when tracked). Local to each player in co-op. | The mark looks and works like the game's and can be removed anywhere. The tracker counts its trackers, so a town a quest also tracks stays marked after untracking (the message says so). Coop doesn't share the tracker, so each player's marks are their own. |
| TW8 | The town you are in is listed first, "(you are here)", selectable only to untrack it; the option's *(N)* and the automatic popup count only the other towns: no popup when no other town holds a tournament, and the option is greyed out then. | One look covers here and elsewhere; a list with nowhere else to go would only interrupt. |
| TW9 | The game's own multi-selection popup, one pick, text-only two-line rows ("Sargot, about 1.5 days away (tracked)" / "Prize: ..."); the exact time, the end, "It may be over before you get there." and the realm (at war or not) go in each row's tooltip. The option sits just above *Back to town center* with the game's leaderboard icon. | The game's popup already scrolls, has per-row tooltips and the buttons; a picture slot would leave too little width for two lines in its 447-pixel rows. |
| TW10 | Two on/off settings in the Towns area (`towns.arena_info.enabled`, `towns.arena_info.popup_on_enter`), campaign settings like the rest of the area; no number to adjust. | The key names the package asked for; the list shows facts and changes nothing in the campaign, so there is nothing to tune. In co-op both players get the host's values (a personal popup switch would need a `ui.*` key in the Interface area). |

## PLAYTEST.md

Under "### Co-op: two players":

- [ ] **S1** Both, in a town: choose *Go to the arena*. **Expect:** a *Tournaments* list pops up: the town you are in
  first, "(you are here)", if it holds a tournament, then the other towns nearest first, each "<town>, N hours away"
  or "about N days away" and "Prize: <item>". Both lists show the same towns and prizes; the times are each
  player's own.
- [ ] **S1** Both: pick another town and press *Track / untrack*. **Expect:** a green "Tracking <town> on the map:
  ..." and the town marked on the map as when tracked from the encyclopedia; the other player's map doesn't mark it.
  Open the list again: the line says "(tracked)"; pick it and press *Track / untrack*: "Stopped tracking <town> on
  the map." and the mark is gone.

Under "### Either player (real game)":

- [ ] **S1** Hover a line of the arena's tournament list. **Expect:** the prize, the exact travel time ("1 day 5 hours
  away at your party's current speed."), when the tournament ends, the town's realm and whether you are at war with
  it; for a far town whose tournament ends sooner than you can get there, "It may be over before you get there."
  Each row's two lines fit; nothing is cut off.
- [ ] **S1** At the arena, join the tournament or a practice fight and come back to the arena's menu. **Expect:** the
  list doesn't pop up again. *Back to town center*, then *Go to the arena*: it pops up again. *Tournaments elsewhere
  (N)*, above *Back to town center*, opens it any time; N counts the other towns; greyed out with "No other town is
  holding a tournament right now." when N is 0.
- [ ] **S3** In single-player, `towns.arena_info.popup_on_enter` off. **Expect:** *Go to the arena* opens no list;
  *Tournaments elsewhere (N)* still does. `towns.arena_info.enabled` off: neither.

## COMPATIBILITY.md

Under "## 14. Towns (`towns.*`)", after "A tournament in every town":

### Tournament list at the arena (`towns.arena_info.*`)

- **Where it runs:** local UI on machines with a player (not Coop's server window). It reacts to the player's own
  choice of *Go to the arena* (the game's option-selected event) and adds *Tournaments elsewhere (N)* to the arena's
  menu. No Harmony patch.
- **How state reaches both players:** each player's game reads its own copy of the tournament list, which Coop keeps
  current (the server's full list, prizes included, when a player's campaign is ready and on every change). The map
  tracker isn't shared: each player's marks are their own and last until they leave the session.
- **Save safety:** nothing of the mod's saved. A town tracked from the list is the game's own tracking: in
  single-player it stays in later saves, also after removing the mod.
- **Co-op risk: Low.** It only reads; the one change is the player's own map mark. Both players get the host's values
  of the two settings.

Summary table, after the "14 A tournament in every town" row:

| 14 Tournament list at the arena | `towns.arena_info.*` | local UI | Coop's tournament list (map marks per player) | – | Low |

## README.md feature list

Under "### 14. Towns", after "A tournament in every town":

- **Tournament list at the arena** (`towns.arena_info.*`): choosing *Go to the arena* lists every town holding a
  tournament, nearest first, with the travel time at your party's speed and the prize, and the town you are in as
  "you are here". Pick a town to track it on the map, or a tracked one to stop. The arena's *Tournaments elsewhere
  (N)* option opens the list any time.
