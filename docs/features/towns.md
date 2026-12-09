# Towns: tournaments everywhere, development on the map, culture in the town windows

Lead-owned items from the second feature list (Imp #1, Imp #2 and "City Upgrades aka Projects ... visible counter or
icon that can be seen on the world map"). Settings area "Towns" (`towns.*`), plus `culture.nameplate.on_map`.

## Features and settings

- **A tournament in every town** (`towns.tournaments.enabled`, on). Vanilla ends a tournament at random from day 10
  and at the latest on day 15, then waits until 15 days after it began before a new one may start, by chance. With
  this on, a tournament runs its full 15 days and a new one starts the next day (`towns.tournaments.start_chance`,
  1 = always; lower it for a gap). Besieged towns and towns in revolt keep vanilla's chance (none).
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
- Development: computed from `Town.Buildings` on every machine with a player (`DevelopmentBehavior`, display only).
- Culture section and Manage town row: every machine with a player, from its own replayed culture mixture.

## How state reaches both players

- Tournaments: the server creates and resolves them; Coop broadcasts the server's full tournament list to players
  each time one is added or removed (`TournamentStateSyncHandler`), so both players see the same tournaments.
  Coop also keeps a town's tournament open while a player fights in it.
- Development: built from `Building.CurrentLevel`, which Coop synchronises, so both players read the same number.
  The snapshot is republished daily, when a building's level changes and when a session starts.
- Culture: unchanged (replayed deterministically on every machine; see culture.md).

## Save safety

Nothing is saved. Switching any of these off returns to vanilla behaviour at once; the names recompose on their
next refresh.

## Co-op risks and limits

- More tournaments mean more of Coop's tournament snapshots (one per tournament added or removed, about seven a day
  across the map). Each is small.
- Tournaments that began on the same day end on the same day, so towns can drift into the same 16-day cycle and
  lack a tournament for the same day.
- The nameplate composition (development, culture) runs on the game's nameplate worker threads; it reads immutable
  snapshots and never touches campaign objects there.

## Playtest checklist

1. Start a campaign, wait two days, visit three towns: each has a tournament in its arena menu.
2. On the map, town and castle names show "[N]". Finish a building project in a town you own: the number rises by
   one on the same day.
3. Open the Governance window in a town: *Development* lists the buildings; *Culture* shows the mixture.
4. Open Manage town: the *Culture* row is there; its tooltip lists the shares.
5. Co-op: both players see the same tournaments and the same development numbers.

## Decisions

- TW1: Arenas "running constantly" = the vanilla 15-day tournament with no early end and an immediate restart, so
  the arena always has prizes and fights and the tournament length stays vanilla.
- TW2: Development counts completed levels beyond the start level, not the levels themselves, so a fresh castle
  reads [0] and the number grows only through projects the owners finished.
- TW3: Culture leaves the map's names by default (the user asked for it in the town windows) but the setting stays,
  for players who liked it there.
