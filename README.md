# Scarcity & Steel

A Mount & Blade II: Bannerlord overhaul for a two-player campaign with the Bannerlord Coop mod. Soldiers are
precious and defeat is costly; logistics and armour matter; the AI campaigns like a real commander. Every feature has
its own on/off switch, and every number can be changed (the defaults are the design values).

- **Game:** Bannerlord **v1.5.7** (Steam). The War Sails DLC must be disabled (Coop doesn't support it).
- **Co-op:** Bannerlord Coop **v0.1.8** (optional: the mod also works in single-player, with Coop enabled or not).
  The mod counts a game as co-op only while a Coop session runs. For pure single-player play, switching Coop off is
  still recommended: once you host or join, Coop's own patches stay active until the game closes.
- **No other mods needed.** Harmony is bundled; it doesn't use ButterLib, UIExtenderEx or MCM. Only official
  TaleWorlds modules are dependencies.

## Install

- **The setup.** `ScarcityAndSteel-Setup.exe` installs Scarcity & Steel and Coop, checks everything else and starts
  the game for co-op ([below](#co-op-setup)). It is how the mod is shared: there is no Workshop item, and each update
  comes as a new setup exe.
- **Manual:** copy the `ScarcityAndSteel` module folder into
  `steamapps\common\Mount & Blade II Bannerlord\Modules`.

For single-player, enable **Scarcity & Steel** in the launcher's Singleplayer → Mods tab (setup starts co-op games
itself). Required: Native, SandBoxCore and
Sandbox. Optional: StoryMode and CustomBattle. Coop is needed only for co-op.

The launcher may ask you to confirm before "loading unverified code". It does this for every mod that contains code
(Coop included), because the Steam version of the game has no mod verifier.

## Co-op setup

`ScarcityAndSteel-Setup.exe` gets one PC ready for co-op. The host sends their copy to the friend, and both run that
same file: it carries Scarcity & Steel inside it, and its first line shows the **mod build**, which must match on
both PCs. Each run:

1. **Checks** Steam, the game (the Steam version, v1.5.7), Bannerlord Coop (v0.1.8) and Scarcity & Steel. An
   installed Coop or Scarcity & Steel passes only if every file matches, so a partial or different copy is caught too.
2. **Fixes what it can**, after asking: it starts Steam; downloads Coop v0.1.8 from the Coop team's GitHub release and
   checks it against the release's SHA-256; installs Coop into the game's `Modules\Coop` and Scarcity & Steel into
   `Modules\ScarcityAndSteel`; and removes the "downloaded from the internet" block from their files. A module
   folder it replaces is first copied to `%LOCALAPPDATA%\ScarcityAndSteelSetup\backup`. If the game is under
   `Program Files`, Windows asks for administrator rights for this step only.
3. **Lists what only you can do** and checks again when you press Enter: close the game; unsubscribe from a Steam
   Workshop copy of Coop or Scarcity & Steel, because the game would find two copies (setup opens the Workshop page);
   or bring the game to v1.5.7 in Steam.
4. **Starts the game** once everything passes. You choose host or join. Setup starts Bannerlord with exactly `Native,
   SandBoxCore, Sandbox, StoryMode, CustomBattle, Coop, ScarcityAndSteel`, whatever the launcher has ticked (it
   doesn't change the launcher's list), and prints the steps for hosting or joining. Hosting starts Coop's server
   from inside the game, so there is no separate server to set up.

Start co-op through setup each time; it checks again first. Run it as yourself, not with "Run as administrator": it
asks for administrator rights itself when it needs them, and it won't start Steam or the game as administrator.
Windows may warn that it protected your PC from an unrecognised app, because the exe isn't signed: choose More info →
Run anyway. Its log is `%LOCALAPPDATA%\ScarcityAndSteelSetup\setup.log`. `ScarcityAndSteel-Setup.exe --check` only
checks (exit code 0 means ready), and `--help` lists the other options.

## Load order

Scarcity & Steel declares Coop as an **optional dependency**, so the launcher always puts it **after Coop** when both
are enabled, and loads it on its own when Coop is off. A typical co-op list:

`Native, SandBoxCore, Sandbox, StoryMode, CustomBattle, Coop, Scarcity & Steel`

Loading after Coop means Coop's patches are in place before ours. All our changes either decorate the game's own
calculation models or patch vanilla methods that Coop still runs, so neither mod depends on running first. Coop
requires the **same module list in the same order** on every machine.

## Co-op

- Both players install the same version of Scarcity & Steel and enable the same modules in the same order. The
  [co-op setup](#co-op-setup) does both.
- **The host's settings apply to everyone.** Each campaign carries its own copy of the settings in the save. The
  host's server creates or loads the campaign, and every player who joins gets the server's save. When you join,
  the mod shows the settings' fingerprint; if your own local defaults differ, a yellow note says how many values
  differ (your personal Interface settings don't count). Clients can't change campaign settings. To change them, the
  host loads the campaign in single-player (Coop can stay enabled), changes them and saves, then hosts that save
  again (untested so far). New campaigns take the main menu's *Scarcity & Steel* settings (or `settings.ini`).
- **Hosting:** the normal way is **Host Co-op Sandbox** from the game's main menu (Steam). Coop then starts its
  server process with the host's own module list, so there is nothing extra to install.
  [COMPATIBILITY.md](COMPATIBILITY.md#hosting) has the steps.
- **Dedicated server: untested.** Coop's standalone dedicated server is a separate program. Its port to game v1.5.x
  is still in progress, and the TaleWorlds dedicated server runs on .NET 8 from game v1.5.6. Scarcity & Steel is
  untested there. If you try it anyway (untested): copy the module folder into the server's
  `DedicatedServer\engine\Modules` and add `ScarcityAndSteel` after `Coop` in the module list in
  `server-config.json`.
- What runs where, how each feature's state reaches both players, save safety and known co-op limits:
  [COMPATIBILITY.md](COMPATIBILITY.md). The first-session checklist: [PLAYTEST.md](PLAYTEST.md).

## Features

<!-- FEATURES:BEGIN -->
Every feature can be switched off and every number changed. On the campaign map, Ctrl+F10 opens the settings screen
(also in the Esc menu as *Scarcity & Steel*). The hotkeys work on the campaign map only (Ctrl+F11 also in the party
screen); on the main menu, use the *Scarcity & Steel* entry, which edits your defaults for new campaigns. Setting
keys are shown in `code`; the full list is under [Settings](#settings). Nothing has been tested in a real co-op
session yet ([COMPATIBILITY.md](COMPATIBILITY.md#testing-status)).

### 1. Recruitment scarcity

- **Slow refill:** an empty recruit slot at a notable takes 63 days on average to refill, in every realm
  (`recruit.slow_refill.days_per_recruit`).
- **No free troops for the AI** once the campaign has started (`recruit.no_spawn.enabled`): a new or defeated lord's
  party starts with only the lord, garrisons get no free daily troops, rebels and minor factions get no free
  soldiers, and new vassals get no troops. Starting armies and garrisons are vanilla. Bandits, caravans, villagers
  and militia are unchanged.
- **Rare mercenaries:** a fresh tavern group appears a quarter as often, at half the size
  (`recruit.mercenaries.chance_mult`, `recruit.mercenaries.count_mult`).
- **Recruiting rights** (`recruit.rights.*`): recruiting in someone else's town or village needs its lord's goodwill.
  Relation 10 or more: free. From −10 to 9: you pay the lord a fee of 100% of the recruit's price. Below −10, or at
  war: refused. Your own fiefs: always. Players need clan tier 2 to recruit from towns and villages at all. AI lords
  follow the same rules.
- **Between the two co-op players:** *Ask {lord} for recruiting rights* in a town or village menu sends the other
  player a request. They answer in a pop-up, in their fief's menu, or by typing `!grant`, `!refuse` or `!withdraw` in
  a direct chat. Until they answer, `recruit.rights.partner_policy` decides (default: by relation, as with an AI
  lord).

### 2. Campaign AI and captivity

- **Vassals stay together in war** (`ai.cohesion.*`): AI lords of kingdoms at war avoid places where they would be
  outnumbered or alone in enemy land, prefer contested places where friends are, and regroup with a friendly lord
  when caught alone.
- **A front line** (`ai.frontline.*`): lords ride to defend their raided villages and patrol near the border.
- **Small parties** (under 50 healthy troops, `ai.small_party.threshold`) stay out of enemy land unless a friendly
  army or a bigger party is near, and trail a nearby friendly army without joining it.
- Gathering armies, peacetime and players' parties are left to the game.
- **Captivity:** lords' ransoms ×5 (`captivity.ransom.mult`). Captured lords escape 3 times more slowly when held in a
  party and 10 times more slowly in a dungeon (`captivity.escape.party_mult`, `captivity.escape.dungeon_mult`).
  Players' own characters keep the usual ransom and escape as usual.

Together with no free troops, slow refills and expensive upgrades, a defeat is crippling.

### 3. Arrow logistics

- **Ammunition Supplies** is a new trade good, sold cheaply in town markets. One crate gives 5 ranged troops a full
  load (`ammo.troops_per_supply`).
- Your ranged troops go into battle with arrows, bolts and stones in proportion to your crates (crates × 5 ÷ ranged
  troops, at most 100%). With none, their quivers are empty. Parties without supplies (bandits, caravans, garrisons)
  carry full quivers (`ammo.unsupplied_percent`). Troops' throwing weapons only with `ammo.thrown`.
- **Your heroes too** (`ammo.heroes.*`): you and your companions draw on the crates first, javelins and throwing axes
  included (`ammo.heroes.thrown`). A hero's full load is a fifth of a crate, about 4 denars, and the unpaid part of a
  crate carries over to the next battle. A message at battle start says when the quivers aren't full, and towns offer
  *Restock ammunition* after *Trade*, which buys just the missing crates (`ammo.restock_menu`).
- Battles use crates up: counted in your own single-player battles, estimated elsewhere (60% of the load,
  `ammo.battle_use_percent`). The winners get half of their spent crates back (`ammo.win_recovery_percent`).
- Towns restock 5 crates a day, up to 25. AI lords buy their own and don't sell them as loot. Every lord gets
  starting supplies once, and you get 4 crates (`ammo.player_start_supplies`).

### 4. Expensive armour

Armour values grow more the better the armour (`armour.*`): 14 becomes 17, 18 becomes 22, 25 becomes 35, 36 becomes
56 and 57 becomes 87. Clothing is unchanged. A fully armoured knight survives many blows from peasants. Item tiers,
prices and loot stay vanilla. Horse armour is included only with `armour.horse`.

### 5. Culture army templates and battle tactics

- **Templates** (`army.templates.*`): each AI clan follows one of its culture's two army templates. Its lords recruit
  whatever they find while their party is small (under half of its vanilla size limit at war, a quarter in peace).
  Above that, they prefer recruits that fill the template's gaps, and they upgrade toward the template. Players'
  parties are never steered.
- **Recruit rarities** (`army.rarity.*`): each culture's noble line is offered at a share that suits its templates,
  for example about 60% Khuzait Noble's Sons but 10% Sturgian nobles. Castle villages still offer nobles first. The
  number of recruits is unchanged.
- **Battle tactics** (`tactics.*`): in field battles, AI-led armies fight by a plan from their commander's culture,
  matched to the troops actually on the field. Vlandian knights flank and charge again and again, Battanians hold
  high ground with their archers, Khuzait horse archers circle and shoot. The plan commits once the enemy has lost
  30% or after 150 s, and attacks all-out at 60% or 300 s; each plan adjusts these (shock armies go in sooner,
  Fians later). A clearly losing army falls back to the game's own tactics, retreat included. A message names each
  army's plan.

### 6. Cavalry

- **Cavalry AI:** charging riders gallop from about 70 m (`cav.gallop.*`), switch to couchable lances
  (`cav.lance.*`) and pick different men so they don't clump (`cav.spread.*`). Lancers ride through infantry, re-form
  about 80 m beyond it and charge again (`cav.cycle.*`), and spur out when stuck in a crowd (`cav.push.*`). This also
  applies to your own riders when you order a charge.
- **Follow Me:** while you're mounted, your cavalry rides in a column right behind you (`cav.follow.*`).
- **Charges hit harder:** charge blows up to about 17% stronger at a gallop (`cav.impact.*`), a wider push-back and
  easier knockdowns (`cav.knockdown.*`), and heavy horses with armoured riders bowl men over by weight and speed
  (`cav.weight.*`).
- **Horses are vulnerable:** ×6 damage from spears, pikes and lances, ×3.5 from arrows and bolts
  (`cav.horse_damage.*`).
- **Charge fear** (experimental, off by default, `cav.fear.enabled`): men knocked down by a charge may run for a few
  seconds, then return to their ranks.

### 7. Skills

For every hero of a player's clan (player, companions, family):

- **No attribute or focus points:** every hero learns at one flat rate, all the way to the cap
  (`skills.flat_learning.enabled`, `skills.learning_rate`). Skill XP ×4 (`skills.xp_mult`), and skills can rise past
  1023, up to 2332 (`skills.max_level`).
- **Skill XP pool** (`skills.pool.enabled`): skills no longer level by themselves. XP earned in any skill goes into a
  pool that buys levels in any skill, at the vanilla cost.
- **The skill tree** (`skills.tree.*`): Ctrl+F9, or C and the character button on the map, open it instead of the
  game's character screen. Each skill is a tree from 0 to the cap: the game's perk tiers are its nodes, with the two
  alternative perks on either side, and a mastery stretch above the last tier. Buy +1, +5 or up to the next node, and
  take each perk when its level is reached. Your companions and family are in the same window; *Classic view* opens
  the game's own screen.
- **XP for winning** (`skills.awards.*`): a won battle (field battle, siege, raid or hideout) gives each of your clan's
  heroes in the winning parties 400 XP per point of the defeated side's strength. A tournament win gives 6,000 and a
  completed quest 4,000.
- Companions' and family's pools can be spent automatically every hour (`skills.pool.auto_invest`), on the skill that
  earned the XP or on their best three skills (`skills.pool.auto_pick`).
- **In co-op**, each player spends their own character's and clan's pools in the same window. Each click, perk picks
  included, goes to the host, which checks it and spends (`skills.pool.coop_requests`). If that can't be used, the
  host spends every pool automatically each hour.

### 8. Party, clan and economy

- **Party size** grows steeply with clan tier (`party.size.*`): a clan leader's base size is 20, 47, 109, 255, 596,
  1,391 and 3,250 at tiers 0 to 6; other clan members get 60% of the leader's bonus. AI lords still judge their
  strength, their share of garrison troops and their army-template fill by the vanilla size, so they still form
  armies (`party.size.ai_vanilla_judgement`).
- **Economy:** wages ×0.2 (`economy.wages.mult`), troop upgrades ×7 (`economy.upgrade.mult`), workshop income ×15
  (`economy.workshop.mult`).
- **Control-group presets** (`control_groups.*`): give each troop type and tier its own control group, 1 to 8 (Ctrl+F11
  in the party screen or on the map). The presets apply when a battle you command starts, and again after
  deployment.

### 9. Settlement culture

- **Culture is a mixture** (`culture.mixture.*`): every town, castle and village holds a share of each culture that
  drifts a little every day, pulled by its neighbours, its bound villages, its governor and the realm that holds it.
  The realm's pull grows the longer it holds the land, so a conquered town turns in about one to three years, while a
  border that keeps changing hands never turns.
- **The people change, the stones stay:** when another culture leads, militia, villagers, townsfolk, tournament
  fighters and newly born notables follow it, while menu backgrounds, meeting scenes and town scenes keep the
  builders' culture (`culture.population.enabled`, `culture.stones.enabled`).
- **Conquest:** the loyalty penalty fades as the realm's culture grows (`culture.loyalty.*`). Notables adopt the new
  culture one at a time, least powerful first, and their recruits follow (`culture.notables.*`).
- **Where to see it:** the Governance window's *Culture* section and a *Culture* row in the game's Manage town
  screen. The map's names can show the mixture too, for example "Pravend (Vla 62% Emp 38%, moved 0.4% today)", if
  `culture.nameplate.enabled` is on (off by default). The console command `sns.culture` shows the details.

### 10. Government and approval

- **Approval** is the settlement's loyalty, shown as a meter in the Governance window. Each day it moves toward a
  target (`gov.approval.*`) made of:
  - living conditions: 46 in the poorest towns to 78 in the richest;
  - food: low stores take up to 40% off, starvation 90%;
  - security;
  - taxes, which cost approval only as far as they keep people from affording necessities;
  - policies and the game's other effects, at half strength;
  - foreign rule: up to −10 until the realm's culture takes over.
  A fed town never comes near unrest; a starving one falls toward rebellion within about two weeks.
- **Unrest and rebellion** (`gov.rebellion.*`): unrest at 30 or below. The game's own rebellion becomes possible at 15
  or below, but only after 14 days in a row there; garrison and militia still hold rebels down. Owners get warnings
  for their own towns.
- **Tax sliders** (`gov.tax.*`): the lord of each town, castle and village sets its tax from 0% to 200% in steps of
  10%. Village rates above 100% slow hearth growth, low ones speed it. AI lords lower taxes in unhappy or hungry fiefs
  and raise them in content, fed ones.
- **Noble tax** (`gov.noble_tax.*`): the ruler takes 0–10% (default 3%) of each vassal clan's daily income, shown as
  *Crown tax* and *Taxes from nobles*. Mercenaries and the ruling clan pay nothing.
- **The Governance window** (`gov.window.*`): Ctrl+F7 on the map (`ui.hotkey_governance`), or *Governance* in a town,
  castle or village menu, which also shows the approval ("Governance (approval 63, content)"). The settlement page
  has approval, taxes, food, development, culture and war goals; the realm page has the noble tax, the approval of
  the realm's fiefs and its wars. In co-op your friend's window asks the host for its numbers.

### 11. Food and stockpiles

- **Villages feed the towns** (`food.villages`, `food.village_*`, `food.lands_mult`, `food.market_mult`): in peace,
  villages grow at least 60% of a town's or castle's food (farming villages in full, others 60%), while the lands
  around and the market count for less. No town or castle has less food in peace than in the game itself. A raided
  village loses its whole part, and a siege all of it: every village raided takes a typical town from −15 to −61 food
  a day, a siege from −30 to −68.
- **Raid recovery** (`food.raid_*`): a looted village grows 20% of its food right after and recovers over 42 days.
- **Refugees** (`food.refugee_*`): 30% of the people a looting drives off flee to the nearest friendly town, where they
  eat without working. 2% a day settle, half going home and half joining the town.
- **Hoarding and requisition** (`food.hoard_*`, `food.requisition*`): below 40 approval, townsfolk hoard up to 3% of
  the stores a day; from 60 it comes back. The owner can requisition 80% of the hoard for 10 approval, once every 30
  days.
- **Livestock** (`food.livestock*`, `food.slaughter`, `food.meat_*`): towns and castles keep herds outside the stores,
  filled by herding villages and fed with fodder. During a siege or a shortage the owner or the governor can
  slaughter 25%, 50% or 100% for meat, which spoils at 10% a day. AI fiefs slaughter when besieged with under 5 days
  of food.
- The Governance window's *Food & stockpiles* section shows all of this, with the decrees as buttons; `sns.food` in
  the console.

### 12. War and diplomacy

- **War exhaustion** (`war.exhaustion.*`): 0–100 per side and war, mostly from lost towns (+25 each), then castles
  (+10), looted villages (+1), casualties (+1 per 1,000) and time (+0.5 a week). Retaking a town or castle takes 10
  off.
- **Claims** (`war.claims.*`): when a war starts, the attacker claims the 2 enemy towns nearest its border and the
  defender 1 in return. The peace names the claims taken, and the tribute shrinks for each claimed town the winner
  took.
- **Reunify the Empire** (`war.reunify.*`): the three imperial kingdoms claim every empire-built town held by someone
  else, make no peace with each other below 70 exhaustion, go back to war soon after a peace, and never ally.
- **AI war and peace** (`war.ai.*`): AI kingdoms seek peace from 60 exhaustion; an attacker with untaken claims holds
  out until then. Exhaustion holds back new wars. A player who starts a war can always propose peace, but the AI
  won't offer it while the player's claims are untaken.
- **AI war goals** (`ai.goals.*`): AI lords favour sieges and raids on claimed towns, defend their own claimed towns,
  and avoid enemy targets more than a day from their land.
- Messages announce each war's claims and each peace's outcome (`war.messages.enabled`). The Governance window's
  *Wars* and *War goals* sections and the console command `sns.wars` show the details.

### 13. Sieges

- **Defenders are stronger** (`siege.defender.*`): in an assault on the walls (and the lord's hall after it), regular
  defenders have ×2 health and deal ×2 damage to attackers. Defending heroes take half damage instead, since their
  health carries back to the campaign. Sally-outs and battles outside the walls are unchanged.
- **Auto-resolve at 1:2** (`siege.autoresolve.*`): a simulated assault is an even fight when the attackers are twice
  the defenders.
- **Patient AI** (`siege.ai.*`): AI besiegers assault only with twice the defenders' strength and a ram or siege tower
  built (or a breach). Otherwise they keep the siege up and let the town starve.

### 14. Towns

- **A tournament in every town** (`towns.tournaments.*`): each runs its full 15 days and the next starts the day after.
  Besieged towns and towns in unrest have none, as in the game.
- **Development on the map** (`towns.development.nameplate`): town and castle names show the building levels completed
  beyond what they started with, for example "Pravend [12]". The Governance window's *Development* section lists the
  buildings.
<!-- FEATURES:END -->

## Settings

Local defaults live in `Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\settings.ini`. The file is
rewritten at start-up so it always lists every setting with its description. A new campaign copies these defaults
into its save; after that the campaign keeps its own settings.

Developer console commands (Alt + ~):

| Command | What it does |
|---|---|
| `sns.status` | Version, role (local / co-op server / co-op client), where the settings came from, their fingerprint, and each feature's state. |
| `sns.settings [filter]` | Lists settings (optionally only keys containing the filter) with current values. |
| `sns.set <key> <value>` | Changes a setting for this campaign (single-player or co-op server only). |
| `sns.reset <key>` / `sns.reset all` | Back to the default. |
| `sns.save_defaults` | Saves the current campaign's settings as your local defaults for new campaigns. |
| `sns.reload_defaults` | Re-reads `settings.ini`. |

Every setting, with its console key, default and range (generated from the mod's settings catalogue; also in
[docs/SETTINGS.md](docs/SETTINGS.md)):

<!-- SETTINGS:BEGIN -->
### General

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Verbose logging | `general.debug_log` | off | on / off | Writes detailed diagnostics to the Scarcity & Steel log file. Leave off for normal play. |
| Show feature errors in game | `general.error_popups` | on | on / off | Shows a red message the first time a feature hits an error in a session, so a misbehaving feature can be switched off. |

### Recruitment

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Slow recruit replenishment | `recruit.slow_refill.enabled` | on | on / off | Town and village recruits refill over months instead of days. |
| Days to refill one recruit slot | `recruit.slow_refill.days_per_recruit` | 63 | 1 to 400 | Average in-game days for one empty volunteer slot of a notable to refill. An in-game year is 84 days. |
| AI can't spawn troops | `recruit.no_spawn.enabled` | on | on / off | After the starting armies, lords, clans, kingdoms and their garrisons only gain troops by recruiting volunteers, hiring mercenaries, taking garrison troops or recruiting prisoners. Bandits, caravans, villagers and militia spawn as usual. |
| Rare tavern mercenaries | `recruit.mercenaries.enabled` | on | on / off | Tavern mercenaries appear less often and in smaller groups. |
| Mercenary appearance chance multiplier | `recruit.mercenaries.chance_mult` | 0.25 | 0 to 1 | Chance that a fresh tavern mercenary group appears when the game rolls a new one (vanilla: always). Towns without one roll again the next day. |
| Mercenary group size multiplier | `recruit.mercenaries.count_mult` | 0.5 | 0 to 1 | Multiplies the size of new mercenary groups and their daily growth. |
| Recruiting rights | `recruit.rights.enabled` | on | on / off | Recruiting in a town or village needs the rights granted by the settlement's own lord. |
| Clan tier before players can recruit | `recruit.rights.player_min_tier` | 2 | 0 to 6 | Players can't recruit from towns or villages at all below this clan tier. |
| Relation for free rights | `recruit.rights.free_relation` | 10 | -100 to 100 | A lord grants free recruiting rights to anyone with at least this relation. |
| Lowest relation for paid rights | `recruit.rights.paid_relation` | -10 | -100 to 100 | Between this relation and the free-rights relation, rights are granted for a fee paid to the lord. |
| Rights fee (% of recruit price) | `recruit.rights.fee_percent` | 100 | 0 to 1000 | Fee paid to the settlement's lord per recruit when rights are bought, as a percentage of the recruit's price. |
| Rights at the other player's fiefs | `recruit.rights.partner_policy` | Relation based | Relation based \| Always grant \| Never grant | How a human player's fiefs treat the other human player until that player answers in-game (see the next setting), or always when in-game answers are off. |
| Ask the other player for rights | `recruit.rights.partner_requests` | on | on / off | Co-op: ask the other human player for recruiting rights at their town or village from its menu. They grant (here or at all their fiefs) or refuse in a pop-up, a fief menu or by typing !grant / !refuse in a direct chat; their answer replaces the setting above for you, and nobody waits: until they answer the setting above applies. |
| AI respects recruiting rights | `recruit.rights.ai_respects` | on | on / off | AI lords only recruit where they hold rights and don't travel to settlements where they have none. |

### Captivity and ransom

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Higher lord ransoms | `captivity.ransom.enabled` | on | on / off | Ransom for captured lords is multiplied (companions and regular troops are unchanged). |
| Ransom multiplier | `captivity.ransom.mult` | 5 | 0 to 50 | Multiplier on vanilla lord ransom. |
| Slower lord escapes | `captivity.escape.enabled` | on | on / off | Captured lords take longer to escape. |
| Escape time held in a party | `captivity.escape.party_mult` | 3 | 1 to 50 | Multiplier on the time a lord needs to escape while held in a party. |
| Escape time in a dungeon | `captivity.escape.dungeon_mult` | 10 | 1 to 100 | Multiplier on the time a lord needs to escape a castle or town dungeon. |

### Party, clan and economy

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Party size grows with clan tier | `party.size.enabled` | on | on / off | Party size limits grow at every clan tier, reaching the top-tier limit at the highest tier. |
| Party size at top clan tier | `party.size.top_tier_limit` | 3250 | 100 to 10000 | Base party size of a clan leader at the highest clan tier (before steward skill and perks). Battles still use the game's battle size and reinforcements. |
| Clan member share of the tier bonus | `party.size.member_share` | 0.6 | 0 to 1 | Parties led by clan members other than the leader get this share of the leader's clan-tier bonus (vanilla 15/25 = 0.6). |
| AI lords judge strength by vanilla size | `party.size.ai_vanilla_judgement` | on | on / off | AI lords decide whether they are strong enough to form or join armies, engage, or take troops from their garrisons by comparing their party with the size the game would normally allow them, not with the much larger limit. They can still recruit up to the larger limit. Off: AI lords read as nearly empty and rarely form armies. |
| Cheaper troop wages | `economy.wages.enabled` | on | on / off | Troop wages are multiplied, for players and AI. |
| Wage multiplier | `economy.wages.mult` | 0.2 | 0 to 5 | Multiplier on daily troop wages. |
| Expensive troop upgrades | `economy.upgrade.enabled` | on | on / off | Troop upgrade costs are multiplied. |
| Upgrade cost multiplier | `economy.upgrade.mult` | 7 | 0 to 50 | Multiplier on troop upgrade gold cost. |
| Richer workshops | `economy.workshop.enabled` | on | on / off | Workshop revenue is multiplied. |
| Workshop revenue multiplier | `economy.workshop.mult` | 15 | 0 to 100 | Multiplier on the daily income a workshop pays its owner. The workshop's own capital is unaffected. |

### Campaign AI

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Vassals stay together in war | `ai.cohesion.enabled` | on | on / off | In wartime, lords keep near each other and split up only deep in safe, friendly territory to resupply and recruit. |
| Company radius (days) | `ai.cohesion.radius_days` | 0.5 | 0.05 to 5 | Friendly lords or armies within this many days of travel of a place (or heading there) count as company. |
| Safe depth (days) | `ai.cohesion.safe_depth_days` | 1 | 0.1 to 5 | A place is safe when it is not enemy land and no enemy lord or army is within this many days of travel. Lords split up freely only in safe places. |
| Outnumbered ratio | `ai.cohesion.danger_ratio` | 1 | 0.25 to 4 | A lord counts as outnumbered at a place when nearby enemy troops exceed this multiple of his own troops plus friendly troops there. |
| Alone or outnumbered penalty | `ai.cohesion.alone_penalty` | 0.5 | 0 to 1 | Score multiplier for going somewhere contested while outnumbered, or into enemy land without company. Lower = more careful; 0 = never. |
| Company bonus | `ai.cohesion.together_bonus` | 1.25 | 1 to 3 | Score multiplier for going somewhere contested where friendly lords are (or are heading). |
| Regroup priority | `ai.cohesion.regroup_weight` | 0.9 | 0 to 3 | When a lord is outnumbered, or alone in enemy land, he may ride to join a nearby friendly lord or army (larger and closer groups preferred). Score relative to his best field action; 0 = never. |
| Regroup range (days) | `ai.cohesion.regroup_max_days` | 2 | 0.1 to 10 | Furthest friendly group (in days of travel) a lord will ride to when regrouping. |
| Lords defend villages | `ai.frontline.enabled` | on | on / off | Lords prioritise defending villages from raids, roughly forming a front line, unless gathering into an army. |
| Village defence priority | `ai.frontline.defend_village_mult` | 1.5 | 0.1 to 5 | Score multiplier for riding to the aid of a raided village. Never outweighs gathering an army. |
| Border patrol priority | `ai.frontline.border_patrol_mult` | 1.3 | 0.1 to 5 | Score multiplier for patrolling around own settlements near the enemy border (the front line). Never outweighs gathering an army. |
| Front line depth (days) | `ai.frontline.border_depth_days` | 0.75 | 0.1 to 5 | Own settlements within this many days of travel of an enemy settlement count as the front line. |
| Small parties avoid enemy land | `ai.small_party.enabled` | on | on / off | AI commanders with small parties avoid entering enemy territory alone and prefer to follow an army. |
| Small party size | `ai.small_party.threshold` | 50 | 0 to 1000 | Parties with fewer healthy troops than this count as small. 0 = no party is small. |
| Escort radius (days) | `ai.small_party.support_radius_days` | 0.5 | 0.05 to 5 | A small party is not alone in enemy land when a friendly army or non-small party is (or is heading) within this many days of travel of the place. |
| Enemy land penalty | `ai.small_party.enemy_land_penalty` | 0.2 | 0 to 1 | Score multiplier for a small party going into enemy land alone. 0 = never. |
| Follow army priority | `ai.small_party.follow_weight` | 1.2 | 0 to 3 | Score for a small party following a nearby friendly army without joining it, relative to its best field action; 0 = never. |
| Follow range (days) | `ai.small_party.follow_max_days` | 1.5 | 0.1 to 10 | Furthest friendly army (in days of travel) a small party will ride to follow. |

### Arrow logistics

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Arrow logistics | `ammo.enabled` | on | on / off | Ranged troops carry ammunition according to their party's ammunition supply. |
| Ammunition recovered after a win (%) | `ammo.win_recovery_percent` | 50 | 0 to 100 | Share of the ammunition spent in a won battle that the winning side's parties get back. |
| Ranged troops per crate | `ammo.troops_per_supply` | 5 | 1 to 100 | One crate of Ammunition Supplies gives this many ranged troops a full load. |
| Minimum ammunition carried (%) | `ammo.min_percent` | 0 | 0 to 100 | Ranged troops of a lord's party always carry at least this share of a full load, even with no supplies. |
| Ammunition of other parties (%) | `ammo.unsupplied_percent` | 100 | 0 to 100 | Bandits, caravans, garrisons, militia, villagers and custom battles have no supply stock; their ranged troops carry this share of a full load. |
| Supplies also limit throwing weapons | `ammo.thrown` | off | on / off | Also scale javelins, throwing axes, knives and stones (normally only arrows and bolts). |
| Ammunition used in unobserved battles (%) | `ammo.battle_use_percent` | 60 | 0 to 100 | Share of the carried ammunition assumed fired in auto-resolved battles and in co-op battles, where shots cannot be counted. |
| Count shots in your own battles | `ammo.measure_player_battles` | on | on / off | Single-player: the ammunition actually fired in battles you fight decides how many crates are used. |
| Town stock of supplies | `ammo.town_stock` | 25 | 0 to 1000 | Towns restock Ammunition Supplies up to this many crates. |
| Town restock per day | `ammo.town_restock_per_day` | 5 | 0 to 1000 | Crates of Ammunition Supplies each town adds per day until it reaches its stock. |
| AI lords' supply target (%) | `ammo.ai_target_percent` | 100 | 0 to 200 | AI lords buy crates in towns until this share of their ranged troops is supplied. 0 = they never buy. |
| Gold AI lords keep | `ammo.ai_keep_gold` | 1000 | 0 to 1000000 | AI lords only spend gold above this amount on Ammunition Supplies. |
| Starting supplies of AI lords (%) | `ammo.start_percent` | 100 | 0 to 200 | At a new campaign (or when the mod is added to a running one) every AI lord party gets crates for this share of its ranged troops. |
| Starting supplies of the player | `ammo.player_start_supplies` | 4 | 0 to 1000 | Crates of Ammunition Supplies the player's party starts with. |
| Price of a crate | `ammo.crate_value` | 20 | 1 to 10000 | Base value of one crate of Ammunition Supplies in denars (town prices vary around it). |
| Weight of a crate | `ammo.crate_weight` | 4 | 0 to 100 | Inventory weight of one crate of Ammunition Supplies. |
| Ammunition messages | `ammo.notify` | on | on / off | Shows your party's ammunition supply when a battle starts and the crates used after a battle. |

### Armour

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Expensive armour buffs | `armour.enabled` | on | on / off | Armour values rise along a gently exponential curve: clothing unchanged, low-tier armour a little, top-tier a lot. |
| Curve strength | `armour.strength` | 1 | 0 to 3 | 0 = vanilla values, 1 = the anchors below, above 1 exaggerates. |
| Armour 14 becomes | `armour.anchor_14` | 17 | 0 to 300 | Vanilla 14 (Patched Gambeson) maps to this value. |
| Armour 18 becomes | `armour.anchor_18` | 22 | 0 to 300 | Vanilla 18 (Cured Studded Leather Armor) maps to this value. |
| Armour 25 becomes | `armour.anchor_25` | 35 | 0 to 300 | Vanilla 25 (Mail Shirt) maps to this value. |
| Armour 36 becomes | `armour.anchor_36` | 56 | 0 to 300 | Vanilla 36 (Mirrored Brigandine Armor) maps to this value. |
| Armour 57 becomes | `armour.anchor_57` | 87 | 0 to 300 | Vanilla 57 (Heavy Scale Armor over Mail Hauberk) maps to this value. |
| Apply the curve to horse armour | `armour.horse` | off | on / off | Also raises horse barding values. |

### Culture armies

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Culture army templates | `army.templates.enabled` | on | on / off | AI commanders recruit toward their culture's army template when the right recruits are available. |
| At war, take anything below this strength | `army.templates.war_free_fill` | 0.5 | 0 to 1 | At war, a commander whose party holds less than this fraction of its size limit recruits whatever he finds. Above it he prefers recruits that fill his template's gaps, but still takes others when none are on offer. |
| In peace, take anything below this strength | `army.templates.peace_free_fill` | 0.25 | 0 to 1 | In peace, a commander whose party holds less than this fraction of its size limit recruits whatever he finds. Above it he only takes recruits that fill his template's gaps. |
| Share of a recruit's line that must fit | `army.templates.fit_share` | 0.5 | 0 to 1 | A recruit fits the template when at least this share of the troops it can become (its upgrade line) are roles the party is short of. |
| Upgrade toward the template | `army.templates.upgrades.enabled` | on | on / off | When a troop can upgrade along several branches, AI commanders pick the branch that best fills their template's gaps. |
| Template recruit rarities | `army.rarity.enabled` | on | on / off | Templates adjust which recruit types appear, and how often, in each culture's towns and villages, without loosening scarcity. |
| Lowest noble recruit share | `army.rarity.min_elite_share` | 0.1 | 0 to 1 | A culture's share of noble (elite line) recruits never falls below this, whatever its templates ask for. |
| Highest noble recruit share | `army.rarity.max_elite_share` | 0.7 | 0 to 1 | A culture's share of noble (elite line) recruits never rises above this, whatever its templates ask for. |
| Rarity adjustment strength | `army.rarity.strength` | 1 | 0 to 1 | 0 keeps vanilla's recruit types (noble recruits only in castle villages); 1 gives the shares the templates ask for. |

### Battle tactics

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Culture battle tactics | `tactics.enabled` | on | on / off | AI commanders fight using the battle tactics of their culture's army template. |
| Also on your side | `tactics.player_team` | on | on / off | AI-controlled formations on your own side follow your side's commander's plan (when an AI lord commands or you delegate command). |
| Borrow templates for other cultures | `tactics.other_cultures` | off | on / off | Commanders whose culture has no army template (bandits, minor factions) use the closest template of any culture instead of the game's tactics. |
| Commit when the enemy has lost (%) | `tactics.commit_enemy_loss` | 30 | 0 to 100 | A plan moves from its opening to its commit phase once the enemy has lost this share of its troops (scaled per plan). |
| Commit at the latest after (seconds) | `tactics.commit_seconds` | 150 | 0 to 3600 | A plan commits after this many seconds even if the enemy is not weakened yet (scaled per plan). |
| All-out attack when the enemy has lost (%) | `tactics.assault_enemy_loss` | 60 | 0 to 100 | Everybody charges once the enemy has lost this share of its troops (scaled per plan). |
| All-out attack at the latest after (seconds) | `tactics.assault_seconds` | 300 | 0 to 3600 | Everybody charges after this many seconds, so two defensive plans never stall a battle (scaled per plan). |
| Give up the plan below this strength ratio | `tactics.fallback_ratio` | 0.35 | 0 to 2 | When a side's active troops fall below this fraction of the enemy's and keep falling, its commander drops the plan and the game's own battle AI takes over (it may retreat). |
| Announce battle plans | `tactics.announce` | on | on / off | Shows which army template each AI commander fights with when a battle starts. |

### Cavalry and horses

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Cavalry AI update interval (s) | `cav.ai.tick_interval` | 0.1 | 0.05 to 0.5 | How often the cavalry behaviours re-evaluate riders. Smaller reacts faster but costs more. |
| Full gallop | `cav.gallop.enabled` | on | on / off | Charging AI cavalry breaks into a full gallop near the enemy. |
| Gallop distance (m) | `cav.gallop.distance` | 70 | 10 to 300 | Distance to the enemy at which charging cavalry gallops. |
| Gallop hysteresis (m) | `cav.gallop.hysteresis` | 10 | 0 to 50 | Once galloping, riders only rein in again when the enemy is this much further than the gallop distance. |
| Lance switch | `cav.lance.enabled` | on | on / off | AI riders switch to a couchable lance once the horse is fast enough. |
| Lance switch speed (m/s) | `cav.lance.speed` | 6 | 0 to 20 | Horse speed above which AI riders switch to a couchable lance. |
| Lance switch pause (s) | `cav.lance.cooldown` | 4 | 0.5 to 30 | Shortest time between two lance switches of the same rider, so riders do not keep swapping weapons. |
| Cycle charge | `cav.cycle.enabled` | on | on / off | After the clash, cavalry rides through, re-forms and charges again. |
| Re-form distance (m) | `cav.cycle.reform_distance` | 80 | 20 to 300 | How far beyond the enemy cavalry re-forms before charging again. |
| Cycle charge: minimum lancers | `cav.cycle.min_lancers` | 3 | 1 to 100 | A formation cycles only with at least this many riders carrying a couchable lance. |
| Cycle charge: clash distance (m) | `cav.cycle.clash_radius` | 5 | 1 to 20 | A rider counts as having clashed when an enemy is this close; he then rides through. |
| Cycle charge: clear distance (m) | `cav.cycle.clear_margin` | 10 | 0 to 60 | How far past the enemy's rear a rider rides straight on before turning to his re-form place. |
| Cycle charge: arrival distance (m) | `cav.cycle.arrive_radius` | 8 | 2 to 30 | A rider within this distance of his re-form place counts as re-formed. |
| Cycle charge: rein-in distance (m) | `cav.cycle.slow_radius` | 20 | 5 to 80 | Riders stop spurring their horses when this close to their re-form place. |
| Cycle charge: share re-formed | `cav.cycle.ready_fraction` | 0.6 | 0.1 to 1 | Share of cycling riders that must have re-formed before the next charge. |
| Cycle charge: longest wait (s) | `cav.cycle.regroup_timeout` | 15 | 3 to 60 | After the first rider has gone through, charge again after this long even if fewer have re-formed. |
| Cycle charge: spacing across (m) | `cav.cycle.file_spacing` | 3 | 1 to 10 | Side-by-side spacing in the re-form line. |
| Cycle charge: rank spacing (m) | `cav.cycle.rank_spacing` | 5 | 2 to 15 | Front-to-back spacing between ranks in the re-form line. |
| Cycle charge: line width (riders) | `cav.cycle.max_files` | 15 | 1 to 60 | Most riders side by side in the re-form line. |
| Cycle charge: map edge margin (m) | `cav.cycle.boundary_margin` | 15 | 0 to 60 | Re-form places outside the battle area are pulled this far back inside it. |
| Cycle charge: cavalry threat distance (m) | `cav.cycle.threat_radius` | 35 | 5 to 150 | Enemy cavalry this close counts as attacking the formation. |
| Cycle charge: cavalry threat size | `cav.cycle.threat_count` | 8 | 1 to 200 | With at least this many enemy riders close by, no new cycle starts and the riders fight back. |
| Cycle charge: threat clear time (s) | `cav.cycle.threat_clear_time` | 3 | 0 to 30 | The enemy cavalry must have been gone this long before a new cycle starts. |
| Spread targets | `cav.spread.enabled` | on | on / off | Each rider charges the enemy in front of him instead of piling onto one man. |
| Spread targets: riders per enemy | `cav.spread.per_target` | 1 | 1 to 10 | Most riders sent at the same enemy in one charge. |
| Spread targets: sideways reach (m) | `cav.spread.max_lateral` | 12 | 1 to 50 | A rider only picks enemies at most this far to the side of his line of charge. |
| Spread targets: depth weight | `cav.spread.depth_weight` | 0.25 | 0 to 2 | How much an enemy deeper in the formation counts against him compared with one off to the side. |
| Push through crowds | `cav.push.enabled` | on | on / off | Riders hemmed in by foot soldiers during a cycle charge spur their horses on. |
| Push through: crowd distance (m) | `cav.push.radius` | 4 | 1 to 15 | Foot soldiers this close count towards a crowd. |
| Push through: crowd size | `cav.push.count` | 3 | 1 to 30 | This many foot soldiers close by hem a rider in. |
| Push through: stuck speed (m/s) | `cav.push.speed` | 3 | 0 to 15 | A rider slower than this counts as stuck. |
| Push through: spur time (s) | `cav.push.duration` | 1.5 | 0.2 to 10 | How long a stuck rider spurs straight on. |
| Push through: spur distance (m) | `cav.push.distance` | 12 | 2 to 50 | How far ahead a stuck rider aims while spurring on. |
| Follow Me | `cav.follow.enabled` | on | on / off | Cavalry keeps up with the player's gallop and halts right behind him. |
| Follow Me: distance behind (m) | `cav.follow.back_offset` | 6 | 1 to 40 | Gap between the player and the first rank following him. |
| Follow Me: spacing across (m) | `cav.follow.file_spacing` | 2.5 | 1 to 10 | Side-by-side spacing of riders following the player. |
| Follow Me: rank spacing (m) | `cav.follow.rank_spacing` | 4 | 1 to 15 | Front-to-back spacing of riders following the player. |
| Follow Me: column width (riders) | `cav.follow.max_files` | 5 | 1 to 40 | Most riders side by side behind the player. |
| Follow Me: lead time (s) | `cav.follow.lead_time` | 0.6 | 0 to 3 | Riders aim this far ahead of the moving player so they keep pace instead of trailing. |
| Follow Me: rein-in distance (m) | `cav.follow.slow_radius` | 12 | 2 to 60 | Riders further than this from their place behind the player ride at full speed. |
| Follow Me: moving speed (m/s) | `cav.follow.moving_speed` | 1 | 0.1 to 5 | The player counts as moving above this speed. |
| Charge impact | `cav.impact.enabled` | on | on / off | Galloping horses hit harder. |
| Charge speed factor | `cav.impact.speed_factor` | 1.08 | 1 to 2 | 1.08 gives about 17% more impact at a gallop. |
| Charge impact: no-bonus speed (m/s) | `cav.impact.min_speed` | 4 | 0 to 20 | Horses at or below this speed get no extra impact. |
| Charge impact: gallop speed (m/s) | `cav.impact.gallop_speed` | 7 | 0.5 to 25 | Horses at or above this speed get the full speed factor; between the two speeds it ramps up. |
| Knockdown and push-back | `cav.knockdown.enabled` | on | on / off | Charging horses knock infantry down and push them aside more easily. |
| Knockdown strength | `cav.knockdown.strength` | 1.5 | 0.5 to 5 | How easily a charging horse knocks a man down (1 = vanilla). |
| Push-back angle (deg) | `cav.knockdown.push_angle` | 60 | 10 to 89 | A man hit within this angle of the horse's heading is pushed aside (vanilla about 46). |
| Weight and speed | `cav.weight.enabled` | on | on / off | Horse, horse armour and rider armour weight, and speed, decide how men are knocked aside. |
| Weight and speed: reference weight (kg) | `cav.weight.ref_weight` | 450 | 100 to 1500 | Horse plus horse armour plus rider armour of an ordinary rider. |
| Weight and speed: reference speed (m/s) | `cav.weight.ref_speed` | 8 | 1 to 20 | Speed of an ordinary charge. |
| Weight and speed: glancing push (deg) | `cav.weight.angle_gain` | 40 | 0 to 120 | Extra push-back angle per unit of momentum above an ordinary rider's. |
| Weight and speed: widest push-back (deg) | `cav.weight.max_angle` | 85 | 10 to 89 | Widest push-back angle the heaviest riders reach. |
| Weight and speed: knockdown momentum | `cav.weight.knockdown_momentum` | 1 | 0.1 to 5 | Momentum, relative to an ordinary rider at the reference speed, needed to bowl a man over. |
| Charge fear (experimental) | `cav.fear.enabled` | off | on / off | Foot soldiers bowled over by a charge may panic briefly and run. |
| Charge fear: recruit chance | `cav.fear.chance_recruit` | 0.5 | 0 to 1 | Chance that a recruit knocked down from the front panics. |
| Charge fear: veteran chance | `cav.fear.chance_veteran` | 0.05 | 0 to 1 | Chance that a veteran (tier 6) knocked down from the front panics. |
| Charge fear: side hit factor | `cav.fear.side_mult` | 1.5 | 0 to 5 | Chance multiplier for hits from the side. |
| Charge fear: rear hit factor | `cav.fear.rear_mult` | 2 | 0 to 5 | Chance multiplier for hits from behind. |
| Charge fear: shield wall and square factor | `cav.fear.formation_mult` | 0.4 | 0 to 1 | Chance multiplier for men standing in a shield wall or a square. |
| Charge fear: pushed-only factor | `cav.fear.push_mult` | 0.6 | 0 to 1 | Chance multiplier for men pushed aside but not knocked down. |
| Charge fear: shortest panic (s) | `cav.fear.min_duration` | 2 | 0.5 to 30 | Shortest time a panicked man runs before returning to ranks. |
| Charge fear: longest panic (s) | `cav.fear.max_duration` | 5 | 0.5 to 30 | Longest time a panicked man runs before returning to ranks. |
| Charge fear: run distance (m) | `cav.fear.flee_distance` | 12 | 2 to 50 | How far away from the horse a panicked man runs. |
| Charge fear: get-up time (s) | `cav.fear.knockdown_delay` | 2 | 0 to 6 | A man knocked down starts running only after this long. |
| Horse vulnerability | `cav.horse_damage.enabled` | on | on / off | Horses take extra damage from polearms and missiles. |
| Horse damage from spears, pikes and lances | `cav.horse_damage.polearm_mult` | 6 | 0 to 20 | Multiplier on damage horses take from spears, pikes and lances. |
| Horse damage from arrows and bolts | `cav.horse_damage.missile_mult` | 3.5 | 0 to 20 | Multiplier on damage horses take from arrows and bolts. |

### Skills

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Skill XP pool | `skills.pool.enabled` | on | on / off | Player, companions and family put all skill XP into one pool that can be spent on any skill (XP earned riding can buy Trade and the other way round). Their skills no longer level up by themselves. |
| Who spends the pool automatically | `skills.pool.auto_invest` | Companions and family | Companions and family \| Everyone \| Nobody | Heroes listed here have their pool spent automatically every hour; the rest spend it by hand in the Skill pool screen. In co-op this applies while players can spend by hand (next setting); otherwise the host spends every pool automatically (players steer it with focus points). |
| Co-op: players spend their pools by hand | `skills.pool.coop_requests` | on | on / off | Co-op: players spend their own character's and their clan's pools in the Skill pool screen, as in single-player; each click is sent to the host through Coop's chat, and the host checks it and spends. Who is spent automatically then follows the setting above. Off, or if Coop's chat can't be used: the host spends every pool automatically every hour (players steer it with focus points). |
| How the pool is spent automatically | `skills.pool.auto_mode` | By focus points | By focus points \| Skill that earned it | By focus points: skills with more focus get more levels (heroes without focus fall back to the skill that earned the XP). Skill that earned it: like vanilla, each skill levels from its own XP. |
| Daily reminder of unspent XP | `skills.pool.reminder` | on | on / off | Once a day, tells you when your own pool can buy a level and how to open the Skill pool screen (single-player, and co-op players who spend their pool by hand). |
| Faster skill XP for your clan | `skills.xp_boost.enabled` | on | on / off | Multiplies skill XP for the player, companions and family by the value below. |
| XP multiplier | `skills.xp_mult` | 4 | 1 to 50 | Multiplier on skill XP for the player, companions and family. |
| No learning-rate decay | `skills.no_learning_decay` | on | on / off | The learning rate no longer falls as skills level up past the learning limit (player, companions and family). |
| Raise the skill level cap | `skills.max_level.enabled` | on | on / off | Skills can rise up to the maximum below; the XP curve continues the vanilla curve smoothly past level 1024. |
| Maximum skill level | `skills.max_level` | 2332 | 300 to 2334 | Highest level any skill can reach (2334 is the most the game's XP numbers can hold). |

### Control groups

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Control-group presets | `control_groups.enabled` | on | on / off | Assign a battle control group to each troop type and tier in the party screen; troops deploy in their group. |
| Re-apply after deployment | `control_groups.reapply_after_deployment` | on | on / off | When deployment ends, moves troops that the order-of-battle screen sorted elsewhere back into their preset group. |

### Settlement culture

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Culture is a mixture | `culture.mixture.enabled` | on | on / off | Every settlement holds a share of each culture that drifts with neighbours, governor and the realm that holds it. |
| Neighbour radius | `culture.mixture.radius` | 50 | 0 to 300 | Settlements closer than this (campaign map units) pull on each other's culture; the pull fades to nothing at this distance. |
| Neighbour pull | `culture.mixture.neighbour_pull` | 0.025 | 0 to 0.5 | Daily pull of a neighbouring town standing right next to a village, relative to the village's own inertia of 1. |
| Bound village pull | `culture.mixture.bound_pull` | 0.02 | 0 to 0.5 | Daily pull between a village and the town or castle it belongs to, in both directions (times the puller's weight). |
| Town pull weight | `culture.mixture.town_source` | 1 | 0 to 5 | How hard a town pulls its neighbours toward its culture. |
| Castle pull weight | `culture.mixture.castle_source` | 0.6 | 0 to 5 | How hard a castle pulls its neighbours toward its culture. |
| Village pull weight | `culture.mixture.village_source` | 0.3 | 0 to 5 | How hard a village pulls its neighbours toward its culture. |
| Town inertia | `culture.mixture.town_inertia` | 2 | 0.1 to 20 | How strongly a town keeps its own mixture; higher means slower drift. |
| Castle inertia | `culture.mixture.castle_inertia` | 1.5 | 0.1 to 20 | How strongly a castle keeps its own mixture; higher means slower drift. |
| Village inertia | `culture.mixture.village_inertia` | 1 | 0.1 to 20 | How strongly a village keeps its own mixture; higher means slower drift. |
| Governor pull | `culture.mixture.governor_pull` | 0.006 | 0 to 0.5 | Daily pull of a town's or castle's governor toward the governor's own culture. |
| Governor pull on villages | `culture.mixture.village_governor_factor` | 0.5 | 0 to 1 | Villages feel their town's or castle's governor at this fraction of the governor pull. |
| Realm pull on the first day | `culture.mixture.realm_base` | 0.002 | 0 to 0.5 | Daily pull toward the culture of the realm (kingdom, or a clan without one) that holds the settlement, on its first day. |
| Realm pull growth per day | `culture.mixture.realm_growth` | 0.00012 | 0 to 0.01 | Added to the realm's pull for every uninterrupted day of tenure. It never stops growing, so the realm always wins in the end. The clock restarts when the land passes to a realm of another culture. |
| Tenure already served at the start | `culture.mixture.initial_tenure_days` | 840 | 0 to 100000 | When the mixture starts (new campaign or first load of an existing save), a realm holding land of its own culture counts this many days of tenure already (840 days = 10 years). Land held by a realm of another culture starts from day 0, like a fresh conquest. |
| Fading conquest penalty | `culture.loyalty.enabled` | on | on / off | The culture loyalty penalty follows the realm's share of the settlement and fades day by day. |
| Conquest penalty multiplier | `culture.loyalty.penalty_mult` | 1 | 0 to 5 | Multiplies the game's owner-culture loyalty penalty before it is scaled by the part of the settlement not yet of the realm's culture. |
| Notables come over | `culture.notables.enabled` | on | on / off | Notables adopt the new culture one by one, least powerful first. |
| Notable conversion threshold | `culture.notables.threshold` | 0.75 | 0.55 to 0.99 | A notable adopts a culture once that culture is short of its fair number of notables (its share times the number of notables) by at least this much. Above 0.5 it gives hysteresis, so notables don't flip back and forth. |
| Recruits change with their notable | `culture.notables.recruits.enabled` | on | on / off | When a notable adopts a new culture, the recruits he already offers become the matching troops of the new culture. |
| The people change | `culture.population.enabled` | on | on / off | Militia, shopkeepers, tavern crowds and villagers follow the settlement's current culture. |
| The stones stay | `culture.stones.enabled` | on | on / off | Menu backgrounds, meeting and conversation scenes and the settlement's weather keep the builders' culture when the people change. |
| Culture on the nameplate | `culture.nameplate.enabled` | on | on / off | Settlement nameplates show the culture mixture and how much it moved today. |
| Show the mixture below this leading share | `culture.nameplate.mixed_below` | 0.995 | 0.5 to 1 | The nameplate lists the mixture when the leading culture holds less than this share of the settlement. |
| Show the day's movement from (%) | `culture.nameplate.moved_from_percent` | 0.05 | 0 to 10 | The nameplate shows how much the mixture moved today when it moved at least this many percent. |
| Cultures listed on the nameplate | `culture.nameplate.max_cultures` | 3 | 1 to 6 | At most this many cultures are listed on a nameplate, largest first. |

### Interface

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Settings screen and hotkeys | `ui.settings_screen.enabled` | on | on / off | Shows the Scarcity & Steel entry in the campaign's Esc menu and enables the hotkeys below. The main-menu entry always stays, so this can be switched back on. Personal: saved on this machine only. |
| Hotkey modifier | `ui.hotkey_modifier` | Ctrl | None \| Ctrl \| Alt \| Shift | Key to hold together with the hotkeys below. Personal: saved on this machine only. |
| Hotkey: settings screen | `ui.hotkey_settings` | F10 | Off \| F5 \| F6 \| F7 \| F8 \| F9 \| F10 \| F11 \| F12 | Opens this settings screen on the campaign map. Personal: saved on this machine only. |
| Hotkey: skill pool | `ui.hotkey_skill_pool` | F9 | Off \| F5 \| F6 \| F7 \| F8 \| F9 \| F10 \| F11 \| F12 | Opens the Skill pool screen on the campaign map. Personal: saved on this machine only. |
| Hotkey: control-group presets | `ui.hotkey_control_groups` | F11 | Off \| F5 \| F6 \| F7 \| F8 \| F9 \| F10 \| F11 \| F12 | Opens the control-group preset editor in the party screen or on the campaign map. Personal: saved on this machine only. |
<!-- SETTINGS:END -->

## Logs and troubleshooting

- The mod's log is `C:\ProgramData\Mount and Blade II Bannerlord\logs\ScarcityAndSteel_<role>.log`, where the role
  is `local` (a game without Coop), `server` (Coop's server) or `client` (a player's game with Coop enabled, named
  when the game starts, so also before you host or join). The previous session's log is kept
  as `.prev.log`. Errors are also written to the game's `rgl_log`.
- If a feature hits an error, the game shows a red message once per session naming the feature. Switch that
  feature off with its setting; the mod never switches a feature off by itself, because that could make co-op
  machines disagree.
- Coop's own logs are `Coop_client.log` and `Coop_server.log` in the game's `bin\Win64_Shipping_Client` folder.

## Saves and uninstalling

The mod saves only plain strings in the campaign (no custom save types), so a save made with it loads without it.
Removing it mid-campaign leaves the world as it is (for example smaller armies and the current settlement cultures)
and returns every rule to vanilla from then on.

## Development

- `dotnet build ScarcityAndSteel.sln -c Release` builds against the installed game's assemblies and stages the
  module to `artifacts\module\ScarcityAndSteel`.
- `dotnet test tests/ScarcityAndSteel.Tests -c Release` runs the unit tests.
- `tools\autotest.ps1 -Days 30` deploys a test copy and runs an automated 30-day campaign at fast-forward. It never
  saves.
- Design notes are in [DECISIONS.md](DECISIONS.md), status in [PROGRESS.md](PROGRESS.md), and the architecture in
  [docs/DEV_GUIDE.md](docs/DEV_GUIDE.md), which also says how to release an update (a new setup exe).

## Credits and licences

Scarcity & Steel is original work; it contains no code or assets from other mods. It bundles Harmony 2.4.2
(MIT licence, © Andreas Pardeike); see `THIRD-PARTY-NOTICES.txt` in the module folder.
