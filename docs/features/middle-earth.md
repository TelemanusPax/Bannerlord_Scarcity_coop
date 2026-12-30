# Middle-earth: Scarcity & Steel with Tales from the Age of Men

The same mod, played in the world of *Tales from the Age of Men* (TAOM), with the same co-op. Made for TAOM v2.0.42.3,
Bannerlord v1.5.7 and Coop v0.1.9. Decisions ME1 to ME16 in DECISIONS.md; README.md has the setup and the list of features
for players.

## How the mod knows the world

At module load `GameWorld.Detect()` asks which modules run. With `TAOM` among them the edition is Middle-earth, else
Calradia. The edition (`Core/Settings/Edition.cs`, `Editions.cs`) decides:

- **the settings file**: `settings-middle-earth.ini` beside Calradia's `settings.ini`, so the two worlds never change
  each other's settings;
- **which features give way** to TAOM's (next section): off whatever the file says, and not shown in the settings window;
- **settings with another default** in Middle-earth;
- **the army templates** (`ArmyTemplates.Use`), see below.

Coop only lets players with the same modules join, so all machines of a session are in the same world.

Code that needs something of TAOM finds it by name (`Infrastructure/TaomMethods.cs`, `TaomBattles.cs`); no project refers
to a file of TAOM. When another version of TAOM has renamed such a part, the log says "Tales from the Age of Men's X.Y was not
found (another version?)" and what is missing without it; the rest goes on.

## What gives way to TAOM

The rule (the user's): where a feature of this mod directly contradicts TAOM, TAOM's stays.

| Off in Middle-earth | Settings | TAOM has instead |
|---|---|---|
| Swings that hit several enemies | `skills.cleave.*` | Its own cleaving blows |
| The share of noble recruits that army templates ask for | `army.rarity.*` | Its own recruits for every people and region |
| Armour in simulated battles | `armour.autoresolve.*` | Its own weight for better troops: damage follows the ratio of two troops' power to the power of 0.5, where the game has 0.7 |
| Mixed cultures, culture that drifts with its lords, the culture map | `culture.*` | Culture conversion: a conquered settlement takes its owner's culture |
| "Reunify the Empire" and the settings of the three imperial realms | `war.reunify.enabled`, `war.ai.imperial_*` | The War of the Ring |
| Bigger tournament bets | `towns.tournament_bets.*` | Its own, higher bets |
| Knockdowns by a charging horse, and the weight that goes into them | `cav.knockdown.*`, `cav.weight.*` | Knockdowns by the weight of the beast and the strength of the race |
| Spacing of mounted formations in the command system | `rts.command.*mounted_spacing` | Its own spacing of mixed formations |
| Government: approval, unrest, rebellion, taxes, the noble tax, the Governance window (1.10.0, ME20) | `gov.*` | Its own loyalty, security and taxes, with the game's |
| The Chronicle, names, rivals, title card, new year (1.14.0, LG9) | `legends.*`, `ui.hotkey_chronicle`, `ui.battle_card`, `ui.new_year` | Middle-earth's own legends; the Chronicle's prose and calendar are Calradia's |
| The Ashen Host (1.15.0, AH14) | `ashen.*`, `ui.hotkey_war_table`, `ui.ashen_fire`, `ui.horn_key` | Middle-earth has a dark host of its own |
| The Merchant's Guild (1.11.0, MG2) | `guild.*` | The towns and peoples of Middle-earth, whose gear is only made there |
| Recruiting rights by relation bands, with their fee, premium, clan tier and partner policy (1.10.0, ME18) | `recruit.rights.player_min_tier`, `.free_relation`, `.paid_relation`, `.fee_percent`, `.premium_percent`, `.partner_policy` | Nothing of its own: this mod's simpler rule for Middle-earth (below) |

Four settings have another default: AI lords defend villages as TAOM wants it (`ai.frontline.defend_village_mult` 1,
because TAOM's lords prefer defending already) and forgive a far campaign for longer (`ai.goals.overextension_days` 3),
upgrades cost 4 times the game's price instead of 7 (`economy.upgrade.mult`, because TAOM's better recruits cost twice as
much already), and tavern mercenaries are four times rarer than in the game instead of five (`recruit.mercenaries.rarity` 4,
1.10.0, ME19: the user asked for a few more, still fewer than in the game). Two settings exist only in Middle-earth:
`recruit.rights.realm_relation` and `recruit.conquest.at_once`.

## What works differently because of TAOM

Everything else of the mod runs in Middle-earth. These parts were fitted to TAOM's rules.

**Recruits (ME6).** Every town, village and castle follows the shortage: five times the slots, each refilled after a year to a
year and a half. TAOM's castles have notables with recruits of their own and a daily refill that knows nothing of ours, so
`Features/Recruitment/CastleRecruits.cs` does the castles' daily update in its place. The first two days count as the
campaign's start (`CampaignOpening`), because TAOM raises the armies of its added realms and fills its castles then. Recruits
who would desert to the other side stop a buyer in our added slots as in TAOM's. When a conquered fief takes on its new lords'
people, it keeps as many recruits as it had, now of that people. Castles show in the recruiting rights, in the fiefs panel
and in the menus.

**Recruiting rights (1.10.0, ME18).** One rule for players and AI lords alike, without fee, premium or clan tier: in a town,
castle or village of another clan a lord recruits when his clan serves its realm, as vassal or ruler, or when his relation
with the place's lord or with the realm's ruler is above 20 (`recruit.rights.realm_relation`); never at war. A player's clan
serving as mercenaries doesn't count as the realm's (the user: "not a mercenary"); an AI clan's does, as the user named
mercenaries only for players. A human player's fiefs are kept to their clan until they allow others: *Allow* on the Clan
screen's Fiefs page opens a fief to the rule, and the row *Lords, clans, realms* there allows a lord, a clan or a whole realm
by name in all of the player's fiefs (`RecruitAllowTable`, `RecruitAllowUi`); then he recruits there whatever his relation.
The other player's answer, asked in the game, still comes first. Tavern mercenaries are open to every lord but in a closed fief,
as in Calradia. The in-game test (`autotest.ps1 -Taom -Recruit`) checks each case through the game's own recruiting and then
every recruit lords take in the days that follow.

**Conquests (1.10.0, ME21).** TAOM turns a conquered town or castle and its villages to the new owner clan's culture at its
first daily check a day or more after the conquest (its setting *Days To Convert*, 1 by default): the old people's notables
make way for new ones, garrison and militia are swapped, and the recruit slots are emptied, which this mod fills again with
as many recruits of the new people (ME6). With `recruit.conquest.at_once` this happens within the hour after the fighting at
the place ends: the hour after, `ConquestCultureFeature` calls TAOM's own daily check (`ICultureConversionService.RunDailyChecks`,
found by name) with the wait already passed (the wait read where TAOM keeps it, its service's settings:
`ICultureConversionSettingsProvider.RequiredHoldDays`), so all of TAOM's rules still apply, and other conversions then waiting land as
well. Orcs who take a town of Gondor recruit orcs there the same hour. TAOM's option to wait for stable loyalty (off by
default) still holds a conversion back until the town's loyalty reaches 50.

What TAOM does about the two sides (its `alignment.json`: Free, Evil, Neutral), and this mod leaves to it:

- a realm of one side gets no recruits from a notable of the other side's people (its volunteer model answers "none");
- troops of the other side can't be taken from recruit slots, taverns, prisoners or garrisons, and half of those in a party
  desert it each day;
- what it leaves open: peoples of neither side (Neutral) recruit anywhere and anyone recruits them, parties without a kingdom
  aren't checked, a kingdom a player founds counts as of neither side, and caravans and other parties keep what they have.

A mixed party of both sides is therefore rare: it takes a Neutral realm, a player's own kingdom or a party without a kingdom.
This mod adds no rule of its own there, so as not to work against TAOM's; asked whether it should, the user chose to
leave it to TAOM.

**Wars (ME7).** In the War of the Ring some wars can't end in peace. The host's war ledger names them (`WarRecord.Endless`),
and a co-op player's game follows it: no peace is offered, votes for one change nothing, and their weariness doesn't hold a
realm back from other wars. Wars are told at the next hour, together, so the day the great war opens brings one message with
a count instead of seventy.

**AI lords (ME8).** They judge their party by the limit TAOM alone would give it, with the places heavy troops take, and
an enemy by strength instead of heads. TAOM's spider broods and troll bands stay in their haunts; looters keep away from
settlements as in Calradia.

**Food, loyalty, escapes, prizes (ME9).** The food rules share out TAOM's larger amounts (its line in the tooltip stays). A
people's loyalty bonus lies below this mod's approval. TAOM's second roll for an escape is slowed like the first. In
single-player TAOM lets you choose a tournament prize; in co-op it leaves that out, and this mod's three prizes are won.

**Skills (ME10).** The skill tree, its pool of experience, levels of equal cost and the extra experience stay, beside TAOM's
careers. The skill tree has a *Career* button for TAOM's career screen, and the character button lights up when a level
brings a career point.

**Battles (ME11).** Trolls' skin isn't scaled as armour. Bites of wargs and spiders meet the armour TAOM reckons with. Only
horses, camels and mules take this mod's damage to horses; wargs, rams, elk and elephants have TAOM's. Simulated sieges weigh
better troops as TAOM does. The battles TAOM stages itself (the Long Defeat, the story's) are left alone. With TAOM's "Culture
doctrine" or "Smart cavalry charge" switched on in its options, this mod's battle plans or the charges of the player's cavalry
step back; Follow Me and couched lances stay.

**Armour (ME17).** This mod's armour curve counts in the battles you fight, at full strength. Six battles between peoples, with
the mod and without its features, had the same winners; with it the well-armoured side lost a third to a half fewer men:

| Battle (AI on both sides) | Without this mod | With it |
|---|---|---|
| 150 of Mirkwood attack 300 of Mordor | Mirkwood wins, loses 10 of 101 | Mirkwood wins, loses 5 of 101 |
| 300 of Mordor attack 150 of Mirkwood | Mirkwood wins, loses 124 of 150 | Mirkwood wins, loses 60 of 150 |
| 300 of Rohan attack 300 of Isengard | Rohan wins, loses 128 of 225 | Rohan wins, loses 107 of 225 |
| 300 of Isengard attack 300 of Rohan | Isengard wins, loses 224 of 300 | Isengard wins, loses 106 of 225 |
| 300 of Gondor attack 300 of Mordor | Gondor wins, loses 38 of 150 | Gondor wins, loses 25 of 150 |
| 300 of Mordor attack 300 of Gondor | Mordor wins, loses 121 of 225 | Mordor wins, loses 171 of 300 |

"Of 101" and the like count the men who took the field before the battle was decided. The attacking side has the test's
hero, who can't fall, which is why each pair is fought both ways.

**Camera.** This mod's RTS camera and command system run; TAOM's Seat of Seeing and Marshal's Word switch themselves off
beside an RTS camera. Switch `rts.enabled` off to have TAOM's.

## Armies of the peoples of Middle-earth

Lords recruit toward an army template of their culture and fight with its battle plan, as in Calradia. Calradia's
templates would fit nobody here: TAOM gives some of the game's culture ids to other peoples (Dunland is `empire`, Rohan
`vlandia`, Dale `sturgia`, Harad `aserai`, Rhun `khuzait`, Khand `battania`). So Middle-earth has its own list, one or two
for each of 30 peoples (`ArmyTemplates.MiddleEarth.cs`), and a plan for each in `TacticPlans.cs`. A lord's clan decides which of two
templates it recruits for; in battle the commander uses the one closest to the men on the field.

| People (culture id) | Template | Foot | Bows | Crossbows | Riders | Mounted archers | How it fights |
|---|---|---|---|---|---|---|---|
| Gondor (`gondor`) | Host of Minas Tirith | 60 | 25 | 0 | 15 | 0 | Spears and tall shields hold the line and archers shoot over it; horsemen guard the flanks until the enemy wavers. |
| Gondor (`gondor`) | Rangers of Ithilien | 40 | 50 | 0 | 10 | 0 | Archers on high ground behind a screen of spears; horsemen drive off whoever comes near them. |
| Rohan (`vlandia`) | Eored of the Mark | 15 | 5 | 0 | 60 | 20 | Riders kept together charge flanks and rear, draw off and charge again; those on foot pin the enemy. |
| Rohan (`vlandia`) | Muster of the Westfold | 50 | 15 | 0 | 25 | 10 | A shield wall with archers behind holds; the riders wait for a weak spot and charge it as one. |
| Dale (`sturgia`) | Bowmen of Dale | 35 | 45 | 10 | 10 | 0 | Archers on high ground behind a screen of shields; the line holds while they shoot. |
| Dale (`sturgia`) | Levy of Esgaroth | 55 | 20 | 5 | 20 | 0 | A shield wall takes the charge, archers shoot from behind it and horsemen guard its flanks. |
| Erebor (`erebor`) | Shield Wall of Erebor | 75 | 5 | 15 | 5 | 0 | A slow, closed advance of shields with crossbows behind; it breaks whatever it reaches. |
| Erebor (`erebor`) | Host of the Iron Hills | 60 | 5 | 15 | 20 | 0 | Heavy foot engages; the mounted dwarves charge as one where the line thins. |
| Ered Luin (`eredluin`) | Companies of the Blue Mountains | 70 | 10 | 20 | 0 | 0 | Shields hold while crossbows and bows thin the enemy; then the whole line advances. |
| Lindon (`lindon`) | Host of Lindon | 45 | 30 | 0 | 20 | 5 | Elven spears in the centre with archers behind; riders on the flanks use every opening. |
| Rivendell (`rivendell`) | Host of Imladris | 45 | 35 | 0 | 15 | 5 | Elven spears in the centre with archers behind; riders on the flanks use every opening. |
| Rivendell (`rivendell`) | Riders of Imladris | 25 | 20 | 0 | 45 | 10 | Riders kept together charge flanks and rear again and again while spears and archers hold the enemy. |
| Lothlorien (`lothlorien`) | Galadhrim | 40 | 55 | 0 | 5 | 0 | Archers on high ground behind a thin line of spears; the line does not leave them. |
| Mirkwood (`mirkwood`) | Woodland Guard | 45 | 50 | 0 | 5 | 0 | Spears hold while the archers shoot; once the enemy is weak the line advances and the archers hunt freely. |
| Dorwinion (`dorwinion`) | Levy of Dorwinion | 60 | 30 | 0 | 10 | 0 | Spears hold and archers shoot from behind; the few horsemen guard the flanks. |
| Anduin Vale (`anduinvale`) | Men of the Vale | 65 | 25 | 0 | 10 | 0 | The line advances in good order under its archers' cover and charges home. |
| Angaladh (`angaladh`) | Woodmen of Angaladh | 65 | 35 | 0 | 0 | 0 | Spears hold while the archers shoot; the line advances once the enemy is weakened. |
| Arthedain (`arthedain`) | Dunedain of Arthedain | 55 | 30 | 0 | 15 | 0 | Spears and shields hold with archers behind; horsemen guard the flanks, then ride around them. |
| Cardolan (`cardolan`) | Host of Cardolan | 50 | 25 | 0 | 25 | 0 | Spears in the centre with archers behind; horsemen on both flanks use every opening. |
| South Rhovanion (`southrhovanion`) | Horsemen of Rhovanion | 35 | 20 | 0 | 30 | 15 | Mounted archers wear the enemy down; then the horsemen charge its flanks together. |
| Mordor (`mordor`) | Horde of Mordor | 70 | 25 | 0 | 5 | 0 | The mass advances under its archers' arrows and charges early, all at once. |
| Mordor (`mordor`) | Garrison of the Black Gate | 55 | 25 | 0 | 20 | 0 | A closed advance with archers behind; riders guard the flanks, then ride around them. |
| Isengard (`isengard`) | Uruk-hai of Isengard | 65 | 5 | 20 | 10 | 0 | Shields and pikes advance in closed ranks with crossbows behind, then charge. |
| Isengard (`isengard`) | Warg Riders of Isengard | 45 | 5 | 15 | 35 | 0 | The foot engages at once; the warg riders charge flanks and rear again and again. |
| Dol Guldur (`dolguldur`) | Host of Dol Guldur | 55 | 30 | 0 | 15 | 0 | Arrows first from behind a slow advance; riders fall on the flanks once the enemy thins. |
| Gundabad (`gundabad`) | Host of Gundabad | 55 | 15 | 0 | 20 | 10 | The foot advances and engages early; the wolf riders break in together where the line thins. |
| Goblins (`goblin`) | Goblin Swarm | 60 | 25 | 0 | 15 | 0 | Everything goes forward early and tries to swamp the enemy. |
| Blue Craig (`bluecraig`) | Goblins of Blue Craig | 80 | 20 | 0 | 0 | 0 | The goblins go forward early under a few hunters' arrows and try to swamp the enemy. |
| Misty Mountains (`mistymountainorcs`) | Orcs of the Misty Mountains | 75 | 25 | 0 | 0 | 0 | The mass goes forward early under its archers' arrows and tries to swamp the enemy. |
| Dunland (`empire`) | Dunlending Warband | 70 | 15 | 0 | 10 | 5 | Javelins at close range and an early charge of the whole warband. |
| Rhudaur (`rhudaur`) | Hillmen of Rhudaur | 70 | 25 | 0 | 5 | 0 | The hillmen advance under their archers' cover and charge early. |
| Harad (`aserai`) | Riders of Harad | 20 | 20 | 0 | 60 | 0 | Riders circle to the flanks and charge again and again; foot and archers hold the middle. |
| Harad (`aserai`) | Host of the Haradrim | 40 | 30 | 0 | 30 | 0 | Spears in the centre with archers behind; riders on both flanks use every opening. |
| Shaghana (`shaghana`) | Host of Shaghana | 45 | 30 | 0 | 25 | 0 | Spears in the centre with archers behind; riders on both flanks use every opening. |
| Rhun (`khuzait`) | Dragon Host of Rhun | 60 | 20 | 5 | 15 | 0 | A closed advance of shields and long spears with archers behind; riders guard the flanks. |
| Rhun (`khuzait`) | Wainriders | 20 | 15 | 0 | 40 | 25 | Mounted archers harass from every side; the riders charge the flanks when the enemy is spread out. |
| Khand (`battania`) | Variags of Khand | 35 | 30 | 0 | 35 | 0 | Heavy foot holds with bowmen behind; the cataphracts wait for a weak spot and charge it as one. |
| Khand (`battania`) | Cataphracts of Khand | 20 | 20 | 0 | 60 | 0 | Armoured riders charge flanks and rear again and again while foot and bowmen hold the middle. |
| Abanissa (`abanissa`) | Host of Abanissa | 40 | 30 | 0 | 30 | 0 | Spears in the centre with archers behind; riders on both flanks use every opening. |
| Umbar (`umbar`) | Corsairs of Umbar | 70 | 25 | 0 | 5 | 0 | The corsairs go forward under their archers' arrows and charge early. |

## Co-op

**Starting.** Coop's *Host* button hosts a campaign that was begun and saved in single-player. So for a new co-op campaign in
Middle-earth the host starts a TAOM campaign in single-player, makes any character, saves on the map, goes back to the main
menu and hosts that save. Coop knows its players by their accounts, and that character belongs to none: so both players, the
host too, make the one they will play when they first join. Later sessions host the newest save, which has both.

**Who decides.** Coop runs the campaign on the host. TAOM keeps to that too: on the other player's PC its rules for war, fiefs,
careers' gold and the like stand down, and `TAOM.CoopCompat` sends what both need (the momentum of the War of the Ring,
careers, trade, elections for fiefs). Some of TAOM's features are off for everybody in a co-op session, by TAOM's own choice:
the Eye of Sauron's hunters, Fire and Tribute, the Red Arrow, the fell foes of battle, the siege troop picker, the battles of the
story that a single player can fight in person (fate decides them) and others. Nothing of this mod depends on them.

**The story pages (ME15).** TAOM tells the War of the Ring in pages that open over the map on certain days, the first on day 20.
In co-op TAOM alone would show them to nobody. `Features/Coop/StoryPagesFeature.cs` has the server hand them over, and both
players read them in TAOM's own window, an hour after midnight or as soon as they are back on the map. Time runs on meanwhile.
With TAOM's option for these announcements off on the host's PC, nobody gets them.

**Extra Fast Forward (CO42).** TAOM's fourth time button (▶▶▶, 8 times the normal speed) is missing from a co-op player's map bar when
TAOM is alone. `Features/Coop/ExtraFastForwardFeature.cs` gives it to both players: the press goes to the server, and the campaign
runs faster for everybody. TAOM's keys for it stay off in co-op.

**How fast a hosted Middle-earth runs.** 3,500 parties are more than twice as many as Calradia has. On the test PC (8 cores, 2020), with both
games on it, a day takes:

| | Fast-forward | Extra Fast Forward |
|---|---|---|
| Single-player | 20 s | 10 to 12 s |
| Hosted, the campaign's first days | 24 to 27 s | 18 to 21 s |
| Hosted, day 160, 55 wars and 10 armies | 31 s | 25 to 30 s |
| Hosted, before CO40 and CO41 | 50 to 58 s, with stops | – |

In the hosted runs the player's map ran evenly and both games had the same world after every day: fiefs, wars, clans, captive lords and
battles. Two faults showed up only when a test hosted a save that a server had made: the campaign could stand still behind a town's
menu that opened in the server (CO43), and a game controller in use on the same PC changed the time from the server's window, which
runs behind the others (CO44). Both are repaired, in Calradia as well.

**Known limits.**

- Two players who each rule a realm and meet face to face can agree on a peace that TAOM's war rules would not allow.
- A war that a player's realm starts against TAOM's plan before the War of the Ring (day 44) ends at the next day in co-op.
- *The Long Defeat*, TAOM's separate mode of holding a fortress against waves, can be played alone. Its co-op version needs an
  interface that Coop v0.1.9 doesn't have yet; TAOM's log then says "sessions off". The campaign doesn't use it.

## The setup

`ScarcityAndSteel-MiddleEarth-Setup.exe` is built from the same sources as Calradia's (`src/ScarcityAndSteel.Setup`,
`Setup.props`; ME2). What it does beyond the other:

- **Gets TAOM (ME12).** `TaomServer.cs` asks TAOM's public server for the list of files, `TaomInstall.cs` compares it with the
  game's folder and downloads what is missing: six files at a time, each into `Modules\.sns-setup-taom` first, checked by
  SHA-256 and then moved to its place; each module's `SubModule.xml` last. Reading all 26 GB takes a minute on a fast drive,
  so setup remembers every file's checksum with its size and time (`taom-files.txt` in its data folder) and reads a file again
  only when it changed. The modules of one build can carry different versions; setup also remembers with which ones it last found
  TAOM complete, so that it knows such a build when the server can't be asked. The game writes into the shader cache of TAOM's
  map, which is no fault. Only the files of TAOM's four
  modules are taken (`TaomPins.Modules`). The list also has *Dual Wield* and empty stand-ins for Harmony, ButterLib,
  UIExtenderEx and MCM; in the game's folder those would come before the real libraries a player has from the Workshop.
- **Keeps trying.** A connection that breaks off is waited for, up to three hours, and an interrupted run goes on where it
  stopped, with `Modules\.sns-setup-taom` as its mark. When the makers publish another build in the middle, that one is taken,
  and nothing of the first stays. Setup keeps the PC awake meanwhile.
- **Looks whom a build is for.** TAOM's server only has the newest build, and TAOM switches itself off in a Bannerlord it wasn't
  made for. So setup reads the build's own `SubModule.xml` first. One for another Bannerlord, or one that needs other modules, isn't
  installed: with a TAOM in place the player keeps that and gets a note, without one setup stops and says that a newer setup is needed.
- **Offers a newer TAOM** when its makers publish one that fits, and never takes it without a yes: there is no way back, and both
  players need the same version. (`--update-taom` says yes for a run without questions.) What the new build no longer has goes
  afterwards: files TAOM had installed are deleted, all others go to the Recycle Bin. Repairing the same version removes nothing.
- **Installs `TAOM.CoopCompat`** from its release on GitHub, for the TAOM version it was made for.
- **Changes two values of the game's `engine_config.txt` (ME14):** `terrain_quality` to 2 (Medium) if it is lower, which TAOM's
  map needs, and `keep_shader_cache_on_module_change` to 1. When an update of TAOM brings other shaders of its own, setup
  deletes what the game had built (`%ProgramData%\Mount and Blade II Bannerlord\Shaders\CoreShaders`). A file that can't be
  changed is a note and holds nothing up.
- **Starts the game** with `TAOM.Dependencies, Native, SandBoxCore, Sandbox, StoryMode, CustomBattle, TAOM_Map, LOTRLOME_Armory,
  TAOM, Coop, TAOM.CoopCompat, ScarcityAndSteel` (ME13).

`Core/TaomPins.cs` holds everything that belongs to one version of TAOM. docs/DEV_GUIDE.md says how to move to another.

## What the test campaigns showed (ME16)

Two campaigns without a player, from the same start: TAOM alone for 100 days, and with this mod for 160 days at TAOM's *Extra Fast
Forward* (8 times the normal speed, which the test PC kept up: 10 to 12 seconds a day). Neither had an error.

| | Day 30 | Day 60 | Day 90 | Day 100 | Day 160 |
|---|---|---|---|---|---|
| Lords' soldiers, TAOM alone | 82,100 | 58,900 | 53,200 | 55,900 | |
| Lords' soldiers, with this mod | 60,100 | 40,900 | 38,800 | 39,700 | 38,700 |
| Garrisons, TAOM alone | 109,200 | 114,300 | 110,900 | 111,000 | |
| Garrisons, with this mod | 81,200 | 81,100 | 75,500 | 77,500 | 88,400 |
| Fiefs that changed hands (by siege), TAOM alone | 0 | 28 (15) | 91 (46) | 99 (50) | |
| Fiefs that changed hands (by siege), with this mod | 0 | 35 (19) | 87 (44) | 100 (50) | 184 (92) |
| Strength of the Shadow against the Free Peoples, TAOM alone | 1.22 | 1.18 | 1.11 | 1.15 | |
| Strength of the Shadow against the Free Peoples, with this mod | 1.49 | 1.42 | 1.28 | 1.22 | 0.91 |

- **Soldiers are scarce, the war is not.** Lords lead about a third fewer men and garrisons are a quarter smaller, yet armies, sieges
  and conquests come as often as in TAOM alone.
- **The first year is a drought.** Every notable's empty slots fill again after 84 to 126 days, so recruits fall from 34,000 on the
  first day to 6,500 on day 70 and come back to 25,700 by day 120.
- **Either side can win.** The Shadow had 150 fiefs on day 90 (141 at the start) and 134 on day 160. The Goblins, Blue Craig,
  Rohan and Lothlórien lost their last fiefs between day 123 and day 137. In an earlier run Rohan held 17 fiefs on day 78.
- **Captive lords** stay few enough: at most 230 of the Shadow's 1,008 and 81 of the Free Peoples' 405, as in TAOM alone (241 and 51),
  so the slower escapes keep Calradia's numbers here.
- **Starvation:** never more than two lords' parties at a time.

## Tests

`tools\autotest.ps1 -Taom` runs the scripted tests in Middle-earth, `-World` writes down what the world is made of (peoples,
troop trees, kingdoms, game rules, patches that meet) and each fief that changes hands, and `-MakeSave` makes the single-player
campaign that a hosted test starts from. Every long run has a table of the realms' armies, losses, recruits and captive lords
every ten days; `-BattleSides` lets two peoples fight each other. A hosted test compares the whole world in both games each day.
`tools\dev\test-setup-middle-earth.ps1` tests the setup with a made-up TAOM and a stand-in for its makers' server
(docs/DEV_GUIDE.md).
