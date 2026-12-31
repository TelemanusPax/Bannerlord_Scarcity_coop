# The Merchant's Guild (1.11.0, travelling since 1.16.0)

Settings area "Merchant's Guild" (`guild.*`). Code: `Features/Guild/` (`GuildFeature`, `GuildTravel`,
`GuildCaravanView`), `Core/Guild/` (`GuildStock`, `GuildRoute`). It uses the game's own menus and trade screen. Decisions MG1-MG8.

- **The place.** Story campaigns: `tutorial_training_field`, renamed at every load, with *Visit the Merchant's Guild* in its
  menu. Without StoryMode (sandbox, every co-op campaign): the mod's own settlement `sns_merchants_guild`, made
  in `Feature.OnRegisterObjects` at every start and load on every machine, whatever the settings say. It has the Retreat's
  component, the only kind of place that is neither town, village nor hideout and can be saved. `Settlement.IsVisible`
  follows `guild.enabled` and is set by the authority only.
- **The round (1.16.0).** `GuildRoute` has the sixteen towns and works out from the date where the Guild is: at a stop, or so far along
  the road to the next. `GuildTravel` finds the roads once per campaign with the map's own path finder (about 1,370 of the map's units, 67 days
  a round), puts the camp 3.5 or more from a town's gate, and moves the place on every machine; the two position fields are written
  directly, because Coop takes a call of their setters for a change to send. Nothing is sent or saved. `guild.travels` off: 480, 290 as before.
- **What you see.** `GuildCaravanView`: the camp's tents while it rests; on the road two riders, five pack animals and two wagons,
  drawn by each machine for itself. `GuildNameplatePatch` lets the name go with it. `sns_guild_ask` in every town's menu says where it is.
- **The menus.** `GuildEncounterMenuModel` answers `sns_guild` where the game would open the Retreat's menu. Counters, then
  *Everything* or a culture. Leaving goes through the Retreat's own method, which Coop turns into a request to its server.
- **The goods.** `GuildStock.IsSold` picks from the game's item list at session start; the log says how many
  ("[guild] the store has 1117 items ..."). Banners since 1.16.0 (MG8). 1,000 of each lie out, afresh at every visit.
- **The trade.** `GuildStore.Open` sets up the game's trade screen itself, with `GuildPrices` as the market and `GuildMerchant`
  as the other side, which has no purse. `GuildTradePlacePatch` makes that trade name no settlement, which is what lets Coop
  carry it (DECISIONS MG6): the buyer's game sends the goods and the sum, and the server checks the gold and changes the
  party's baggage, purse and any gear put on in the screen.

**Without the mod:** a save that holds the Guild's place refers to an object only this mod makes. See COMPATIBILITY.md,
"The Merchant's Guild".
