# Towns: tournaments everywhere, three prizes and bigger bets, the arena's tournament list, trade tips, development on the map, culture in the town windows

Lead-owned items from the second feature list (Imp #1, Imp #2 and "City Upgrades aka Projects ... visible counter or
icon that can be seen on the world map"), and the tournament list at the arena ("EZ Arena Info": where the active
arenas are, without talking to the tournament master). Settings area "Towns" (`towns.*`), plus
`culture.nameplate.on_map`. 1.5.0 adds three prizes per tournament, bigger tournament bets and trade tips in town
markets (DECISIONS TW14-TW16), and player duels in co-op tournaments (DECISIONS CO30, described in coop.md).

## Features and settings

- **A tournament in every town** (`towns.tournaments.enabled`, on). Vanilla ends a tournament at random from day 10
  and at the latest on day 15, then waits until 15 days after it began before a new one may start, by chance. With
  this on, a tournament runs its full 15 days and a new one starts the next day (`towns.tournaments.start_chance`,
  1 = always; lower it for a gap). Besieged towns and towns in revolt keep vanilla's chance (none).
- **Three tournament prizes** (`towns.tournament_prizes.enabled`, on; 1.5.0, DECISIONS TW14). A tournament awards an
  armour piece (head, body, leg or hand armour, or a cape), a weapon and a standard instead of one prize. The game's
  own prize is one of the three. The other two come from the pool the game drew its prize from (the elite pool of a
  big tournament if it holds the prize, else the regular one), each at about the same relative value in its own kind:
  the item at the prize's place in that kind's list sorted by value, within a window a quarter of the list wide,
  picked by a hash of the town and the game's prize, so every machine gets the same three. The elite pool holds no
  standards, so a big tournament's standard comes from the upper half of the regular pool. When the game draws a
  prize of another kind (a horse), it becomes armour or a weapon at the same relative value. The winner's party gets
  all three when a human player leads it (a companion of yours who wins counts): the game gives its prize as usual
  and the other two are added to the party's inventory, with a green "Tournament prizes: you also receive A and B."
  in single-player. An AI winner keeps the game's single prize. The arena's menu, the arena panel ("Prizes: A, B and
  C") and the tournament screen's prize line name all three (the picture stays the game's prize), and the rewards
  list at the end shows the two extras under the game's prize when you win. In co-op, Coop's tournament menu names
  all three too (since 1.8.0; before, it named the game's one). `sns.status`: "armour, weapon and standard for each tournament; e.g. <town>: A, B and C (the game
  drew X)".
- **Bigger tournament bets** (`towns.tournament_bets.enabled`, on; `towns.tournament_bets.mult`, 15, 1-50; 1.5.0,
  DECISIONS TW15). The most you can bet on yourself per round is 15 times the game's: 2,250 denars instead of 150,
  4,500 with Deep Pockets instead of 300. The stake, the total over the tournament's rounds, grows by the same factor.
  `sns.status`: "maximum bet per round x15 (2250 denars before perks)".
- **Player duels in co-op tournaments** (`towns.tournament_duels.enabled`, on; 1.5.0, DECISIONS CO30). When two or
  more players enter the same tournament, round one is fought one against one and the players are drawn against
  each other, so the tournament opens with a live duel. It is a tournament duel, not one you can challenge anywhere;
  coop.md says why. Single-player tournaments are unchanged.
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
- **Trade tips in town markets** (`towns.trade_panel.enabled`, on; 1.5.0, DECISIONS TW16). While you trade in a
  town's market, a *Trade tips* panel at the top centre of the trade screen, between the two item lists, lists the
  goods on sale here that sell for more in another town, by the prices you have heard: the game's trade rumours, the
  lines its item tooltips show under "Trade rumors" (the game records them in the towns you visit, and each lasts 10
  days).
  Nothing new is revealed; the panel does the sums. Only trade goods in stock with a price count, and each town's
  newest rumour. Best first: the most profit on what you can afford now (your gold, counting the deals already on the
  screen, up to the stock), then the most profit per item, then the name. The line under the title gives your Trade
  skill and how many other towns you have heard prices from ("Trade 30. Best buys here, by the prices you heard in 4
  other towns."), or that you have heard none yet, or that nothing here sells for more in those towns. Detail grows
  with Trade, one step every `towns.trade_panel.skill_step` (25) points, up to four, and each step also lists 2 more
  goods (`towns.trade_panel.rows`, 3, at any skill; 11 at Trade 100):
  - any skill: the good and the best town to sell it in ("Velvet: sell in Danustica"), "Sells for more there than it
    costs here.";
  - Trade 25: the profit per item with both prices ("+45 each: buy for 120, sell for 165.");
  - Trade 50: how many you can afford and the profit on them ("You can afford 12 of 20: about +540 in all.");
  - Trade 75: the second-best town ("Also Lageta: +30 each.", or "No second town pays more.");
  - Trade 100: how old the price is and how far the town is at your party's speed ("Heard 3 days ago, about 1.5
    days away.").

  `skill_step` 0 shows everything at any skill. The title's tooltip lists the steps and warns that prices move as you
  buy and sell, so totals are estimates at today's prices. *Hide* folds the panel to its title bar and *Show* opens it
  again; that choice lasts until you load a save, start a campaign or leave, and `towns.trade_panel.open` (on) decides
  how it starts. The panel takes only the clicks on itself, so the trade screen keeps its keyboard and every other
  click, and it steps aside while an item's tooltip or the item preview is open, since it would cover them. A list
  longer than the panel's maximum height scrolls. Not shown in villages (no rumours there) or on any other inventory
  screen.
  `sns.status`: "trade tips in town markets: 3 goods at Trade 0, one more figure every 25 Trade, up to 11 goods".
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
  uses it: Coop runs `TournamentCampaignBehavior` on the server only (`DisableTournamentCampaignBehavior`).
- Tournament list: UI only, on every machine with a player (single-player or a Coop client; not Coop's server
  window). `ArenaPanel` (`Features/Towns/ArenaPanel.cs`) adds its own Gauntlet layer (movie `SnsArenaPanel`, mouse
  only) to the map screen while the `town_arena` menu is open and removes it as soon as it is not, checked every frame.
  Its order, 95, puts it above the map's town and party names (90) and below the menu (100); `ArenaInfoBehavior` (`Features/Towns/ArenaInfoFeature.cs`) adds the arena option at session launch.
  Ordering and wording in `Core/Towns/ArenaList.cs`. No Harmony patch. It reads the tournament list and changes only
  the player's own map tracker.
- Three prizes (1.5.0): the set is computed on every machine from the town and the game's prize (`TournamentPrizeSet`
  in `Features/Towns/TournamentRewardsFeature.cs`, the choice in `Core/Towns/TournamentPrizes.cs`; integer and string
  arithmetic only, cached). A postfix on the game's private `FightTournamentGame.GetTournamentPrize` swaps a drawn
  horse wherever the game draws a prize, with the same answer everywhere. The two extras are added on the authority
  only (single-player or Coop's server) by a `TournamentFinished` listener (`TournamentPrizesBehavior`). The names
  are patched into `FightTournamentGame.GetMenuText`, `TournamentVM.RefreshValues` and `TournamentVM.OnTournamentEnd`
  on every machine with a player, and, with Coop, into Coop's `TournamentUIController.GetPreparationPrizeName` (found
  by reflection). The town is the one the player is in: until 1.8.0 it was looked up by the id Coop passes, which is
  Coop's own (`Town_...`) and no settlement's, so the menu kept naming one prize.
- Bets (1.5.0): one postfix on `TournamentBehavior.GetMaximumBet`, on every machine: the bet screen, its description
  and Coop's server-side bet check all read it.
- Trade tips (1.5.0): UI only, on every machine with a player. `TradePanel` (`Features/Towns/TradePanel.cs`) adds its
  own Gauntlet layer (movie `SnsTradePanel`, mouse only) to the trade screen while you trade in a town's market and
  removes it as soon as you don't, checked every frame; it reads the market, your gold and the rumours again every
  0.4 s. Its order, 16, puts it just above the trade screen's layer (15) and below the game's popups and tooltips.
  Sums and wording in `Core/Towns/TradeAdvice.cs`. No Harmony patch; to step aside for item tooltips it reads two
  private fields of the game's inventory screen by reflection. It changes nothing. If it fails, it is logged and
  dropped until the next campaign, and the trade screen carries on.
- Duels (1.5.0): a prefix on `TournamentBehavior.FillParticipants`, acting on the authority only (single-player or
  Coop's server, where the bracket is drawn); see coop.md.
- Development: computed from `Town.Buildings` on every machine with a player (`DevelopmentBehavior`, display only).
- Culture section and Manage town row: every machine with a player, from its own replayed culture mixture.

## How state reaches both players

- Tournaments: the server creates and resolves them; Coop broadcasts the server's full tournament list to players
  each time one is added or removed (`TournamentStateSyncHandler`), so both players see the same tournaments.
  Coop also keeps a town's tournament open while a player fights in it.
- Tournament list: each player's game reads its own copy of the tournament list (`TournamentManager`), which
  Coop keeps current: `TournamentStateSyncHandler` sends the server's full list (town, prize, start time,
  mode) when a player's campaign is ready and whenever a tournament is added or removed, its prize changes or a
  leaderboard changes, and the player's game reconciles its copy (ended tournaments removed, new ones added, prize
  and start time updated). A prize the player's game can't resolve shows as "not announced yet". Distances and
  speeds are each player's own party's. The map tracker isn't shared (Coop has no handling for it): each player's
  marks are their own.
- Three prizes (1.5.0): nothing of ours is sent. Each machine computes the set from the town and the game's prize,
  which Coop sends with the tournament list, so both players see the same three names. The extras are added to the
  winner's party on the server, and Coop sends roster changes made on its server to the players: the extras reach a
  co-op winner when someone leaves the finished tournament (DECISIONS TW14).
- Bets (1.5.0): Coop's server checks each bet against the same method, with the host's setting, so the screen and
  the check agree.
- Trade tips (1.5.0): nothing is sent. Coop keeps each player's trade rumours on that player's own game, so
  each player's tips come from the towns that player has visited, with their own gold, Trade skill and party speed.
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

1.5.0's prizes, bets, trade tips and duels save nothing either (the prize behaviour's save data is empty): the prize
set follows from the town and the game's prize, the tips from the market and the rumours, and the trade tips' *Hide*
/ *Show* choice lasts the session, like the arena panel's. A campaign saved with 1.4.0 loads as before. A
tournament in it whose prize the game drew earlier as a horse keeps that horse as one of the three (in the armour
or weapon place), and the other two are added.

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
- Three prizes (1.5.0): the extras for a co-op winner depend on Coop raising the game's `TournamentFinished` event on
  its server after a shared tournament, as its source shows (Coop adds the game's prize itself, then raises the
  event); not yet seen in a co-op tournament. They would be lost only if the server stopped before someone left the
  finished tournament. If Coop's `TournamentUIController.GetPreparationPrizeName` isn't found (log: "towns: Coop's
  TournamentUIController.GetPreparationPrizeName not found; Coop's tournament menu names one prize."), Coop's
  tournament menu names one prize; the prizes themselves don't change. An AI winner, or a party not led by a player,
  gets the game's prize only.
- Bets (1.5.0): the screen and Coop's server check must agree on the maximum, which the host's settings (sent with
  the save) ensure.
- Trade tips (1.5.0): to step aside for item tooltips the panel reads two private fields of the game's inventory
  screen (`SPInventoryVM._selectedItem`, `GauntletInventoryScreen._dataSource`); if a game update renames them, the
  panel no longer steps aside and may cover a tooltip. Totals are estimates: prices move as you buy and sell, and a
  rumour may be up to 10 days old.
- Duels (1.5.0): see coop.md.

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
11. (1.5.0) The arena's menu and the panel name three prizes ("Prizes: A, B and C"): an armour piece, a weapon and a
    standard, the game's prize among them. Win a tournament: the rewards list shows the two extras under the game's
    prize, a green "Tournament prizes: you also receive A and B." appears, and all three are in your inventory. When
    an AI hero wins, no extras (the log has no "Tournament prizes:" line).
12. (1.5.0) Bet on yourself in a round: up to 2,250 denars (4,500 with Deep Pockets). `towns.tournament_bets.enabled`
    off: 150 again.
13. (1.5.0) Visit two or three towns, then trade in a town's market: the *Trade tips* panel shows between the two item
    lists, with three goods and where to sell them at low Trade. Hover an item: the panel steps aside until the
    tooltip closes. *Hide* folds it to its title bar until you load or leave. With `towns.trade_panel.skill_step` 0:
    every figure and 11 goods. A village's market: no panel.
14. (1.5.0) Co-op: both players see the same three prizes. A player who wins gets the two extras after the
    tournament (once someone has left it). Bets go up to 2,250 on both games. Each player's trade tips come from the
    towns that player visited.
15. (1.5.0) Co-op: both players enter the same tournament: round one is one against one and the two players meet in
    the first match (coop.md has the details).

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
- TW14 (1.5.0): Three prizes, an armour piece, a weapon and a standard, all from the game's own prize pool at the
  same relative value as the game's prize, which is one of the three (a drawn horse is swapped for armour or a
  weapon). The user asked for one armour piece, one weapon and one standard instead of one reward, with no change to
  loot value and the same loot pool. The set follows from the town and the game's prize, so every machine computes
  the same items and nothing is saved. Only a human player's party gets the extras; AI winners keep one prize.
- TW15 (1.5.0): The maximum bet per round is 15 times the game's (2,250 denars, 4,500 with Deep Pockets), as the user
  asked (stake and maximum bet 15 times); the stake, the total over the rounds, grows with it. One postfix on
  `TournamentBehavior.GetMaximumBet`, which the game, its screen and Coop's server all read, so co-op works with the
  host's setting.
- TW16 (1.5.0): A trade tips panel in town markets, from the prices you have heard only (the game's trade rumours,
  the ones its item tooltips show), so nothing new is revealed; the user asked for a menu of the items that would
  yield the highest profit sold in another town, scaling with Trade and only consolidating what the player already
  knows. Best profit in all first, given your gold now. One step of detail every 25 Trade, each also listing 2 more
  goods. It steps aside for item tooltips, since it would cover them, and its *Hide* choice lasts the session.
  Towns only: villages have no rumours. In co-op each player's rumours stay on their own game, so each sees their
  own tips.
- CO30 (1.5.0): Player duels in co-op tournaments; the decision and its reasons are in coop.md.
