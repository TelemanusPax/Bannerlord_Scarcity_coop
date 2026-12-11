# Towns: tournaments everywhere, the arena's tournament list, development on the map, culture in the town windows

Lead-owned items from the second feature list (Imp #1, Imp #2 and "City Upgrades aka Projects ... visible counter or
icon that can be seen on the world map"), and the tournament list at the arena ("EZ Arena Info": where the active
arenas are, without talking to the tournament master). Settings area "Towns" (`towns.*`), plus
`culture.nameplate.on_map`.

## Features and settings

- **A tournament in every town** (`towns.tournaments.enabled`, on). Vanilla ends a tournament at random from day 10
  and at the latest on day 15, then waits until 15 days after it began before a new one may start, by chance. With
  this on, a tournament runs its full 15 days and a new one starts the next day (`towns.tournaments.start_chance`,
  1 = always; lower it for a gap). Besieged towns and towns in revolt keep vanilla's chance (none).
- **Tournament list at the arena** (`towns.arena_info.enabled`, on; `towns.arena_info.popup_on_enter`, on: "Show
  the list in the arena's menu"). While you are in a town's arena menu, a *Tournaments* panel beside the menu lists the
  towns holding a tournament: the town you are in first, "(you are here)", when it holds one, then the others nearest
  first. Each row has the travel time at your party's current speed and the prize, for example "Sargot, about 1.5 days
  away" and "Prize: Vlandian Banded Mail", and a *Track* button that marks the town on the campaign map with the
  game's own tracker (the mark the encyclopedia's *Track* sets). Track as many towns as you like; a tracked town's
  button says *Untrack* and removes the mark. A message confirms either. Hovering a row adds the exact time ("1 day 5
  hours away at your party's current speed."), when the tournament ends ("in about 12 days" while
  `towns.tournaments.enabled` is on, else "within 12 days, perhaps sooner"), "It may be over before you get there."
  when the trip is longer than the days it has left, and the town's realm and whether you are at war with it. The
  line under the title counts the other towns and the tracked ones. The panel takes no keyboard and only the clicks
  on itself, so the arena's options (the tournament, practice, the leaderboard, *Back to town center*) work as usual
  while it is up; it steps aside while the leaderboard, the encyclopedia, the Esc menu or another of the game's
  windows is open. Its
  *Hide* button hides it, and the arena's *Tournaments elsewhere (N)* option, just above *Back to town center*, shows
  or hides it (N counts the other towns); that choice lasts until you load a save, start a campaign or rejoin. With
  `popup_on_enter` off the panel starts hidden and the option shows it. (Until 1.4.0 the list was a popup on *Go to
  the arena* that tracked one town per opening.)
  Travel time is the game's own reckoning, as in its "distance by time" texts: the path distance between the two
  towns over the party's speed, rounded up to the hour. Lines show hours under a day and half days beyond; when the
  party's speed is unknown they show the map distance ("152 map units away").
- **Development on the map** (`towns.development.nameplate`, on). Town and castle names on the campaign map show
  the development, the number of building levels completed beyond the levels every town or castle starts with:
  "Pravend [12]". Daily projects (the town's "daily" defaults) don't count. The Governance window's *Development*
  section lists the buildings behind the number.
- **Culture off the map, into the town windows** (`culture.nameplate.on_map`, now **off** by default; named `culture.nameplate.enabled` in 1.1.0). The culture
  mixture shows in the Governance window's *Culture* section (shares as meters, the culture the settlement shows,
  its builders, the realm's culture and tenure, the last day's movement, the notables by culture) and as a
  *Culture* row in the game's Manage town screen (leading culture and its share; the tooltip lists the mixture).
  Switch the setting on to have the mixture on the map's names again.

## Where each part runs

- Tournaments: `SnsTournamentModel` (a `TournamentModel` decorator) is registered everywhere, but only the authority
  uses it: Coop v0.1.8 runs `TournamentCampaignBehavior` on the server only (`DisableTournamentCampaignBehavior`).
- Tournament list: UI only, on every machine with a player (single-player or a Coop client; not Coop's server
  window). `ArenaPanel` (`Features/Towns/ArenaPanel.cs`) adds its own Gauntlet layer (movie `SnsArenaPanel`, mouse
  only) to the map screen while the `town_arena` menu is open and removes it as soon as it is not, checked every frame.
  Its order, 95, puts it above the map's town and party names (90) and below the menu (100); `ArenaInfoBehavior` (`Features/Towns/ArenaInfoFeature.cs`) adds the arena option at session launch.
  Ordering and wording in `Core/Towns/ArenaList.cs`. No Harmony patch. It reads the tournament list and changes only
  the player's own map tracker.
- Development: computed from `Town.Buildings` on every machine with a player (`DevelopmentBehavior`, display only).
- Culture section and Manage town row: every machine with a player, from its own replayed culture mixture.

## How state reaches both players

- Tournaments: the server creates and resolves them; Coop broadcasts the server's full tournament list to players
  each time one is added or removed (`TournamentStateSyncHandler`), so both players see the same tournaments.
  Coop also keeps a town's tournament open while a player fights in it.
- Tournament list: each player's game reads its own copy of the tournament list (`TournamentManager`), which
  Coop v0.1.8 keeps current: `TournamentStateSyncHandler` sends the server's full list (town, prize, start time,
  mode) when a player's campaign is ready and whenever a tournament is added or removed, its prize changes or a
  leaderboard changes, and the player's game reconciles its copy (ended tournaments removed, new ones added, prize
  and start time updated). A prize the player's game can't resolve shows as "not announced yet". Distances and
  speeds are each player's own party's. The map tracker isn't shared (Coop has no handling for it): each player's
  marks are their own.
- Development: built from `Building.CurrentLevel`, which Coop synchronises, so both players read the same number.
  The snapshot is republished daily, when a building's level changes and when a session starts.
- Culture: unchanged (replayed deterministically on every machine; see culture.md).

## Save safety

Nothing of the mod's is saved. Switching any of these off returns to vanilla behaviour at once; the names recompose
on their next refresh. A town tracked from the tournament list is the game's own tracking
(`Campaign.VisualTrackerManager`, part of the game's save data, vanilla types only), so in single-player it stays
marked in later saves, also after removing the mod, like a town tracked from the encyclopedia; untrack it from the
list, the map or the encyclopedia. In co-op the players' games don't save (Coop's server does), so a player's marks
last until they leave the session. Whether the panel is shown or hidden isn't saved: it lasts the session.

## Co-op risks and limits

- More tournaments mean more of Coop's tournament snapshots (one per tournament added or removed, about seven a day
  across the map). Each is small.
- Tournaments that began on the same day end on the same day, so towns can drift into the same 16-day cycle and
  lack a tournament for the same day.
- The nameplate composition (development, culture) runs on the game's nameplate worker threads; it reads immutable
  snapshots and never touches campaign objects there.
- The tournament list on a player's game is as current as Coop's last tournament snapshot (one is sent on every
  change), so a tournament that has just ended may still be listed for a moment; tracking its town still works.
- Map marks set from the list belong to one player's game and aren't in the server's save: after rejoining, track
  again.
- `towns.arena_info.*` are campaign settings like the rest of the Towns area, so in co-op both players get the
  host's values; a player who doesn't want the panel hides it with its *Hide* button, for the session.
- Travel time is an estimate at the party's current speed, as the game's own texts estimate it: a bigger party,
  night, terrain or a sea crossing change it on the way.

## Playtest checklist

1. Start a campaign, wait two days, visit three towns: each has a tournament in its arena menu.
2. On the map, town and castle names show "[N]". Finish a building project in a town you own: the number rises by
   one on the same day.
3. Open the Governance window in a town: *Development* lists the buildings; *Culture* shows the mixture.
4. Open Manage town: the *Culture* row is there; its tooltip lists the shares.
5. Co-op: both players see the same tournaments and the same development numbers.
6. In a town, choose *Go to the arena*: the panel appears beside the menu with this town first, "(you are here)", if
   it holds a tournament, then the other towns nearest first, each with its travel time and prize. Hover a row: the
   exact time, when the tournament ends, the town's realm. Rows fit; nothing is cut off; the panel doesn't cover the
   menu.
7. Press *Track* on two towns: a green "Tracking <town> on the map: ..." for each, both marked on the map at once as
   when tracked from the encyclopedia, and their buttons say *Untrack*. Press *Untrack* on one: "Stopped tracking
   <town> on the map." and only its mark is gone.
8. With the panel up, use the arena's options: open the leaderboard (the panel steps aside and comes back when it
   closes), join the tournament or a practice fight and come back (the panel is there), *Back to town center* (the
   panel goes). *Hide* hides it; *Tournaments elsewhere (N)* shows it again, and N counts the other towns.
9. `towns.arena_info.popup_on_enter` off: the panel starts hidden; the option shows it. `towns.arena_info.enabled`
   off: no panel and no option.
10. Co-op: both players' lists show the same towns and prizes, each from their own town with their own travel times;
    a town one player tracks isn't marked on the other's map.

## Decisions

- TW1: Arenas "running constantly" = the vanilla 15-day tournament with no early end and an immediate restart, so
  the arena always has prizes and fights and the tournament length stays vanilla.
- TW2: Development counts completed levels beyond the start level, not the levels themselves, so a fresh castle
  reads [0] and the number grows only through projects the owners finished.
- TW3: Culture leaves the map's names by default (the user asked for it in the town windows) but the setting stays,
  for players who liked it there.
- TW5 (retired in 1.4.0 by TW11): The tournament list popped up on the player's own choice of *Go to the arena* (the
  game's option-selected event), not when the arena's menu opens: the game reopens a menu after every fight,
  tournament round, conversation, refresh and load, which would bring the list back again and again. A once-per-visit
  gate backs this up; the arena option reopens the list at will.
- TW6: Distance is travel time at the party's current speed, computed as the game's own "distance by time" texts do
  (path distance between the two towns over the speed, rounded up to the hour, the distance the arena master's
  "tournament soon" uses); half days on the lines, days and hours in the tooltip, map units only when the speed is
  unknown. Nearest first.
- TW7: Tracking uses the game's own map tracker exactly as the encyclopedia's and the map's *Track* and *Untrack* do
  (add it when untracked, a normal removal when tracked), so the mark looks like the game's and can be removed
  anywhere. The tracker counts its trackers and a normal removal takes one off, so a town a quest also tracks stays
  marked; the message says so. Local to each player in co-op.
- TW8: The town you are in is listed first, "(you are here)", and can only be untracked; the option's number counts
  only the other towns. (Until 1.4.0 the popup also counted only them, so it didn't pop up when there was nowhere else
  to go, and the option was greyed out then; TW11, TW13.)
- TW9 (retired in 1.4.0 by TW11 and TW12): The game's own selection popup, one pick, with text-only two-line rows (a
  picture slot would leave too little width for "Town, about 1.5 days away (tracked)"); the details go in each row's
  tooltip. The option sits just above *Back to town center* with the game's leaderboard icon.
- TW10: Two on/off settings in the Towns area, campaign settings like the rest of the area (the host's values apply
  in co-op), and no number to adjust: the list shows facts and changes nothing in the campaign.
- TW11 (1.4.0): The list is a panel beside the arena's menu, in its own layer that takes only the mouse over itself,
  so the menu keeps its options and the keyboard; the user found the popup locked them out of everything else. Shown
  whenever the arena's menu is open until the player hides it (for the session); it steps aside while the Esc menu, the
  encyclopedia or one of the game's windows over the menu is open. `popup_on_enter` keeps its key and default, now "Show the list in
  the arena's menu".
- TW12 (1.4.0): Every row has its own *Track* / *Untrack* button, so any number of towns can be tracked at once (the
  user: the popup tracked only one town at a time).
- TW13 (1.4.0): *Tournaments elsewhere (N)* shows or hides the panel and is never greyed out; with no other town
  holding a tournament the panel says so.
