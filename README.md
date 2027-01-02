# Scarcity & Steel

A Mount & Blade II: Bannerlord overhaul for a two-player campaign with the Bannerlord Coop mod. Soldiers are
precious and defeat is costly; armour matters; the AI campaigns like a real commander. Every feature has
its own on/off switch, and every number can be changed (the defaults are the design values).

- **Game:** Bannerlord **v1.5.7** (Steam), with or without the **War Sails** DLC (v1.3.7, since 1.17.0). In co-op both of you
  have it on or both have it off, and a campaign keeps what it was begun with. The setup sees whether it is installed.
- **Co-op:** Bannerlord Coop **v0.1.9** (optional: the mod also works in single-player, with Coop enabled or not).
  The mod counts a game as co-op only while a Coop session runs. For pure single-player play, switching Coop off is
  still recommended: once you host or join, Coop's own patches stay active until the game closes.
- **No other mods needed.** Harmony is bundled; it doesn't use ButterLib, UIExtenderEx or MCM. Only official
  TaleWorlds modules are dependencies.
- **Middle-earth** (since 1.9.0): the same mod also plays with *Tales from the Age of Men*, the Lord of the Rings overhaul,
  from a setup of its own. [What you get there](#middle-earth-with-tales-from-the-age-of-men).

## Install

- **The setup.** `ScarcityAndSteel-Setup.exe` installs Scarcity & Steel and Coop, checks everything else and starts
  the game for co-op ([below](#co-op-setup)). It is how the mod is shared: there is no Workshop item, and each update
  comes as a new setup exe. `ScarcityAndSteel-MiddleEarth-Setup.exe` does the same for
  [Middle-earth](#middle-earth-with-tales-from-the-age-of-men).
- **Manual:** copy the `ScarcityAndSteel` module folder into
  `steamapps\common\Mount & Blade II Bannerlord\Modules`.

For single-player, enable **Scarcity & Steel** in the launcher's Singleplayer → Mods tab (setup starts co-op games
itself). Required: Native, SandBoxCore and
Sandbox. Optional: StoryMode and CustomBattle. Coop is needed only for co-op.

The launcher may ask you to confirm before "loading unverified code". It does this for every mod that contains code
(Coop included), because the Steam version of the game has no mod verifier.

## Co-op setup

`ScarcityAndSteel-Setup.exe` gets one PC ready for co-op, also one that has nothing but Bannerlord. The host sends their
copy to the friend, and both run that same file: it carries Scarcity & Steel inside it, and its first line shows the
**mod build**, which must match on both PCs. For Middle-earth `ScarcityAndSteel-MiddleEarth-Setup.exe` works the same way; what
it does beyond this is in [its own chapter](#setting-it-up). A PC can have both, and each one starts its own world. Each run:

1. **Checks** Steam (running and signed in), the game (the Steam version, v1.5.7, with all its official modules and the
   Microsoft C++ files it needs), that the game's folder can be written to, Bannerlord Coop (v0.1.9) and Scarcity &
   Steel. An installed Coop or Scarcity & Steel passes only if every file matches, so a partial or different copy is
   caught too.
2. **Fixes what it can**, after asking: it starts Steam; downloads Coop v0.1.9 from the Coop team's GitHub release and
   checks it against the release's SHA-256; installs Coop into the game's `Modules\Coop` and Scarcity & Steel into
   `Modules\ScarcityAndSteel`; and removes the "downloaded from the internet" block from their files. A module
   folder it replaces is first copied to `%LOCALAPPDATA%\ScarcityAndSteelSetup\backup`; the copy goes when the new files
   are in place and checked. It never asks for administrator rights.
3. **Lists what only you can do** and checks again when you press Enter: sign in to Steam; start Bannerlord from Steam
   once, so that Steam installs the C++ files; close the game; unsubscribe from a Steam Workshop copy of Coop or
   Scarcity & Steel, because the game would find two copies (setup opens the Workshop page); bring the game to v1.5.7 in
   Steam; or let Steam repair its library folder when the game's folder can't be written to (Steam → Settings → Storage →
   the library's menu → *Repair Folder*).
4. **Cleans up** once everything passes (since setup 1.8.0.1), so nothing piles up on the PC. It deletes what setups
   left behind (copies of replaced versions, Coop downloads, unfinished installs) and Coop's start-up log
   `BootPatches.log` in the game's folder, which Coop never empties, once that is over 1 MB. Into the Recycle Bin go
   Coop's crash reports older than 14 days and older copies of this setup in the same folder. Your saves, your settings
   and the saves a moved campaign replaced always stay. It says what it removed; the log below has every file.
5. **Starts the game.** You choose host or join. Setup starts Bannerlord with exactly `Native,
   SandBoxCore, Sandbox, StoryMode, CustomBattle, Coop, ScarcityAndSteel`, whatever the launcher has ticked (it
   doesn't change the launcher's list), and prints the steps for hosting or joining. Hosting starts Coop's server
   from inside the game, so there is no separate server to set up. Setup's window stays open with the steps and closes
   by itself a few seconds after the last Bannerlord window.

Start co-op through setup each time; it checks again first. Run it as yourself, not with "Run as administrator": then it
won't start Steam or the game. Windows may warn that it protected your PC from an unrecognised app, because the exe isn't
signed: choose More info → Run anyway. On a Windows 11 PC with **Smart App Control** on there is no such button, because
it blocks every unsigned program and has no exceptions: it would have to be switched off in Windows Security → App &
browser control. It protects the whole PC, so read what Windows says there first; an up-to-date Windows can switch it on
again later. Setup's log is `%LOCALAPPDATA%\ScarcityAndSteelSetup\setup.log`. `ScarcityAndSteel-Setup.exe --check` only
checks (exit code 0 means ready), and `--help` lists the other options.

The host's PC runs Bannerlord twice, the player's own game and Coop's server, which takes about 6 GB by itself. Setup says
so when the PC has less than 16 GB of memory.

This setup downloads nothing but the one Coop file. Apart from its own log, that download and its copies in
`%LOCALAPPDATA%\ScarcityAndSteelSetup`, and a campaign you move, it writes only into the game's `Modules` folder: no
service, no scheduled task, nothing that starts with Windows, no registry entry. To go back to an older version, both
players run that version's setup; keep it in a folder of its own, because a newer setup clears older ones away beside
itself. To remove everything, delete `Modules\Coop`, `Modules\ScarcityAndSteel` and
`%LOCALAPPDATA%\ScarcityAndSteelSetup`.

Scarcity & Steel sends nothing over the internet by itself. Coop does, as v0.1.9's source shows: while somebody hosts, its
server tells the Coop team's statistics service Coop's version, when the server started and how many players are connected
(every 90 seconds, sooner when the number changes), and counts every battle that begins. No names and no Steam accounts are
in it, and Coop has no switch for it. Since v0.1.9 Coop also shows the Coop team's news on the main menu, which it loads
from bannerlordcoop.com.

### Moving the host to another PC

A co-op campaign is more than its save: Coop keeps who plays which character in a second file beside it. Setup packs
everything that belongs together (1.7.6, DECISIONS ST17):

1. **On the old PC:** quit the game and wait until the server's window has closed. Start setup, answer **M** (move) and
   pick the save, normally the newest. It writes `ScarcityAndSteel-Campaign.zip` beside itself, or on the desktop: the
   save, Coop's player file, the mod's settings and control groups, and Coop's gameplay settings.
   If Bannerlord is already gone from that PC, setup doesn't get as far as that question. Then open a terminal in
   setup's folder and run `.\ScarcityAndSteel-Setup.exe --pack "<name of the save>"`, which doesn't need the game.
2. **Copy two files** into one folder on the new PC: that package and `ScarcityAndSteel-Setup.exe`. The package names the
   players' Steam accounts, so keep it private.
3. **On the new PC:** sign in to Steam, start Bannerlord from Steam once and close it again, then start setup. It finds
   the package, checks every file in it and asks whether to put the campaign on this PC. Files it replaces are first
   copied to `%LOCALAPPDATA%\ScarcityAndSteelSetup\campaign-backup`, where they stay; if the save there is newer, the
   answer is No unless you type Y.
4. Choose **H** (host), then *Host Co-op Sandbox* → that save.

Coop knows players by their Steam account, so everyone keeps their character as long as they use the same account as
before. If Coop asks someone who already has a character to create one, close the server without saving and check which
account they use. One Steam account can't play on two PCs at the same time. From then on host from the new PC only: the
old PC's copy doesn't get the progress made there.

If a game crashes, `ScarcityAndSteel-CrashReport.exe` collects the files that explain it into one zip: see
[Logs and troubleshooting](#logs-and-troubleshooting).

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
- **The host's settings apply to everyone.** The host's main-menu settings (*Scarcity & Steel* in the main menu, or
  `settings.ini`) apply to every campaign the host plays or hosts, saved ones included (since 1.7.2): the host's
  server runs the campaign with them, and every player who joins gets the server's campaign. When you join, the mod
  shows the settings' fingerprint; if your own settings differ, a yellow note says how many values differ (your
  personal Interface settings don't count). Clients can't change the campaign's settings. To change them, the host
  changes the main-menu settings and hosts again.
- **Hosting:** the normal way is **Host Co-op Sandbox** from the game's main menu (Steam). Coop then starts its
  server process with the host's own module list, so there is nothing extra to install.
  [COMPATIBILITY.md](COMPATIBILITY.md#hosting) has the steps. If a small window says "Game shut down unexpectedly on previous
  session" and offers safe mode, choose **No**: the server asks only because your own game is running, and it waits for the
  answer.
- **New in Coop v0.1.9** (with 1.8.0): a click on the map starts the time when it stands still, a double click runs it
  fast; a siege can go on in the lord's hall once the walls are won; four more of the game's quests work; places where a
  battle was fought can be searched and give a few men; the kingdom window opens by itself when a fief is voted on; you
  can stay in a town that turns hostile until you leave it; a player who loses the connection in a tournament keeps the
  place until they pick *Continue tournament* or *Leave tournament* in that town; the main menu shows the Coop team's
  news. After joining, the first click on the map can do nothing: click again.
- **Dedicated server: untested.** Coop's standalone dedicated server is a separate program, published for Windows with
  v0.1.9. The TaleWorlds dedicated server runs on .NET 8 from game v1.5.6. Scarcity & Steel is untested there. If you
  try it anyway (untested): copy the module folder into the server's `DedicatedServer\engine\Modules` and add
  `ScarcityAndSteel` after `Coop` in the module list in `server-config.json`.
- **When you stop** (1.7.6): just quit your game. Coop's server, the second Bannerlord window, saves the campaign and
  closes by itself half a minute after the host has quit and nobody is connected any more. If the host's game crashed, or
  a friend played on after the host had left, it waits ten minutes first, so people can come back
  (`coop.server_close.*`). It saves as `coop_closed_1`, `_2` or `_3`; next time, host the newest save. After a crash,
  answer the game's crash window: until then Windows keeps the crashed game in memory.
- What runs where, how each feature's state reaches both players, save safety and known co-op limits:
  [COMPATIBILITY.md](COMPATIBILITY.md). The first-session checklist: [PLAYTEST.md](PLAYTEST.md).

## Middle-earth: with Tales from the Age of Men

Since 1.9.0 there is a second setup. `ScarcityAndSteel-MiddleEarth-Setup.exe` brings Scarcity & Steel and Bannerlord Coop into
*Tales from the Age of Men* (TAOM), the Lord of the Rings overhaul by Team TAOM: its map, its 30 realms, its War of the
Ring, and this mod's recruit shortage, campaign AI, armour, sieges and everything else in the list below. It is the same
mod as in Calradia. It notices TAOM when the game starts and fits itself to it.

| Part | Version |
|---|---|
| Bannerlord (Steam) | v1.5.7 |
| Tales from the Age of Men | Public Build v2.0.42.3 |
| Bannerlord Coop | v0.1.9 |
| Scarcity & Steel | v1.17.0 |
| War Sails | v1.3.7, optional: on for both or off for both |

### Setting it up

Give your friend the same setup file; both of you run it. It does what the [co-op setup](#co-op-setup) does, and also:

1. **Downloads TAOM** from its makers' own public server, the one their launcher uses, straight into the game's `Modules`
   folder: 26 GB, about 35 minutes with 100 Mbps. Every file is compared with the makers' list. You can close setup in
   between; the next run goes on where it stopped. If that server can't be reached, setup offers TAOM's own launcher instead
   (Windows asks for administrator rights for that one). The server only has the newest TAOM. Should that one be made for a
   newer Bannerlord one day, setup says so instead of installing it, and you need a newer setup.
2. **Installs TAOM.CoopCompat**, a small module by TAOM's community (MIT licence) that keeps the momentum of the War of the Ring,
   the careers and the purchases in TAOM's armouries the same for both players.
3. **Changes two of the game's graphics settings** (`Configs\engine_config.txt`): Terrain Quality goes up to Medium if it is
   lower, which TAOM's map needs, and `keep_shader_cache_on_module_change` goes on. Without that one the game throws away the
   shaders it has built whenever the list of mods changes, and each switch between Calradia and Middle-earth would cost minutes.
4. **Starts the game** with TAOM's modules, Coop and this mod, in the right order.

You need about 30 GB of free space in the game's drive. The host's PC runs the game twice and should have 32 GB of memory;
the other player's is fine with 16 GB. The first start with TAOM takes long, because the game builds its shaders once. The
first battles against each people load longer too, for the shaders of its troops: a minute or more, with a notice by TAOM.
The game isn't frozen then, so let it finish.

**Starting a co-op campaign.** Coop hosts a saved campaign. So the host first starts a new campaign alone (*Enter The Age Of Men* in
the main menu), makes any character, saves on the map and goes back to the main menu. Then *Host Co-op Sandbox* and that save.
Now each of you, the host too, makes the character you will play; the first one only opened the world. Next time, host the newest
save, and both characters are there.

### Features of Scarcity & Steel in Middle-earth

Everything here works as described under [Features](#features), with the differences named here. Settings for Middle-earth are
kept apart from Calradia's (`settings-middle-earth.ini`); change them in the same window (Ctrl+F10).

| Feature | In Middle-earth |
|---|---|
| **Recruit shortage** | The same: 30 recruits for each notable, and an empty place stays empty for a year or more, in towns, villages and also in TAOM's castles, which have notables of their own. Which troops they offer is TAOM's. |
| **No free troops for the AI** | The same. TAOM raises the first armies of the realms it adds during the first two days; the shortage starts after that. |
| **Tavern mercenaries** | Four times rarer than in the game instead of five (DECISIONS ME19). |
| **Recruiting rights, Allow/Deny for lords, rights between the two players** | One simpler rule for players and AI lords alike, without fee, premium or clan tier: in a town, castle or village of another clan a lord recruits when his clan serves its realm, as vassal or ruler (a player's clan serving as mercenaries doesn't count), or when his relation with the place's lord or with the realm's ruler is above 20 (`recruit.rights.realm_relation`); never at war. Your own fiefs are kept to your clan until you allow others: on the Clan screen's Fiefs page, *Allow* opens a fief to that rule, and the row *Lords, clans, realms* allows a lord, a clan or a whole realm by name in all your fiefs (*Deny* takes them off again). The other player's answer, asked in the game, still comes first (DECISIONS ME18). |
| **Cheap recruits at home, forced recruits that come back over a year** | The same, in castles too. |
| **Vassals keep together, the front line, small parties, lords who keep running, claimed towns as war goals** | The same. Lords weigh an enemy by strength instead of heads, because 80 elves are worth 200 men. |
| **Looters keep away from settlements** | The same. TAOM's spider broods and troll bands stay in their own haunts. |
| **Ransoms and slower escapes** | The same, also for TAOM's second chance to escape. |
| **Expensive armour, heavy throwables** | The same, at full strength: in six test battles between peoples the winners were the same as with TAOM alone, and the well-armoured side lost a third to half fewer men (DECISIONS ME17). A troll's skin is left as TAOM has it, and the bites of wargs and spiders hurt as TAOM means them to. |
| **Army templates and battle plans** | New ones: 40 templates for 30 peoples, from the Host of Minas Tirith to the Corsairs of Umbar, each with a battle plan. |
| **Battle-ready troops, spears first, veterans keep together** | The same. |
| **Cavalry AI, Follow Me, stronger charges, vulnerable horses, horse crashes** | The same for horses, camels and mules. Wargs, rams, elk and elephants keep TAOM's health and damage. |
| **Skill tree, experience pool, both perks of a tier, ×4 experience, faster companions, experience for victories** | The same, beside TAOM's careers. A *Career* button in the skill tree opens your career. |
| **Party size by clan tier, more companions, wages, workshops, every start unlocked, control groups** | The same. Upgrades cost 4 times the game's price instead of 7, because TAOM's better recruits already cost twice as much. |
| **Approval, unrest, taxes, noble tax, the Governance window** | Off: there is no government to manage. Loyalty, security and taxes are the game's and TAOM's own (DECISIONS ME20). |
| **Food from villages, raids, refugees, hoarding, livestock** | The same rules, on TAOM's larger amounts. |
| **War exhaustion, claims, AI war and peace** | The same for wars that can end. In the War of the Ring the Free Peoples and the Shadow fight to the end: the mod knows those wars and offers no peace there. |
| **Sieges: stronger defenders, auto-resolve at 1:2, patient AI, more ammunition, hand-thrown stones, mercenaries keep what they take** | The same. |
| **A tournament in every town, the tournament list, trade tips, development on the map** | The same. |
| **Three tournament prizes** | In co-op. In single-player TAOM lets you choose a prize when you join, and that stays. |
| **RTS camera and command system** | The same. TAOM's own camera (the Seat of Seeing) and its Marshal's Word switch themselves off beside it. |
| **Co-op: marching together, sieges together, tournament duels, parties that react in time, the server that closes by itself, the repairs in battles** | The same. And two things TAOM by itself doesn't have in co-op: both players get the pages in which it tells the story of the War of the Ring, and both have its *Extra Fast Forward* button (▶▶▶) on the map bar. |

### What stays TAOM's

Where TAOM has its own version of something, TAOM's is used and this mod's is off:

- **Cleaving swings**: TAOM's.
- **Culture**: a conquered settlement takes its new owner's culture, as TAOM does it, but at once: within the hour after the
  fighting there ends instead of after TAOM's *Days To Convert*, and with as many recruits as it had, now of the new people,
  so orcs who take a town of Gondor recruit orcs there (`recruit.conquest.at_once`, DECISIONS ME21). This mod's mixture of
  cultures is off. Who may recruit which people stays TAOM's: realms of the Free Peoples and of the Shadow get no
  recruits from each other's peoples, and troops of the other side desert.
- **"Reunify the Empire"**: there is no empire to reunify. The War of the Ring takes its place.
- **Recruits by people and region**: TAOM's, without this mod's shares for noble recruits.
- **Knockdowns by riders**: TAOM's, by the weight of the beast and the strength of the race.
- **Better troops in auto-resolve**: TAOM's own weight for them. This mod's armour counts in the battles you fight, not in
  simulated ones, where it would give the few well-armoured peoples an easy war.
- **Tournament bets**: TAOM's, which are higher than the game's already.

Everything TAOM adds is there: careers, races, realms and their feats, the War of the Ring, its quests and battles. Some of it is
off for both players in a co-op session, by TAOM's own choice, for example the Eye of Sauron's hunters and the choice of
troops before an assault.

### Good to know

- TAOM may tell you at the main menu that it "already provides Harmony" and other libraries when you are subscribed to their
  Steam Workshop copies. Press *Ok*. Your other mods may need them, so you can leave them.
- If you would rather have TAOM's camera, switch `rts.enabled` off.
- TAOM's *Extra Fast Forward* (▶▶▶ on the map bar) works together with this mod, alone and in co-op. On the test PC a day took 10 to
  12 seconds with it in single-player and 19 to 30 in a hosted game. TAOM's key for it (E) works in single-player only: it also
  turns the camera, and in co-op that would start the time for both of you.
- *The Long Defeat*, TAOM's wave mode in the main menu, can be played alone. Its co-op version needs a newer Coop than v0.1.9.
- *Dual Wield* comes with TAOM but isn't started with it here. A campaign begun with it in TAOM's launcher may miss its weapons.
- Both players need the same version of TAOM. When its makers publish a new one, setup says so and offers it; agree on it
  with your friend first.
- Scarcity & Steel contains nothing of TAOM and changes none of its files. TAOM is made by Team TAOM: <https://taommod.com>, and on
  [Nexus Mods](https://www.nexusmods.com/mountandblade2bannerlord/mods/7748), where you can endorse and support it.

## Features

<!-- FEATURES:BEGIN -->
Every feature can be switched off and every number changed. Ctrl+F10 opens the settings screen in the main menu and
on the campaign map (also there in the Esc menu as *Scarcity & Steel*, and in the main menu as an entry). Your
settings apply to every campaign you play or host, saved ones included. The other hotkeys work on the campaign map
only (Ctrl+F11 also in the party screen). Setting
keys are shown in `code`; the full list is under [Settings](#settings). What has been tried in co-op, and what hasn't yet, is in
[COMPATIBILITY.md](COMPATIBILITY.md#testing-status).

### War Sails (1.17.0)

The mod works with the War Sails DLC and without it. In co-op both of you have it on or both off, and the campaign must have been begun with it. The
setup starts the game with War Sails when it is installed; W switches it off.

- **At sea** the free camera and the command system work as on land, in co-op too: from the camera your other ships take *Engage*, *Stop* and the rest.
- **Lords and the sea:** the mod's extra orders for AI lords (help, refuge, muster, follow an army) pass over places without a road by land. Where
  lords sail is the game's own decision.
- **The Ashen Host** lands on the mainland, never on an island.
- **The Chronicle** names battles at sea.

### 1. Recruitment scarcity

- **Five times the recruits, refilling over a year or more** (`recruit.slots.*`, `recruit.slow_refill.*`): every
  notable offers 30 recruits instead of 6, in a bigger recruitment screen. An empty slot refills on a random day
  between one year and a year and a half after it was emptied (84 to 126 days), never sooner; in single-player,
  hovering an empty slot says roughly when. Relation and perks open the slots five at a time, where the game opens
  them one by one. AI lords can take up to five recruits from a notable at each visit.
- **No free troops for the AI** once the campaign has started (`recruit.no_spawn.enabled`): a new or defeated lord's
  party starts with only the lord, garrisons get no free daily troops, rebels and minor factions get no free
  soldiers, and new vassals get no troops. Starting armies and garrisons are vanilla. Bandits, caravans, villagers
  and militia are unchanged.
- **Tavern mercenaries** (`recruit.mercenaries.*`): five times rarer than in the game (1.6.0): on a given day about
  one tavern in five has a group, of the game's size. Hiring them costs three times as much, for players and AI
  lords.
- **Recruiting rights** (`recruit.rights.*`): recruiting in someone else's town or village needs its lord's goodwill,
  and costs more. Relation 10 or more: granted, with a 50% premium for the lord (`recruit.rights.premium_percent`).
  From −10 to 9: you also pay a fee of 100% of the price (250% in all). Below −10, or at war: refused. Players need
  clan tier 2 to recruit from towns and villages at all (`recruit.rights.player_min_tier`; set it to 0 to recruit from
  the start). *Recruit troops* says why when it is refused, and hovering a locked recruit gives the reason. AI lords
  follow the same rules and pay the same.
- **Cheap recruits at home** (`recruit.own_fief.*`): in your clan's own towns and villages, recruits cost a quarter
  of the price, and nothing at all while your kingdom has the Serfdom or Noble Retinues policy. The same goes for AI
  lords.
- **Keep your fiefs' recruits to yourself** (`recruit.lord_access.enabled`, 1.7.6): on the Clan screen's Fiefs page,
  *Recruiting by lords* has **Allow** and **Deny** for all your fiefs at once and for each town and village of the
  selected fief. Where you deny it, lords of other clans, your own realm's included, recruit nobody, and neither they nor
  other clans' caravans hire in the tavern. Your own clan always recruits; the other player does once you grant them
  recruiting rights. Everything is allowed until you deny it.
- **Forced recruits come back over a year** (`recruit.forced.*`, 1.10.0): a village you force to give volunteers (*Take a
  hostile action*) gives the game's full number again only when it gave none for a year (84 days); sooner it gives that
  share, rounded down: of 24 recruits, 2 after the game's ten-day wait, 12 after half a year. Each time starts the year
  again, and the village loses hearth only for the recruits it gives. The option is greyed out while the village has none,
  and its tooltip says how many it can give. In co-op too.
- **Between the two co-op players:** *Ask {lord} for recruiting rights* in a town or village menu sends the other
  player a request. They answer in a pop-up, in their fief's menu, or by typing `!grant`, `!refuse` or `!withdraw` in
  a direct chat. Until they answer, `recruit.rights.partner_policy` decides (default: by relation, as with an AI
  lord). Rights they grant still pay them the premium.

### 2. Campaign AI and captivity

- **Vassals stay together in war** (`ai.cohesion.*`): AI lords of kingdoms at war avoid places where they would be
  outnumbered or alone in enemy land, prefer contested places where friends are, and regroup with a friendly lord
  when caught alone.
- **A front line** (`ai.frontline.*`): lords ride to defend their raided villages and patrol near the border.
- **Small parties** (under 50 healthy troops, `ai.small_party.threshold`) stay out of enemy land unless a friendly
  army or a bigger party is near, and trail a nearby friendly army without joining it.
- Peacetime and players' parties are left to the game.
- **Lords look after themselves** (`ai.caution.*`, 1.13.0), against players and other realms alike. They keep out of reach of
  enemies who would beat them, counted in hours of the enemy's travel, so a fast party is feared from further off. Raiders and
  besiegers leave before a stronger force arrives. Lords who come to relieve a place gather in a castle or town that the
  enemy needs four hours to reach, and set out together once they are strong enough, instead of one by one beside him.
- **They help a friend who has been caught** (`ai.help.*`, 1.13.0) when that makes the battle nearly even or better. A realm
  with two parties accepts longer odds than one with fifty, which would rather come back with the others.
- **Garrisons go to the front** (`ai.muster.*`, 1.13.0): at war, AI lords fetch men from towns and castles far behind the
  front, where 125 and 75 men stay, and leave some in weak places near it. Whole armies do so too. Players' fiefs are never
  touched.
- **Few large armies** (`ai.armies.*`, 1.13.0): an AI realm at war puts most of its lords into one army, and raises another
  only for a further serious enemy on its border.
- **AI lords train their troops** (`ai.troop_xp.*`, 1.13.0): their own party's soldiers earn XP every day, more under a lord
  with high Leadership and Tactics and of a high clan tier, much less at higher tiers. Three difficulties.
- **Looters keep away from settlements** (`ai.looters.*`, 1.5.0), in peace and war: looters never come within 20 map
  units of a town's gate (about 5 hours of their travel) and, unless they number 50 healthy troops or more, within 10
  of a village. They patrol open country instead, don't chase anyone into those areas and spawn outside them.
  Castles, hideouts and other bandits are unchanged. 1.6.0 fixes a game crash this rule could cause (also in 1.5.0):
  its search for a new patrol point could start from a point in the sea, which the game's map pathfinding crashes on.
- **Lords keep running from your army** (`ai.fleeing.enabled`, 1.7.6): a lord who sees that he can't beat a player's army
  runs as soon as it is near and keeps running. In the game he could stop after a few steps, wait for his next decision,
  or turn round on his way to a castle and walk into the army. He looks at the roads of the map, not only at the
  direction, makes for a castle or town he can reach before you, and can still be caught by a faster party or in a dead
  end. In co-op, parties near players also decide as quickly as in single-player again (`coop.map_reactions.*`).
- **Captivity:** lords' ransoms ×5 (`captivity.ransom.mult`). Captured lords escape 3 times more slowly when held in a
  party and 10 times more slowly in a dungeon (`captivity.escape.party_mult`, `captivity.escape.dungeon_mult`).
  Players' own characters keep the usual ransom and escape as usual.
- **The whole beaten army is captured** (1.16.0, `captivity.capture.enabled`): whoever wins, you or an AI lord, takes every noble and every
  soldier of the losing side who isn't dead or gone from the field. In the plain game three of four unwounded lords slip away and are back with a
  new party days later. In co-op the two of you take the captured nobles in turn, whoever did more of the fighting
  (`captivity.capture.players_share`). `captivity.capture.soldiers` sets how many unwounded soldiers are taken (100%; the plain game: 25%).

Together with no free troops, slow refills and expensive upgrades, a defeat is crippling.

### 3. Arrow logistics (removed in 1.4.0)

Removed in 1.4.0: ammunition works as in the base game again, with full quivers in every battle and no Ammunition
Supplies to buy or carry. A campaign saved with an earlier version loads as usual; its Ammunition Supplies are taken
out of every party and town when it is loaded.

### 4. Expensive armour

Armour values grow more the better the armour (`armour.*`): 14 becomes 17, 18 becomes 22, 25 becomes 35, 36 becomes
56 and 57 becomes 87. Clothing is unchanged. A fully armoured knight survives many blows from peasants. Item tiers,
prices and loot stay vanilla. Horse armour is included only with `armour.horse`.

- **Heavy throwables break shields** (`armour.shield_damage.*`, 1.5.0): a thrown javelin, throwing spear or throwing
  axe does 2.5 times the damage to the shield it hits, so a few of them break it. Throwing knives and stones, arrows,
  bolts and melee hits wear shields as before, and the man behind the shield takes no more damage.
- **Auto-resolve counts the armour** (`armour.autoresolve.*`, 1.5.0; whole effect 1.6.0): in auto-resolve, and in
  the battles AI parties fight among themselves, well-armoured troops take less damage too: what the armour curve does
  for them in a real battle (`armour.autoresolve.weight` 1; 1.5.0 used half), never below a quarter of the damage. So
  the better-armoured side wins more auto-resolved fights and loses fewer men, the more so the higher the tiers.
  Troops in clothing are unchanged, and the strengths shown before a battle stay the game's.

### 5. Culture army templates and battle tactics

- **Templates** (`army.templates.*`): each AI clan follows one of its culture's two army templates. Its lords recruit
  whatever they find while their party is small (under half of its vanilla size limit at war, a quarter in peace).
  Above that, they prefer recruits that fill the template's gaps, and they upgrade toward the template. Players'
  parties are never steered. With War Sails the Nords have two as well (1.17.0): a shield wall and raiders, infantry with
  some archers.
- **Recruit rarities** (`army.rarity.*`): each culture's noble line is offered at a share that suits its templates,
  for example about 60% Khuzait Noble's Sons but 10% Sturgian nobles. Castle villages still offer nobles first. The
  number of recruits is unchanged.
- **Battle tactics** (`tactics.*`): in field battles, AI-led armies fight by a plan from their commander's culture,
  matched to the troops actually on the field. Vlandian knights flank and charge again and again, Battanians hold
  high ground with their archers, Khuzait horse archers circle and shoot. The plan commits once the enemy has lost
  30% or after 150 s, and attacks all-out at 60% or 300 s; each plan adjusts these (shock armies go in sooner,
  Fians later). A clearly losing army falls back to the game's own tactics, retreat included. A message names each
  army's plan.
- **Battle-ready troops** (`tactics.troop_wake`, 1.3.1): a fix for troops that stood idle in a shield wall and didn't
  charge on F1 F3. Soldiers the game left unalerted or AI-paused after deployment are woken the way the game wakes
  everyone when a battle starts: every second, and at once when you order a charge. Troops that already fight are
  left alone.
- **Spears first** (`tactics.spears.*`, 1.6.0): AI soldiers carrying a spear, pike, glaive or lance and a sword, axe,
  mace or dagger fight with the polearm. They may switch to the sidearm while more enemies on foot are within 2 m
  than mounted enemies within 50 m (and for 3 s after), then take the polearm back up. Bows, crossbows and throwing
  weapons stay the game's choice. In battles and sieges, for your troops and the AI's; in sieges (1.7.0) only as a
  preference, never a forced switch, and men at engines, stone piles and ladders are left alone.
- **Veteran infantry keep together** (`tactics.cohesion.*`, 1.6.0): a tier 4 or higher foot soldier who is alone
  (fewer than 2 men of his formation within 5 m) and ahead of the others of his formation around him, with no enemy at
  arm's length, slows to 35% of his speed until they catch up, so a lone veteran among recruits doesn't run ahead and
  get picked off. With his unit, level with or behind the others, or fighting, he moves at full speed, charges
  included. Field battles only since 1.7.0: sieges keep the game's own AI (`tactics.cohesion.sieges`, off, brings it
  back there).

### 6. Cavalry

- **Cavalry AI:** charging riders gallop from about 70 m (`cav.gallop.*`), switch to couchable lances
  (`cav.lance.*`) and pick different men so they don't clump (`cav.spread.*`). Lancers ride through infantry, re-form
  about 80 m beyond it and charge again (`cav.cycle.*`), and spur out when stuck in a crowd (`cav.push.*`). This also
  applies to your own riders when you order a charge.
- **Follow Me:** while you're mounted, your cavalry rides in a column right behind you (`cav.follow.*`).
- **Charges hit harder:** charge blows up to about 17% stronger at a gallop (`cav.impact.*`), a wider push-back and
  easier knockdowns (`cav.knockdown.*`), and heavy horses with armoured riders bowl men over by weight and speed
  (`cav.weight.*`).
- **Horses are vulnerable:** ×6 damage from spears, pikes and lances and, since 1.5.0, from thrown javelins and
  throwing spears (`cav.horse_damage.javelin_mult`); ×3.5 from arrows and bolts (`cav.horse_damage.*`). Throwing axes,
  knives and stones do normal damage.
- **Horse crashes** (`cav.crash.*`): a galloping horse that runs into a tree, rock, wall or fence, or onto a braced
  pike or a couched lance, and stops dead takes the damage its own charge would deal a man at that speed, and its
  rider may be thrown. A better horse, a better saddle and more Riding protect in equal parts: a tier 0 or 1 horse and
  saddle with Riding under 25 take all of it and throw the rider almost always at full gallop, a tier 6 horse and
  saddle with Riding over 200 none at all. Reining in never counts; stops against soldiers only with
  `cav.crash.men` (off). In battles, sieges and, since 1.6.0, tournament matches.
- **Charge fear** (experimental, off by default, `cav.fear.enabled`): men knocked down by a charge may run for a few
  seconds, then return to their ranks.

### 7. Skills

For every hero of a player's clan (player, companions, family):

- **No attribute or focus points:** every hero learns at one flat rate, all the way to the cap
  (`skills.flat_learning.enabled`, `skills.learning_rate`). Skill XP ×4 (`skills.xp_mult`), less 10% for everybody in
  your clan since 1.13.0 (`skills.clan_xp_percent`), up to level 350 (`skills.level_cap`; 2,332 before 1.13.0). Levels above
  350 from an older save stay, but rise no further.
- **AI lords learn the same way** (`skills.lords.*`, 1.13.0), at three quarters of a player's rate and up to 350 as well. They
  choose their own perks, one of each pair.
- **Companions and family learn faster** (`skills.companion_xp.*`, 1.5.0): their skill XP is multiplied by 5 on top of
  the ×4, less 15% for the perks they get free (next point) and the clan's 10%, so they learn about 15 times as fast as in the game. Your own character keeps ×4 (in co-op, each player's own
  character).
- **Companions and family take their perks by themselves** (`skills.auto_perks.*`, 1.12.0): both perks of every tier a
  skill reaches, at once and free. You only decide which skills their XP goes into: raise a companion's Polearm to 250,
  and they have every Polearm perk up to 250. In return they earn 85% of the skill XP they earned before
  (`skills.auto_perks.xp_percent`). It covers both players' clans, children too, and catches up on perks missing in an
  older save when it loads. Your own character's perks stay yours to pick.
- **Skill XP pool** (`skills.pool.enabled`): skills no longer level by themselves. XP earned in any skill goes into a
  pool that buys levels in any skill, at the vanilla cost.
- **The skill tree** (`skills.tree.*`): Ctrl+F9, or C and the character button on the map, open it instead of the
  game's character screen. Each skill is a tree from 0 to the cap: the game's perk tiers are its nodes, with the two
  alternative perks on either side, and a mastery stretch above the last tier. Buy +1, +5 or up to the next node, and
  take each perk when its level is reached. Your companions and family are in the same window; *Classic view* opens
  the game's own screen.
- **Perk descriptions:** every perk card shows the game's own description of what the perk does, its primary and
  secondary effect, without hovering; hovering still shows the game's tooltip. The tree scrolls and opens at level 0.
- **Both perks of a tier** (`skills.tree.both_perks`, `skills.tree.second_perk_percent`): once you have taken one
  perk of a tier, you can buy the other one as well, for 10% of the XP the skill needs to reach that tier (635 XP at
  25), paid from the hero's pool. Since 1.12.0 this is for your own character: companions and family get both free.
- **Cleave** (`skills.cleave.*`, your own character only): with Polearm above 250 swinging a two-handed polearm, or
  Two Handed above 250 with a two-handed sword, axe or mace, your swing cuts through the first man into the next, up to
  three men, each hit with less force (60%, then 36%). Thrusts, shield blocks and swings that do no damage stop at
  the first man as usual. In co-op each player's own character cleaves.
- **XP for winning** (`skills.awards.*`): a won battle (field battle, siege, raid or hideout) gives each of your clan's
  heroes in the winning parties 400 XP per point of the defeated side's strength. A tournament win gives 6,000 and a
  completed quest 4,000. Since 1.7.6 also in co-op battles you fight yourselves, which gave nothing before.
- **You spend everybody's XP** (1.12.0): companions' and family's XP waits in their pool until you spend it on the skill
  tree. Before, it was spent for them every hour; `skills.pool.auto_spend` = *Companions and family* brings that back, on
  the skill that earned the XP or on their best three skills (`skills.pool.auto_pick`).
- **In co-op**, each player spends their own character's and clan's pools in the same window. Each click, perk picks
  included, goes to the host, which checks it and spends (`skills.pool.coop_requests`). If that can't be used, the
  host spends every pool automatically each hour.

### 8. Party, clan and economy

- **Party size** grows steeply with clan tier (`party.size.*`): a clan leader's base size is 20, 47, 109, 255, 596,
  1,391 and 3,250 at tiers 0 to 6; other clan members get 60% of the leader's bonus. AI lords still judge their
  strength, their share of garrison troops and their army-template fill by the vanilla size, so they still form
  armies (`party.size.ai_vanilla_judgement`).
- **More companions** (`party.companions.*`, 1.5.0): a player's clan may have 5 times the game's companion limit: 15
  at clan tier 0 and 5 more for each tier, 45 at tier 6, with the perks' bonus multiplied too. AI clans keep the
  game's limit.
- **Economy:** wages ×0.2 (`economy.wages.mult`), troop upgrades ×7 (`economy.upgrade.mult`), workshop income ×10
  (`economy.workshop.mult`).
- **Every sandbox start unlocked** (`economy.starts.unlock_all`, 1.5.0): on the new-campaign screen the king, vassal
  and mercenary starts (and the naval DLC's fleet admiral, if you have it) can be picked without having reached them
  in an earlier campaign. The game's own unlock record is not changed, so switching it off brings the locks back.
  Single-player only: Coop players create their characters without this screen.
- **Control-group presets** (`control_groups.*`): give each troop type and tier its own control group, 1 to 8 (Ctrl+F11
  in the party screen or on the map). The presets apply when a battle you command starts, and again after
  deployment.
- **Control groups button** (`control_groups.party_button`): the party screen has a *Control groups* button at the
  bottom, above *Cancel* and *Done*, that opens the presets. They work with any number of troops, from your next battle on.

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
  `culture.nameplate.on_map` is on (off by default). The console command `sns.culture` shows the details.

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
- **Donate food** (1.11.0, `food.donation`, `food.food_per_item`): the town and castle menus of every fief one of you owns
  have *Donate food to the stores*. Pick how much of each food to give, or *Fill the stores*; it goes straight from your
  baggage into the fief's stores, as much as fits. Each of you can feed the other's fiefs too.
- **Your fiefs eat from the market** (1.11.0, `food.market_feed*`): when a town of yours has food for fewer than 10 days, it
  takes grain and fish, nothing else, from its own market every day until the stores last 20 days, and goes on doing so
  under siege. It is free; `food.market_feed_price` makes you pay the town for it. Castles have no market: yours take what
  the nearest town of your clan can spare, as long as neither is besieged. They also eat once right after a campaign
  has loaded. A town that had run out of food and gets at least 3 days' worth again, from you or its market, starts its days
  towards a rebellion over (`food.relief_calm_days`).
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
  else, make no peace with each other below 70 exhaustion, go back to war soon after a peace, and never ally. They
  declare war on each other even while fighting abroad, unless a war has worn them down to 60 exhaustion.
- **AI war and peace** (`war.ai.*`): AI kingdoms seek peace from 60 exhaustion, whatever the game itself would do. An
  attacker with untaken claims refuses peace until its own exhaustion reaches 60, or the enemy's reaches 80
  (`war.ai.surrender_at`): a beaten enemy then gets its peace and pays a larger tribute for the claims not taken. A
  kingdom that has taken every town it claimed accepts peace. Exhaustion holds back new wars. A player who starts a war can always propose peace, but the AI
  won't offer it while the player's claims are untaken.
- **AI war goals** (`ai.goals.*`): AI lords favour sieges and raids on claimed towns, defend their own claimed towns,
  and avoid enemy targets more than a day from their land.
- Messages announce each war's claims and each peace's outcome (`war.messages.enabled`). The Governance window's
  *Wars* and *War goals* sections and the console command `sns.wars` show the details.

### 13. Sieges

- **Defenders are stronger** (`siege.defender.*`): in an assault on the walls (and the lord's hall after it), regular
  defenders have ×1.25 health and deal ×1.1 damage to attackers. Defending heroes take damage divided by 1.25
  instead, since their health carries back to the campaign. Sally-outs and battles outside the walls are unchanged.
- **Auto-resolve at 1:2** (`siege.autoresolve.*`): a simulated assault is an even fight when the attackers are twice
  the defenders.
- **Patient AI** (`siege.ai.*`): AI besiegers assault only with twice the defenders' strength and a ram or siege tower
  built (or a breach). Otherwise they keep the siege up and let the town starve.
- **Defenders guard the main gate** (`siege.gate_guards.*`, 1.13.0): men of AI commanders stand at the inner gate from the
  start, meet anyone who gets near it from inside, and shut it again at once when an attacker opens it.
- **Ladders are pushed off sooner** (`siege.ladder_watch.*`, 1.13.0): the nearest defender takes the fork while the ladder is
  still going up, pushes as soon as it touches the wall, also with a man far up on it, and fetches the next fork at once.
- **More ammunition for defenders** (`siege.ammo.*`, 1.7.0): in an assault the defenders have x4 their ammunition at
  wall level 1, x6 at level 2 and x8 at level 3: the stone piles and fire pots on the walls, the defenders' mangonels
  and ballistas, and every defender's arrows, bolts and throwing weapons (a quiver fills up again when it is down to a
  third, until the extra is used up). The attackers' ammunition is unchanged.
- **Hand-thrown stones hurt one or two men** (`siege.hand_stones.*`, 1.7.0): a stone thrown by hand from the walls
  hurts the man it hits and at most one more (the closest), instead of everyone within about a metre. Catapult stones
  and fire pots, thrown or launched, are unchanged.
- **Mercenary players keep what they take** (`siege.mercenary_capture.enabled`, 1.7.5): a castle or town that you take
  while serving a kingdom as a mercenary is yours, not the kingdom's, when only players' parties took part in the siege
  (in co-op the clan that led it gets it). It stays yours when the contract ends. If a lord of the kingdom helped, the
  kingdom votes on an owner, as in the game. While you own a castle or town the game doesn't let you sign a new
  mercenary contract; the one you have carries on.

### 14. Towns

- **A tournament in every town** (`towns.tournaments.*`): each runs its full 15 days and the next starts the day after.
  Besieged towns and towns in unrest have none, as in the game.
- **Tournament list at the arena** (`towns.arena_info.*`): in a town's arena menu, a panel beside the menu lists
  every town holding a tournament, nearest first, with the travel time at your party's speed and the prize, and the
  town you are in as "you are here". Each town's *Track* button marks it on the map (*Untrack* removes the mark);
  track as many as you like. The menu stays usable while the panel is shown. Its *Hide* button hides it, and the
  arena's *Tournaments elsewhere (N)* option shows or hides it.
- **Three tournament prizes** (`towns.tournament_prizes.enabled`, 1.5.0): a tournament awards an armour piece, a weapon
  and a standard instead of one prize, all from the game's own prize pool at about the value of the game's prize,
  which is one of the three. A party led by a player that wins gets all three; an AI winner gets the game's prize.
  The arena's menu, its tournament panel and the tournament screen name all three (Coop's own sign-up menu too, since
  1.8.0).
- **Bigger bets** (`towns.tournament_bets.*`, 1.5.0): you can bet up to 15 times as much on yourself in each round,
  2,250 denars instead of 150 (4,500 with Deep Pockets).
- **Trade tips** (`towns.trade_panel.*`, 1.5.0): in a town's market, a *Trade tips* panel lists the goods on sale that
  sell for more in another town, by the prices you have heard (the game's trade rumours, which its item tooltips
  show; each lasts 10 days). At any Trade skill it shows the best 3 goods and where to sell them; every 25 points add
  one figure (profit per item, how many you can afford and the total, a second town, how old the price is and how far
  the town is) and 2 more goods, up to 11 at Trade 100. *Hide* folds it to its title bar until you leave the campaign or load
  a save, and it steps aside while an item's tooltip is open.
- **Development on the map** (`towns.development.nameplate`): town and castle names show the building levels completed
  beyond what they started with, for example "Pravend [12]". The Governance window's *Development* section lists the
  buildings.

### 15. RTS camera (built in, 1.7.4)

RTS Camera and its Command System by Li Zhenhuan (MIT licence) are part of the mod: no separate download, and their
options are in the mod's settings (areas *RTS camera* and *RTS commands*, personal to your PC). Each part has its own
switch (`rts.camera.enabled`, `rts.command.enabled`, both on; a change takes effect the next time the game starts). With
the standalone RTS Camera modules enabled in the launcher, the mod's copy stays off and theirs runs.

- **Free camera** (M): leave your character and fly over the battle; the game's jump and crouch keys (Space and Z)
  raise and lower it, and Shift moves faster. Your character is handed to the AI meanwhile
  (`rts.camera.character_control`).
- **Orders from the camera**: the order menu opens with the free camera; with the command system, a middle click on
  one of your formations selects it and on an enemy formation orders an attack on it; Shift queues orders; formations
  moved together keep their places; volley fire for archers (Insert / Delete / End).
- **Keep commanding after you fall** (`rts.camera.keep_command_after_fall`, on): when your character goes down, the view
  goes to the free camera and you keep commanding every formation you commanded, until the battle ends. One of your
  troops stands in for you under AI control, so the game never hands your formations to the AI. In co-op each player
  keeps commanding their own troops.
- **Take over a troop** (' apostrophe in the free camera; ; semicolon to pick one with the mouse): play on as one of
  your soldiers.
- **Time controls** (/ pause, , slow motion, . fast forward) and **hide the interface** (Home). Single-player only for
  the time controls: in co-op each player's machine runs its own copy of the battle, which a pause on one would leave
  behind (DECISIONS RT4).

Every key is a choice in the settings, among keys the game leaves unbound, so none clashes with the game's keys or the
mod's own (Ctrl + F keys); keys never count while you type in a text box. In co-op the free camera and taking over a
troop are for battles only; town, village and arena missions are shared with the other player and stay as they are.

- **No crash between tournament matches** (1.10.2): when a match ends, the arena is cleared for the next one by removing
  the fighters still standing, and the RTS code asked the game about each of them as it went; that could close the game a
  few seconds after a match, as it did twice for a co-op player. It now leaves alone anyone who leaves the field without a
  body. The game's own tournaments clear the arena the same way, so single-player tournaments are covered too (DECISIONS RT8).

### 16. Your characters (1.11.0)

- **Rename anyone in your clan** (`characters.rename`): on the Clan screen's *Members* page, click a character's name (or
  *Rename*). It works for yourself, your family and your companions, as often as you like.
- **Edit appearance** (`characters.appearance`): the button beside it opens the face editor of the character creation, with
  everything it offers, for every grown member of your clan. It is free and changes looks only: skills, age, origins and
  story stay as they are. Two switches go further and are off, because they change more than looks: *gender too*
  (`characters.appearance_gender`, never for someone who is married or has children) and *Change age* (`characters.age`,
  18 to 90).
- **Exceptional soldiers become companions** (`characters.promotion*`): when a soldier of tier 5 or higher in your own party
  kills or knocks out 10 enemies in one battle, a window after the loot and prisoners offers to make them a companion. The
  companion has a name from their culture, the soldier's gear and slightly better skills (+15 on each combat skill they
  have). You may promote up to 3 per battle while your clan has room for companions; wounded soldiers count, the dead
  don't. Whoever you leave stays in the ranks as before. Battles you let the game decide offer nobody.

### 17. The Merchant's Guild (1.11.0)

- **One store for all gear** (`guild.enabled`): every weapon, armour, piece of clothing, shield and banner of every culture, in any
  number, at its standard price. Pick a counter, then *Everything* or one culture's make, and buy on the usual trade screen.
- **Where:** it travels (1.16.0, `guild.travels`). The caravan goes round the mainland and rests three days outside each city: Husn Fulq, Danustica,
  Vostrum, Poros, Zeonica, Jalmarys, Ortysia, Charas, Sargot, Marunath, Seonon, Epicrotea, Diathma, Saneopa, Phycaon, Onira, and
  back to Husn Fulq. Nobody attacks it and it never runs out of food. You can shop on the road as well. A line on the map says where it has
  set up, and every town's menu has *Ask where the Merchant's Guild is*. A round takes about 67 days (`guild.rest_days`, `guild.speed`). In a story
  campaign the Guild stays at the training field, which still trains you.
- **Prices** (`guild.price`, `guild.sell_price`): 100% of an item's standard value, whatever the towns ask that day. The
  Guild takes your goods at only 25%, and only against what you buy at the same time, so sell your loot in towns.
- **Mounts and their harness** are sold too, noble breeds included (`guild.mounts`), and all 45 banners (1.16.0). Test and unfinished items are not.
- Not in Middle-earth.

### 18. The Chronicle of Calradia (1.14.0)

- **Your campaign writes its own history** (`legends.enabled`): Ctrl+F8 on the map opens the Chronicle, a book with a page for
  every year. Battles get names, sieges, wars, deaths, weddings and fallen realms are written down, and each finished year
  gets a title of its own. Entries about your clan have a red mark. A campaign you already play starts with what the game
  still remembers of it, which is more about weddings than about battles. The book opens by itself the first time.
- **More pages:** *Great battles* with both armies and their losses, *Names of renown*, *Your rivals*, and *The realms*, which shows
  who held the land in every season. *Keep a copy* saves the whole book as a web page in
  `Documents\Mount and Blade II Bannerlord\Chronicles`, to read or share outside the game.
- **Lords earn names** (`legends.names.*`): the Wolf captures lords, Ironhand storms castles, the Unbroken has never lost, the
  Luckless hardly ever won. The name shows wherever the game shows the lord's. At most three living lords carry the same
  one. Your own clan's names stay as they are unless you allow it (`legends.names.players`).
- **Rivals** (`legends.rivals.*`): a lord who beats you, or whom you beat, remembers. After enough meetings they are your rival, then
  your sworn enemy, then your nemesis. They speak to you before a battle, drill their men harder for the next one (25% more
  daily troop XP per level), and beating them brings your clan more renown (15 per level).
- **A title card** (`ui.battle_card`) opens every larger battle, and every battle against a rival: its name, both commanders, both
  armies. **Every new year** (`ui.new_year`) is met with fireworks over the map. Both pass by themselves and take no clicks;
  each player can switch them off for themselves.
- In co-op the host's game keeps the book and both players read it; the rivals' page is each player's own.
- Not in Middle-earth.

### 19. The Ashen Host (1.15.0)

- **An invasion from the sea** (`ashen.enabled`): some days after you load the campaign the first of three signs is seen off the
  coast. Then a warlord nobody has heard of lands with an army larger than any single realm's, takes a town in one night and
  makes war on everybody. It burns on the campaign map, and so does every place it takes.
- **The War Table** (Ctrl+F6 on the map): your campaign's own map as a painted sheet with the Host glowing on it, its strength, its
  lords, the relics and the news. *Let them come now* skips the waiting. *Light the beacons* calls the nearest lords to ride with you for
  ten days.
- **A warlord to beat yourself**: he fights on foot in the first line, with a health bar, eight times your health, and a ring of fire each time
  he loses a third of it. Three captains are lesser versions of him. Beat him once and the war is over: his towns go back to their
  owners. Lords of the AI need three victories for that.
- **Battles by firelight**: pyres and red haze over the field, burning blades, burning arrows, men who catch fire.
- **Seven relics**, one from the warlord and one from each captain you beat: a burning blade, a second life, smoke that turns arrows, a war horn
  (I in battle), faster spurs, a standard your men don't run from, an eye that sees the whole Host. Give them to family,
  companions or other players on the War Table.
- **It comes back** after three years with another warlord (`ashen.return_years`; there are four). Strength, landings, the warlord's
  health and the fire are settings; [the feature page](docs/features/ashen.md) has the numbers.
- Not in Middle-earth.

### Saves

- **Saves load again** (1.5.0): a state too long for one saved string (the game's format caps a string at 32,767
  bytes; the volunteer refill timers pass that from a campaign's first day) is saved in pieces. Saves made with
  1.2.0 to 1.4.0 after a campaign's first day, which the game refuses with "Array dimensions exceeded supported
  range", load again: the mod reads the over-long text whole. No setting: it acts only on a save the game would
  refuse.

### Co-op

- **March together** (`coop.march.*`): in a co-op session, start a conversation with the other player's party and
  pick *Let's march together*. Your party then follows theirs on the map whenever you have given it nothing else to
  do, waits outside their towns, and moves to their nearby battles so you can join through the game's menu,
  commanding your own troops (`coop.march.join_battles`). Your own orders always come first. To stop, type
  `!march stop` in the chat, or pick *I will go my own way now* in a new conversation with them; your party then stops
  where it is. A march ends with the session.
- **Merging families:** use Coop's *join clan* or marriage. A player who joins the other player's clan keeps a clan
  leader's party size, and both players then develop the merged clan's companions and family in the skill tree
  (each player's own character stays theirs alone).
- **Duels in tournaments** (`towns.tournament_duels.enabled`, 1.5.0): when both players enter the same tournament,
  round one is fought one against one and you are drawn against each other, so it opens with a live duel, each of you
  controlling your own fighter. Tournament fights never change your health. A duel you can start anywhere isn't
  possible: Coop has no fight between players outside tournaments (v0.1.9 neither), and building one would need many private
  hooks into Coop's tournaments that can't be tested without two players (DECISIONS CO30).
- **Sieges together** (`coop.siege.*`, 1.6.0): when an enemy of both players besieges a town or castle, both of you
  can break in, also while its assault is being fought (Coop refused that with "Not available while a player is
  involved in this siege."), wait inside together and defend it together. A player who breaks in during the assault
  joins the running battle through the game's menu. The besieging lords decide to assault while a player waits
  inside, as in single-player; Coop by itself freezes them. (This part had no effect before 1.8.0.) "Assault the siege
  camp" stays unavailable while a player defends, as before. Not yet tried with two players (DECISIONS CO31, CO32).
- **Troops that appear off the map** (`coop.stray_spawns.*`, 1.7.0): when one player's game leaves a co-op battle,
  Coop hands the battle to another player, and the reserves it sent in afterwards were sent to the corner of the map,
  outside it, and the game then dropped them on whatever ground it found, possibly out of the fight. They now come in
  at their side's reinforcement point. In sieges the log notes once a minute when nearly all attackers have stopped
  moving, for bug reports (DECISIONS CO33).
- **AI soldiers leave items on the ground** (`coop.pickup_guard.*`, 1.7.1; since 1.8.0 in hideouts and lord's halls
  too): in co-op battles the AI soldiers don't pick up weapons, arrows or shields from the ground; players still do, and
  defenders still take stones and fire pots from the piles. The game's own search for something to pick up crashed a
  player's game in a co-op siege: it read an item already taken off the ground while Coop was keeping both battles'
  items the same. That game was running the attackers, which is why they froze on the other player's screen (DECISIONS
  CO34).
- **A horse that leaves before its rider is seen** (`coop.newborn_guard.*`, 1.12.1): the game keeps a new soldier hidden until
  he and his horse are loaded, and crashed when the horse was already gone. Coop caused that in battles with 2,000 soldiers
  and horses, where it holds new ones back and later applies their arrival, death and departure at once. Horses count: 1,000
  horsemen are 2,000. The hosting player can make battles smaller with `battleSize` (200-1000) in Coop's `mod-config.json`
  (DECISIONS CO47).
- **Parties near players react in time** (`coop.map_reactions.*`, 1.7.6): Coop let each party on the map decide only once
  every second or two, which is two hours and more of campaign time on fast-forward, so lords stood still while an army
  walked up to them. Parties within 30 map units of a player now decide as often as in single-player (DECISIONS CO35).
- **The server closes by itself** (`coop.server_close.*`, 1.7.6) once the host has quit and everybody has left, after
  saving the campaign (DECISIONS CO36).
- **Battles of a single-player save end for everybody** (1.9.0): a co-op campaign begins as a single-player save, and
  the battles going on in it at that moment stayed on both players' maps for good, because Coop never told them of
  their end. It does now (DECISIONS CO39).
- **No more stop-and-go at fast-forward** (1.9.0): when the host's PC couldn't keep up with fast-forward, the map on the
  players' screens ran for two seconds, stood still for two, and so on. It now runs evenly at the speed the host's PC
  manages (DECISIONS CO40).
- **The server has more time for the campaign** (`coop.server_map.no_party_names`, 1.9.0): its window drew the names of all
  parties in the world on a map nobody looks at. Without them a day at fast-forward in a hosted Middle-earth takes about
  25 seconds instead of 55 (DECISIONS CO41). Your own map shows the names as always.
- **Extra Fast Forward in co-op** (1.9.0, Middle-earth only): TAOM's fourth time button, ▶▶▶, is there in co-op too. Either
  player can press it, and the campaign runs at up to twice the speed of fast-forward for both, as fast as the host's PC
  manages; ▶▶ goes back (DECISIONS CO42).
- **No frozen world** (1.9.0): a campaign begun in single-player and saved in a town could stand still from its second hosted
  session on: the clock ran, but no army, lord or caravan moved, because the town's menu had opened in the server, where nobody
  sees it. That can't happen any more, and a campaign saved in that state recovers when you host it (DECISIONS CO43).
- **The server ignores your controller** (1.9.0): the server's window runs behind yours, and a game controller still reached it,
  so a button press in your own game could also click on the server's map and stop or start time for both of you. Behind
  other windows it now takes no input at all; brought to the front, it works as before (DECISIONS CO44).
- **Why a battle sends you back to the map** (1.10.1, co-op): when Coop's server makes the list of men a player's party takes
  into a battle and it comes out empty, that player's game leaves the battle with "your party's troop reserve was not
  received". The server's log (`ScarcityAndSteel_server.log`) now says for each player's party what that list would hold and
  why a man is left off, and warns when it would be empty, so the cause can be found (DECISIONS CO46).
<!-- FEATURES:END -->

## Settings

Your settings live in `Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\settings.ini`. The file is
rewritten at start-up so it always lists every setting with its description. They apply to every campaign this PC
plays or hosts (since 1.7.2): new campaigns, saved ones from their next load (the save's own copy is replaced, and
the mod's log lists what changed) and the co-op campaigns you host. In someone else's co-op campaign the host's
settings apply. Change them in the main menu (*Scarcity & Steel*, or Ctrl+F10), in a campaign you run (Ctrl+F10 or
Esc → *Scarcity & Steel*; a running campaign takes them at once) or in the file with the game closed.

Developer console commands (Alt + ~):

| Command | What it does |
|---|---|
| `sns.status` | Version, role (local / co-op server / co-op client), where the settings came from, their fingerprint, and each feature's state. |
| `sns.settings [filter]` | Lists settings (optionally only keys containing the filter) with current values. |
| `sns.set <key> <value>` | Changes a setting in your settings, for every campaign; a campaign you run takes it at once (not on a co-op client). |
| `sns.reset <key>` / `sns.reset all` | Back to the default. |
| `sns.save_defaults` | Saves the settings in force to `settings.ini`. |
| `sns.reload_defaults` | Re-reads `settings.ini`. |

Every setting, with its console key, default and range (generated from the mod's settings catalogue; also in
[docs/SETTINGS.md](docs/SETTINGS.md)):

<!-- SETTINGS:BEGIN -->
### General

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Verbose logging | `general.debug_log` | off | on / off | Writes detailed diagnostics to the Scarcity & Steel log file. Leave off for normal play. |
| Show feature errors in game | `general.error_popups` | on | on / off | Shows a red message the first time a feature hits an error in a session, so a misbehaving feature can be switched off. |
| Battle performance log | `general.perf_log` | on | on / off | Writes one line per battle to the Scarcity & Steel log: frames per second, how many frames were slow, the number of soldiers, and how long the game's own battle simulation took each frame. For finding the cause of lag; it costs nothing noticeable. |
| Battle performance profile | `general.perf_profile` | off | on / off | Also times every part of Scarcity & Steel that runs in a battle and adds the most expensive ones to that line. The timing costs a little itself, so leave it off unless you are looking for lag. |

### Recruitment

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Slow recruit replenishment | `recruit.slow_refill.enabled` | on | on / off | Town and village recruits refill over a year or more instead of days: every empty recruit slot refills on a random day between the two settings below. |
| Earliest refill (days) | `recruit.slow_refill.min_days` | 84 | 1 to 1000 | An empty recruit slot of a notable refills no sooner than this many in-game days after it was emptied (84 = one in-game year). The game's own refill modifiers (such as the campaign's recruitment-rate option) still lengthen or shorten the wait in proportion. |
| Latest refill (days) | `recruit.slow_refill.max_days` | 126 | 1 to 1000 | An empty recruit slot refills no later than this many in-game days after it was emptied (126 = a year and a half). Below the earliest refill, the earliest refill is used. |
| Forced recruits come back over a year | `recruit.forced.enabled` | on | on / off | A village forced to give recruits (Take a hostile action, Force notables to give you volunteers) gives the game's full number again only when it hasn't given any for the days below; sooner it gives that share of them, rounded down: of 24, 2 after a week and 12 after half a year. In co-op too. |
| Days until forced recruits are back | `recruit.forced.refill_days` | 84 | 1 to 1000 | How long a village needs after giving forced recruits before it can give its full number again (84 = one in-game year). |
| Conquered fiefs change culture at once | `recruit.conquest.at_once` | on | on / off | Middle-earth: Tales from the Age of Men turns a conquered town or castle and its villages to the new owner's culture a day or two later (its setting Days To Convert). With this on, that happens within the hour after the fighting there ends, so orcs who take a town of Gondor recruit orcs there. This takes the place of Days To Convert; TAOM's other conditions stay (if you have it wait for stable loyalty, it still waits). |
| More recruits per notable | `recruit.slots.enabled` | on | on / off | Each notable in towns and villages offers several times vanilla's 6 recruit slots (the next setting); the recruitment screen shows them in a grid. |
| Recruit slots per vanilla slot | `recruit.slots.mult` | 5 | 1 to 10 | Each of a notable's 6 vanilla recruit slots becomes this many (5 = 30 slots). Every slot refills on its own; relation and perks open them in groups, as vanilla opens single slots; AI parties take up to this many recruits per notable when they recruit. |
| AI can't spawn troops | `recruit.no_spawn.enabled` | on | on / off | After the starting armies, lords, clans, kingdoms and their garrisons only gain troops by recruiting volunteers, hiring mercenaries, taking garrison troops or recruiting prisoners. Bandits, caravans, villagers and militia spawn as usual. |
| Tavern mercenary changes | `recruit.mercenaries.enabled` | on | on / off | Tavern mercenaries follow the three settings below: how often a fresh group appears, its size and its hiring price. |
| Mercenary rarity | `recruit.mercenaries.rarity` | 5 | 1 to 50 | Tavern mercenaries are this many times rarer than in vanilla, where every town's tavern always has a group: at 5 a tavern has one on about one day in five (1 = vanilla). The game rolls a fresh group in every town on even days and in towns without one on odd days; a roll now finds a group only with the chance that gives this share. |
| Mercenary group size multiplier | `recruit.mercenaries.size_mult` | 1 | 0 to 3 | Multiplies the size of new tavern mercenary groups and their daily growth (1 = vanilla). |
| Mercenary hiring price multiplier | `recruit.mercenaries.price_mult` | 3 | 0.1 to 10 | Multiplies the price of hiring tavern mercenaries (regular mercenaries and caravan guards), for players and AI parties alike (1 = vanilla). |
| Recruiting rights | `recruit.rights.enabled` | on | on / off | Recruiting in a town or village needs the rights granted by the settlement's own lord. |
| Clan tier before players can recruit | `recruit.rights.player_min_tier` | 2 | 0 to 6 | Players can't recruit from towns or villages at all below this clan tier. |
| Relation for rights without a fee | `recruit.rights.free_relation` | 10 | -100 to 100 | A lord grants recruiting rights without a fee to anyone with at least this relation (the recruiting premium still applies). |
| Lowest relation for paid rights | `recruit.rights.paid_relation` | -10 | -100 to 100 | Between this relation and the relation for rights without a fee, rights are granted for a fee paid to the lord. |
| Rights fee (% of recruit price) | `recruit.rights.fee_percent` | 100 | 0 to 1000 | Fee paid to the settlement's lord per recruit when rights are bought, as a percentage of the recruit's price. It comes on top of the recruiting premium. |
| Recruiting premium (% of recruit price) | `recruit.rights.premium_percent` | 50 | 0 to 500 | Recruiting in another lord's town or village costs this percentage of the price more, paid to that lord, whenever he grants the rights: by relation, for a fee (the fee comes on top) or by the other player's answer. Your own fiefs and settlements without an owner have no premium; 0 turns it off. |
| Rights at the other player's fiefs | `recruit.rights.partner_policy` | Relation based | Relation based \| Always grant \| Never grant | How a human player's fiefs treat the other human player until that player answers in-game (see the next setting), or always when in-game answers are off. |
| Ask the other player for rights | `recruit.rights.partner_requests` | on | on / off | Co-op: ask the other human player for recruiting rights at their town or village from its menu. They grant (here or at all their fiefs) or refuse in a pop-up, a fief menu or by typing !grant / !refuse in a direct chat; their answer replaces the setting above for you, and nobody waits: until they answer the setting above applies. |
| AI respects recruiting rights | `recruit.rights.ai_respects` | on | on / off | AI lords only recruit where they hold rights (in Calradia paying the recruiting premium and any fee as players do) and don't travel to settlements where they have none. |
| Relation needed outside the realm | `recruit.rights.realm_relation` | 20 | -100 to 100 | Middle-earth: a lord lets the lords of his own realm recruit in his towns, castles and villages, and others only when their relation with him or with the realm's ruler is above this; a player's clan serving as mercenaries counts as others. No fee, no premium, for players and AI lords alike. A player's own fiefs are kept to their clan until they allow others (the Clan screen's Fiefs page). |
| Allow or deny lords in your fiefs | `recruit.lord_access.enabled` | on | on / off | A panel on the Clan screen's Fiefs page lets a clan's leader allow or deny everybody outside the clan recruiting in the clan's towns and villages, all at once or one by one (allowed until changed). Denied, lords of other clans get no volunteers there, and they and other clans' caravans hire nobody in the tavern; another player needs the leader's own answer (see the settings about rights). Off: the panel is hidden and nobody is denied; the choices stay in the save. |
| Cheaper recruits in your own fiefs | `recruit.own_fief.enabled` | on | on / off | Recruits in your clan's own towns and villages (a village belongs to the owner of its town or castle) cost less, for players and AI lords alike (the next two settings). |
| Own-fief recruit price (% of price) | `recruit.own_fief.price_percent` | 25 | 0 to 100 | What a recruit costs in your own fief, as a percentage of the normal price (0 = free). |
| Free under Serfdom or Noble Retinues | `recruit.own_fief.free_by_policy` | on | on / off | Recruits in your own fiefs are free while your kingdom has the Serfdom or Noble Retinues policy (the game's laws about lords raising troops from their tenants). Clans without a kingdom pay the percentage above. |

### Captivity and ransom

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Higher lord ransoms | `captivity.ransom.enabled` | on | on / off | Ransom for captured lords is multiplied (companions and regular troops are unchanged). |
| Ransom multiplier | `captivity.ransom.mult` | 5 | 0 to 50 | Multiplier on vanilla lord ransom. |
| Slower lord escapes | `captivity.escape.enabled` | on | on / off | Captured lords take longer to escape. |
| Escape time held in a party | `captivity.escape.party_mult` | 3 | 1 to 50 | Multiplier on the time a lord needs to escape while held in a party. |
| Escape time in a dungeon | `captivity.escape.dungeon_mult` | 10 | 1 to 100 | Multiplier on the time a lord needs to escape a castle or town dungeon. |
| Capture the whole beaten army | `captivity.capture.enabled` | on | on / off | Whoever wins a battle, player or AI, captures every noble of the beaten army. Without it three of four who weren't wounded slip away and raise a new party days later. Companions of a beaten player keep the game's chances. |
| Unwounded soldiers captured (%) | `captivity.capture.soldiers` | 100 | 0 to 100 | How many of the beaten army's unwounded soldiers the winners capture. 100 = all of them, 25 = the game's own share. Wounded ones are always captured. |
| Players share captured nobles evenly | `captivity.capture.players_share` | on | on / off | Co-op: players who win a battle together take the nobles in turn, whoever did more of the fighting. Off = by what each did in the battle. Allied lords get their part by what they did either way. |

### Party, clan and economy

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| More companions | `party.companions.enabled` | on | on / off | Your clan's companion limit is multiplied by the value below at every clan tier (vanilla: clan tier + 3, plus perks). Players' clans only; AI clans keep vanilla. |
| Companion limit multiplier | `party.companions.limit_mult` | 5 | 1 to 20 | Multiplier on your clan's companion limit: at 5, 15 companions at clan tier 0 and 5 more at every tier (45 at tier 6), perks included. |
| All sandbox starts | `economy.starts.unlock_all` | on | on / off | Every start on the new-campaign screen can be picked (king, vassal, mercenary and the naval fleet admiral) without first reaching that stage in another campaign. The game's own record of finished playthroughs is not changed. Single-player: Coop players create their characters without this screen. |
| Party size grows with clan tier | `party.size.enabled` | on | on / off | Party size limits grow at every clan tier, reaching the top-tier limit at the highest tier. |
| Party size at top clan tier | `party.size.top_tier_limit` | 3250 | 100 to 10000 | Base party size of a clan leader at the highest clan tier (before steward skill and perks). Battles still use the game's battle size and reinforcements. |
| Clan member share of the tier bonus | `party.size.member_share` | 0.6 | 0 to 1 | Parties led by clan members other than the leader get this share of the leader's clan-tier bonus (vanilla 15/25 = 0.6). |
| AI lords judge strength by vanilla size | `party.size.ai_vanilla_judgement` | on | on / off | AI lords decide whether they are strong enough to form or join armies, engage, or take troops from their garrisons by comparing their party with the size the game would normally allow them, not with the much larger limit. They can still recruit up to the larger limit. Off: AI lords read as nearly empty and rarely form armies. |
| Cheaper troop wages | `economy.wages.enabled` | on | on / off | Troop wages are multiplied, for players and AI. |
| Wage multiplier | `economy.wages.mult` | 0.2 | 0 to 5 | Multiplier on daily troop wages. |
| Expensive troop upgrades | `economy.upgrade.enabled` | on | on / off | Troop upgrade costs are multiplied. |
| Upgrade cost multiplier | `economy.upgrade.mult` | 7 | 0 to 50 | Multiplier on troop upgrade gold cost. |
| Richer workshops | `economy.workshop.enabled` | on | on / off | Workshop revenue is multiplied. |
| Workshop revenue multiplier | `economy.workshop.mult` | 10 | 0 to 100 | Multiplier on the daily income a workshop pays its owner. The workshop's own capital is unaffected. |

### Government and approval

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Population approval | `gov.approval.enabled` | on | on / off | A town's or castle's loyalty becomes its people's approval: each day it moves toward a target set mostly by food, then by living conditions (prosperity), security, taxes and, leniently, the realm's policies. |
| Approval rise per day (share of the gap) | `gov.approval.rate_up` | 0.1 | 0.01 to 1 | Each day a rising approval closes this share of the gap to its target. 0.10 is the game's own loyalty drift, so other mods' daily loyalty effects keep their size. |
| Approval fall per day (share of the gap) | `gov.approval.rate_down` | 0.15 | 0.01 to 1 | Each day a falling approval closes this share of the gap to its target: people anger faster than they forgive. |
| Most approval moves in a day | `gov.approval.max_daily_move` | 5 | 0.5 to 50 | The daily move toward the target never exceeds this many points. |
| Living conditions: poorest | `gov.approval.living_poor` | 46 | 0 to 100 | Approval target of a fed settlement at or below the poor prosperity mark, before security, taxes and policies. |
| Living conditions: richest | `gov.approval.living_rich` | 78 | 0 to 100 | Approval target of a fed settlement at or above the rich prosperity mark, before security, taxes and policies. |
| Poor town prosperity | `gov.approval.town_poor_prosperity` | 1500 | 0 to 50000 | A town at or below this prosperity has the poorest living conditions. |
| Rich town prosperity | `gov.approval.town_rich_prosperity` | 7500 | 1 to 50000 | A town at or above this prosperity has the richest living conditions. |
| Poor castle prosperity | `gov.approval.castle_poor_prosperity` | 400 | 0 to 20000 | A castle at or below this prosperity has the poorest living conditions. |
| Rich castle prosperity | `gov.approval.castle_rich_prosperity` | 1400 | 1 to 20000 | A castle at or above this prosperity has the richest living conditions. |
| Food running low below (days) | `gov.approval.low_food_days` | 14 | 1 to 120 | When stocks fall and would run out within this many days, approval starts to suffer, more as the last day nears. |
| Running out of food: most lost | `gov.approval.low_food_share` | 0.4 | 0 to 1 | Share of the living-conditions approval lost when the food is about to run out (stocks for less than a day). |
| Starving: approval lost | `gov.approval.starving_share` | 0.9 | 0 to 1 | Share of the living-conditions approval lost while the stores are empty. 0.9 sets a starving settlement's target near 5 to 8. |
| Security with no effect | `gov.approval.security_pivot` | 50 | 1 to 99 | Security at this level neither raises nor lowers approval. |
| Lawlessness: approval lost | `gov.approval.security_low` | 10 | 0 to 100 | Approval points lost at security 0 (in proportion between 0 and the neutral level). |
| Order: approval gained | `gov.approval.security_high` | 4 | 0 to 100 | Approval points gained at security 100 (in proportion above the neutral level). |
| Realm policies' strength | `gov.approval.policy_strength` | 0.5 | 0 to 2 | The realm's policies count at this share of the game's own loyalty effect (1 = as in the game, where +1 a day settles loyalty 10 points higher). |
| Buildings, issues, notables, governor | `gov.approval.other_strength` | 0.5 | 0 to 2 | The game's other daily loyalty effects (projects such as festivals, issues, notables' support, governor perks) count at this share of their own size. |
| Hardship of the poorest | `gov.approval.poverty_hardship` | 0.6 | 0 to 1 | How hard taxes bite in the poorest fed settlement (0 = like the richest, 1 = like a starving one). Hardship scales the tax effect. |
| Foreign rule: approval lost | `gov.approval.foreign_rule` | 10 | 0 to 50 | Approval points lost while none of the people share the realm's culture, fading as the realm's culture spreads (Settlement culture area; its conquest penalty multiplier applies too). Without the culture mixture: lost in full while the owner clan's culture differs from the settlement's. Replaces the game's daily owner-culture penalty. |
| Content from | `gov.approval.content_from` | 60 | 0 to 100 | The meter's content zone starts at this approval. |
| Approval drives unrest and rebellion | `gov.rebellion.enabled` | on | on / off | Unrest (the game's rebellious state: militia grows, tournaments stop) starts at the unrest line; a town can rebel only after its approval stayed at or below the rebellion line for the set number of days. Garrison and militia hold rebels down as in the game; castles never rebel. |
| Unrest at or below | `gov.rebellion.unrest_line` | 30 | 0 to 100 | A town or castle whose approval is at or below this is in unrest (the game's rebellious state; the game compares 'at or below'). |
| Rebellion possible at or below | `gov.rebellion.rebellion_line` | 15 | 0 to 100 | Rebels can rise in a town whose approval stayed at or below this for the set number of days. |
| Days before rebels can rise | `gov.rebellion.days` | 14 | 0 to 365 | Consecutive days at or below the rebellion line before the game's own rebellion check may start one. |
| High rebellion option: unrest line | `gov.rebellion.high_unrest_line` | 45 | 0 to 100 | With the campaign's high rebellion option, unrest starts at this approval instead (the game's own is 60 there). |
| High rebellion option: rebellion line | `gov.rebellion.high_rebellion_line` | 25 | 0 to 100 | With the campaign's high rebellion option, the rebellion line is this instead (the game's own is 50 there). |
| Warn about unrest in your fiefs | `gov.rebellion.warnings` | on | on / off | A message when one of your fiefs falls into unrest or below the rebellion line, and when unrest ends. |
| Fief tax rates | `gov.tax.enabled` | on | on / off | Each town, castle and village has a tax rate its owner clan's leader sets with a slider (percent of the game's tax). Approval suffers from high rates in proportion to hardship; village rates change hearth growth. |
| Default tax rate (%) | `gov.tax.default_rate` | 100 | 0 to 300 | Rate of every fief nobody has changed. 100 = the game's own tax. |
| Highest tax rate (%) | `gov.tax.max_rate` | 200 | 100 to 300 | The slider's top. |
| Tax rate step (%) | `gov.tax.step` | 10 | 1 to 50 | Tax rates move in steps of this many percent. |
| High taxes: approval lost | `gov.tax.high_weight` | 30 | 0 to 100 | Approval points lost at double the game's tax when hardship is full (starving); less in better-off places. |
| High taxes in rich fed towns | `gov.tax.min_hardship` | 0.15 | 0 to 1 | Share of the high-tax penalty that still applies in a rich, fed settlement. |
| Low taxes: approval gained | `gov.tax.low_weight` | 10 | 0 to 100 | Approval points gained at a 0% rate when hardship is full; less in better-off places. |
| Low taxes in rich fed towns | `gov.tax.low_base_share` | 0.3 | 0 to 1 | Share of the low-tax bonus a rich, fed settlement still gets. |
| Village taxes above 100%: growth lost | `gov.tax.village_hearth_high` | 0.25 | 0 to 1 | Share of a village's hearth growth lost per 100 points of tax rate above 100%. |
| Village taxes below 100%: growth gained | `gov.tax.village_hearth_low` | 0.1 | 0 to 1 | Share of a village's hearth growth gained at a 0% rate (in proportion between 0% and 100%). |
| AI lords adjust their tax rates | `gov.tax.ai.enabled` | on | on / off | Each day AI-owned fiefs move one step: down when approval is low or food short, up when approval is high and food plenty, back toward 100% otherwise. A player's fief never changes by itself. |
| AI lowers taxes below approval | `gov.tax.ai.low_approval` | 35 | 0 to 100 | AI lords lower a fief's rate while its approval is below this (or its food is short). |
| AI raises taxes above approval | `gov.tax.ai.high_approval` | 70 | 0 to 100 | AI lords raise a fed fief's rate while its approval is above this. |
| AI relief rate (%) | `gov.tax.ai.low_rate` | 60 | 0 to 300 | The rate AI lords lower toward. |
| AI high rate (%) | `gov.tax.ai.high_rate` | 130 | 0 to 300 | The rate AI lords raise toward. |
| Noble tax | `gov.noble_tax.enabled` | on | on / off | Vassal clans pay the ruler's clan a share of their positive daily income (mercenaries and the ruling clan pay nothing). The ruler sets it on the realm page; AI rulers keep the default. |
| Default noble tax (%) | `gov.noble_tax.default_rate` | 3 | 0 to 50 | Share of each vassal clan's positive daily income paid to the ruler's clan, unless a player ruler changed it. |
| Highest noble tax (%) | `gov.noble_tax.max_rate` | 10 | 0 to 50 | The realm slider's top. |
| Governance window | `gov.window.enabled` | on | on / off | The Governance window: "Governance" in town, castle and village menus and the governance hotkey (Interface). Shows approval, taxes and other areas' sections. |
| Approval in settlement menus | `gov.window.menu_readout` | on | on / off | The Governance menu option shows the settlement's approval, for example "Governance (approval 63, content)". |

### Food and stockpiles

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Villages feed their town | `food.villages` | on | on / off | Bound villages grow most of a town's or castle's food: each working village sends food by its hearths, while the lands around the walls and the market count for less. Raided villages send nothing. |
| Food per village | `food.village_base` | 10 | 0 to 100 | Food a day every working (not raided, not looted) bound village sends, before hearths. |
| Food per 100 hearths | `food.village_per_100_hearth` | 7 | 0 to 100 | Extra food a day a working village sends for every 100 hearths (a 300-hearth farming village sends 10 + 21). |
| Non-farming villages (%) | `food.village_other_percent` | 60 | 0 to 100 | Share of that food a village sends when its main product isn't food or livestock (mines, lumber, flax, silk, furs, horses). |
| Villages' share of peacetime food (%) | `food.village_min_share` | 60 | 0 to 100 | Market food is cut so the bound villages' food (all working, unraided) is at least this share of the town's peacetime food production. 0 = no limit. |
| Lands around the settlement | `food.lands_mult` | 0.5 | 0 to 2 | Multiplier on the game's 'lands around settlement' food (15 for a town, 10 for a castle). |
| Market food | `food.market_mult` | 0.5 | 0 to 2 | Multiplier on the food the town gets from food goods sold in its market. |
| Raided fields recover slowly | `food.raid_recovery` | on | on / off | A looted village's food (and the livestock it sends) is cut after the raid and recovers day by day. |
| Food lost after a raid (%) | `food.raid_penalty` | 80 | 0 to 100 | Cut to a looted village's food right after the raid; it shrinks to nothing over the recovery time. |
| Recovery time (days) | `food.raid_recovery_days` | 42 | 1 to 336 | Days, counted from the raid, until a looted village's fields produce fully again (42 days = half a year). |
| Refugees | `food.refugees` | on | on / off | Part of the people a village loses when it is looted flee to the nearest town of its realm (else the nearest town not at war with it). They eat the town's food and slowly settle: some go home, the rest join the town. |
| Survivors who flee (%) | `food.refugee_share` | 30 | 0 to 100 | Share of the hearths a looting costs the village whose people flee to a town. |
| People per hearth | `food.refugee_people_per_hearth` | 5 | 1 to 20 | How many people one hearth (household) stands for when counting refugees. |
| Food per 100 refugees | `food.refugee_food_per_100` | 2.5 | 0 to 50 | Food 100 refugees eat a day (100 townspeople, as 100 prosperity, eat 2.5). |
| Refugees settling a day (%) | `food.refugee_settle_rate` | 2 | 0 to 100 | Share of a town's refugees who settle each day. |
| Settlers who go home (%) | `food.refugee_home_share` | 50 | 0 to 100 | Of the refugees settling, this share goes back to its village (adding hearths); the rest joins the town (adding prosperity, as much as they ate as refugees). |
| Refugees per 100 prosperity | `food.refugee_cap_per_100_prosperity` | 25 | 0 to 1000 | Most refugees a town takes in, per 100 prosperity. The rest are turned away and scatter. |
| Hoarding | `food.hoarding` | on | on / off | In towns with low approval the townsfolk hide food: part of the stocks goes into a hidden hoard each day. With high approval the hoard trickles back. |
| Hoarding below approval | `food.hoard_start_approval` | 40 | 0 to 100 | Hoarding starts when the town's approval is below this. |
| Hoarding at approval 0 (% a day) | `food.hoard_max_rate` | 3 | 0 to 100 | Share of the food stocks hoarded each day at approval 0; it falls linearly to nothing at the threshold. |
| Hoard returns from approval | `food.hoard_return_approval` | 60 | 0 to 100 | From this approval the hoard comes back into the stocks. |
| Hoard returning (% a day) | `food.hoard_return_rate` | 5 | 0 to 100 | Share of the hoard that comes back each day once approval is high enough. |
| Requisition decree | `food.requisition` | on | on / off | The town's owner can seize hoarded food at once, at a cost in approval. |
| Hoard seized (%) | `food.requisition_share` | 80 | 0 to 100 | Share of the hoard a requisition brings back into the stocks (only as much as fits in the stores). |
| Approval cost | `food.requisition_cost` | 10 | 0 to 100 | Approval the town loses when food is requisitioned. |
| Days between requisitions | `food.requisition_cooldown_days` | 30 | 0 to 336 | A town can be requisitioned again only after this many days. |
| Livestock | `food.livestock` | on | on / off | Towns and castles keep a herd: bound villages that raise animals add to it each day, up to a size set by prosperity. It doesn't spoil but eats fodder from the food stocks; with no food left it shrinks. |
| Herd size per 100 prosperity | `food.livestock_cap_per_100_prosperity` | 2 | 0 to 100 | Most animals a town or castle keeps, per 100 prosperity. |
| Animals a day per 100 hearths | `food.livestock_fill_per_100_hearth` | 0.5 | 0 to 20 | Animals a working herding village (cattle, sheep or swine farm) sends a day for every 100 hearths. |
| Villages with a few animals (%) | `food.livestock_minor_percent` | 25 | 0 to 100 | Share of that for villages that raise some animals besides their main product (wheat farms). |
| Starting herd (% of the most) | `food.livestock_start_share` | 50 | 0 to 100 | Herd a town or castle has when this mod first sees it. |
| Fodder per animal | `food.livestock_fodder` | 0.03 | 0 to 5 | Food each animal eats a day from the food stocks. |
| Herd lost without fodder (% a day) | `food.livestock_starve_loss` | 10 | 0 to 100 | When the stocks can't pay the day's fodder the herd shrinks by this share instead. |
| Slaughter livestock | `food.slaughter` | on | on / off | During a siege or a food shortage the owner or governor can slaughter part of the herd for meat, added to the food stocks at once. Meat spoils fast; it is eaten first. |
| Meat per animal | `food.meat_per_head` | 5 | 0 to 100 | Food one slaughtered animal adds to the stocks. |
| Meat spoiling (% a day) | `food.meat_spoil_rate` | 10 | 0 to 100 | Share of the meat in the stocks that spoils each day (the town eats meat first). |
| Food shortage below (days) | `food.shortage_days` | 10 | 0 to 336 | Stocks lasting fewer days than this count as a food shortage (slaughter allowed outside a siege). |
| AI owners requisition and slaughter | `food.ai_decisions` | on | on / off | Lords who aren't players requisition hoards and slaughter livestock when their town is besieged or short of food. |
| AI slaughters below (days of food) | `food.ai_slaughter_days` | 5 | 0 to 100 | A besieged AI town or castle slaughters livestock when its stocks last fewer days than this. |
| AI slaughter a day (% of herd) | `food.ai_slaughter_share` | 25 | 1 to 100 | Share of the herd an AI owner slaughters each day while that holds. |
| AI requisitions from hoard | `food.ai_requisition_min_hoard` | 50 | 0 to 10000 | An AI owner requisitions (when besieged or short of food) only hoards at least this large. |
| AI keeps approval above | `food.ai_requisition_min_approval` | 20 | 0 to 100 | An AI owner doesn't requisition when it would bring approval below this. |
| Donate food from the party | `food.donation` | on | on / off | The town and castle menus of every fief a player owns get 'Donate food': food from your party's baggage goes straight into the stores, as much as fits. Any player may give to either player's fiefs. |
| Food per item | `food.food_per_item` | 1 | 0.1 to 10 | Food one item of food (a sack of grain, a load of fish) adds to the stores, donated or taken from the market. 1 = as in a party: one item feeds 20 men for a day. |
| Your fiefs eat from the market | `food.market_feed` | on | on / off | When a player's town runs short of food it takes grain and fish, and nothing else, from its own market each day to feed the town and the garrison. Works during a siege too. |
| Market feeds below (days of food) | `food.market_feed_below_days` | 10 | 0 to 100 | The market is used once the stores last fewer days than this (0 = only when they are empty). |
| Market fills up to (days of food) | `food.market_feed_keep_days` | 20 | 1 to 100 | It then brings in enough grain and fish to last this many days, if the market has them and they fit. |
| Price paid to the market (%) | `food.market_feed_price` | 0 | 0 to 200 | Share of the goods' usual price the fief's owner pays the town for them. 0 = the town feeds itself for free; an owner who can't pay gets only what their gold buys. |
| Castles eat from the clan's nearest town | `food.market_feed_castles` | on | on / off | Castles have no market: a player's castle that runs short takes grain and fish from the nearest town of the same clan, but only what that town doesn't need itself, and not while either is besieged. |
| A fed town waits again before it rebels (days of food) | `food.relief_calm_days` | 3 | 0 to 30 | When a player's town whose stores had run out gets at least this many days of food, given by a party or taken from the market, its days towards a rebellion start over from 0. 0 = food doesn't change that count. |
| Food in the Governance window | `food.panel` | on | on / off | Shows the 'Food & stockpiles' section (stocks, villages, refugees, hoard, livestock, decrees). |
| Co-op: refresh own fiefs (days) | `food.client_refresh_days` | 1 | 0 to 84 | In a co-op player's game, how often the numbers only the host keeps (refugees, hoard, herd, meat) are fetched for the player's own towns and castles. 0 = only when the Governance window opens. |

### Characters and companions

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Rename clan members | `characters.rename` | on | on / off | On the Clan screen's Members page, click a character's name (or 'Rename') to change it: yourself, family and companions alike. Free, any time. |
| Edit appearance | `characters.appearance` | on | on / off | The Clan screen's Members page gets an 'Edit appearance' button for every grown member of your clan, with everything the character creation's face editor offers. Free, any time; skills, age, origins and story stay as they are. |
| Edit appearance: gender too | `characters.appearance_gender` | off | on / off | Lets the editor change a character's gender as well. This is more than looks (marriage and children depend on it), so it is off, and never offered for someone who is married or has children. |
| Change age | `characters.age` | off | on / off | Adds 'Change age' for grown clan members (18 to 90). This is more than looks: age decides who can have children and when people die of old age. |
| Promote exceptional soldiers | `characters.promotion` | on | on / off | After a battle, a soldier of your own party with enough kills can become a companion: a screen after the loot and prisoners asks. The troop leaves the party's ranks and a hero with a name from their culture, their gear and slightly better skills joins. |
| Kills needed in one battle | `characters.promotion_kills` | 10 | 1 to 200 | Enemies one soldier must have killed or knocked out in the battle you fought. |
| Lowest troop tier | `characters.promotion_tier` | 5 | 1 to 10 | Troops below this tier are never offered. |
| Skill bonus | `characters.promotion_skill_bonus` | 15 | 0 to 200 | Added to each combat skill the troop type has. |
| Attribute bonus | `characters.promotion_attribute_bonus` | 1 | 0 to 5 | Added to the new companion's Vigor, Control and Endurance (never above 10). |
| Wounded soldiers count | `characters.promotion_wounded` | on | on / off | A soldier who was knocked out in the battle can still be promoted; they join wounded. The dead can't. |
| Promotions per battle | `characters.promotion_per_battle` | 3 | 1 to 20 | How many of a battle's eligible soldiers you may promote, best first. |
| Ignore the companion limit | `characters.promotion_over_limit` | off | on / off | Off: with no free companion place, the screen says so and nobody can be promoted. On: promotions may go over the limit. |

### Merchant's Guild

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Merchant's Guild | `guild.enabled` | on | on / off | A store with every weapon, armour, piece of clothing and banner of every culture, as many as you like. In sandbox and co-op campaigns it travels from city to city (below); in story campaigns it is the training field. Off = the store is closed. Not in Middle-earth. |
| Guild prices (%) | `guild.price` | 100 | 10 to 1000 | What the Guild asks, as a share of an item's standard value. 100 = the standard price, whatever the towns ask today. |
| Guild buys at (%) | `guild.sell_price` | 25 | 0 to 100 | What the Guild pays for your goods, as a share of their standard value. It takes them only against what you buy at the same time and never hands out coin. |
| Guild sells mounts and harness | `guild.mounts` | on | on / off | Horses, camels and their armour are in the store, too, noble breeds included. |
| Guild travels from city to city | `guild.travels` | on | on / off | The Guild is a caravan that goes round the mainland from city to city and rests outside each. Nobody attacks it and it needs no food. Off = it stands north of Poros. Sandbox and co-op campaigns; a story campaign's stays at the training field. |
| Guild rests at each city (days) | `guild.rest_days` | 3 | 0.5 to 20 | How long the Guild stays outside each of the sixteen cities on its round. Changing this moves it to another point of the round. |
| Guild's travelling speed | `guild.speed` | 3 | 1 to 20 | In the map's own measure, as shown for your party. Changing this moves the Guild to another point of its round. |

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
| Lords pursue war goals | `ai.goals.enabled` | on | on / off | In wartime, lords and armies prefer besieging and raiding the towns their realm claims (and those towns' villages), defend their own towns the enemy claims, and hold back from targets deep in enemy land that nobody claims. Army leaders follow it too. |
| Claimed town siege priority | `ai.goals.claim_siege_mult` | 1.5 | 0.1 to 5 | Score multiplier for besieging a town the realm claims (also for gathering an army to do so). Never lifts army gathering above its best option. |
| Claimed land raid priority | `ai.goals.claim_raid_mult` | 1.3 | 0.1 to 5 | Score multiplier for raiding a village of a town the realm claims. |
| Defend claimed towns priority | `ai.goals.defend_claimed_mult` | 1.4 | 0.1 to 5 | Score multiplier for defending or patrolling around own towns (and their villages) that an enemy at war claims. |
| Overextension depth (days) | `ai.goals.overextension_days` | 1 | 0.1 to 10 | Enemy settlements further than this many days of travel from any of the realm's own settlements count as deep. |
| Deep target penalty | `ai.goals.overextension_mult` | 0.6 | 0 to 1 | Score multiplier for besieging or raiding a deep enemy target the realm does not claim. Lower = less overextension; 1 = off. |
| Lords keep running from players | `ai.fleeing.enabled` | on | on / off | A lord who runs from a player's army keeps running while it comes after him: he looks a few hours ahead on the map's roads and takes the way that leaves the army furthest behind, or the one to a castle or town he reaches first. In the base game he stopped or turned back again and again: he forgot the army as soon as he was a little ahead, walked towards it on his own errand even while he ran for a castle, or waited two hours where his way was blocked. Caravans and villagers do the same. Bandits still think less often and stay easy to catch, and how lords run from each other is unchanged. |
| Lords look after themselves | `ai.caution.enabled` | on | on / off | In wartime AI lords keep out of the reach of enemies who would beat them. Raiders and besiegers leave before a stronger force arrives, lords coming to relieve a place gather in one of their castles or towns out of the enemy's reach and set out together once they are strong enough, and a lord runs from a faster and stronger enemy early enough to get away. Friends nearby count. In a friendly town or castle they feel safe. |
| Warning time (hours) | `ai.caution.warning_hours` | 5 | 1 to 24 | Raiders, besiegers and lords in the field react when a stronger enemy who comes at them is this many hours of his own travel away. One who only passes counts within 40% of it. |
| Danger ratio | `ai.caution.danger_ratio` | 1.15 | 0.5 to 4 | An enemy counts as stronger when the enemies near have more than this multiple of the strength of the lord and his friends near. Lower = more careful. |
| Rally distance (hours) | `ai.caution.rally_hours` | 4 | 0.5 to 24 | Lords gather against a besieger or raider in the nearest town or castle of theirs that he needs at least this many hours to reach. |
| Relief ratio | `ai.caution.relief_ratio` | 1.1 | 0.5 to 4 | Gathered lords set out once they have at least this multiple of the enemy's strength. |
| Lords help friends who are caught | `ai.help.enabled` | on | on / off | AI lords near a battle of a friend join it when that makes it nearly even or better. The fewer parties their realm has, the longer the odds they accept; with many parties they leave him and come back with the others. They don't throw themselves away for a friend with a handful of men left. |
| Odds accepted by a small realm | `ai.help.ratio_few` | 0.6 | 0.1 to 2 | With one or two lord parties in the realm, a lord joins when his side then has at least this share of the enemy's strength. |
| Odds accepted by a large realm | `ai.help.ratio_many` | 1 | 0.1 to 2 | The same for a realm with many lord parties (next setting); in between, the odds shift evenly. |
| Many lord parties | `ai.help.many_parties` | 30 | 3 to 200 | A realm with at least this many lord parties counts as large. |
| Garrisons go to the front | `ai.muster.enabled` | on | on / off | At war, AI lords fetch the men they have room for from their realm's towns and castles that lie far behind the front with no enemy near, and leave some in weak places near it. Players' own towns and castles are never touched. |
| Men kept in a safe town | `ai.muster.keep_town` | 125 | 0 to 2000 | Garrison that stays in a town far from every enemy. |
| Men kept in a safe castle | `ai.muster.keep_castle` | 75 | 0 to 2000 | Garrison that stays in a castle far from every enemy. |
| Safe distance from the front (days) | `ai.muster.deep_days` | 1 | 0.1 to 10 | A town or castle is safe when the nearest enemy settlement is more than this many days of travel away and no serious enemy force is within a day. |
| Longest way to fetch men (days) | `ai.muster.max_days` | 3 | 0.1 to 20 | Furthest town or castle (in days of travel) a lord goes to for men. |
| How full parties get (%) | `ai.muster.fill_percent` | 70 | 10 to 100 | Lords fill up to this percentage of their party's limit from garrisons, as far as they can feed and pay the men. |
| Priority of fetching men | `ai.muster.priority` | 1.3 | 0 to 5 | How much a lord wants to fetch men compared with his best action in the field; more when they add much to his party. 0 = he only takes them where he happens to stop. |
| Few large armies | `ai.armies.enabled` | on | on / off | At war, AI realms put most of their lords into one army instead of several small ones. They raise another only for a further serious enemy on their border, and lords on their own join the army there is. |
| Most armies of a realm | `ai.armies.most` | 3 | 1 to 10 | However many fronts a realm has, its lords raise no more armies than this. |
| Serious second enemy | `ai.armies.second_front_share` | 0.5 | 0.05 to 1 | A further enemy realm on the border makes a front of its own when it has at least this share of the strongest enemy's strength. |
| Lords in armies (%) | `ai.armies.lords_percent` | 80 | 10 to 100 | At most this percentage of a realm's lord parties is in armies at once; the others guard the realm. |
| Range of an army's call (days) | `ai.armies.join_days` | 2.5 | 0.1 to 20 | Lords within this many days of travel join their realm's army. |
| AI lords train their troops | `ai.troop_xp.enabled` | on | on / off | Every day the ordinary soldiers in an AI lord's own party earn XP on top of the game's: more under a lord with high Leadership and Tactics and of a high clan tier, less for soldiers of higher tiers. Not garrisons, and nobody of a player's clan. |
| Daily XP per soldier | `ai.troop_xp.base` | 20 | 0 to 500 | XP a day for a soldier of tier 1 under a lord without Leadership, Tactics or clan tier, on normal difficulty. A lord with 100 in both and clan tier 3 gives 2.2 times as much. (A recruit needs 300 XP for tier 2; the game itself gives 10 to 20 a day.) |
| Share left per tier | `ai.troop_xp.kept_per_tier` | 0.6 | 0 to 1 | Every further tier earns this share of what the tier below earns: at 0.6 tier 3 earns 36% and tier 5 13%, so armies don't end up all elite. 1 = the same for all. |
| Difficulty of AI training | `ai.troop_xp.difficulty` | Like the campaign | Like the campaign \| Easy \| Normal \| Hard | Which of the three multipliers below applies. Like the campaign: the campaign's combat AI difficulty (very easy = easy, easy = normal, realistic = hard). |
| AI training on easy | `ai.troop_xp.easy_mult` | 0.5 | 0 to 10 | Multiplier on the daily XP on easy difficulty. |
| AI training on normal | `ai.troop_xp.normal_mult` | 1 | 0 to 10 | Multiplier on the daily XP on normal difficulty. |
| AI training on hard | `ai.troop_xp.hard_mult` | 1.5 | 0 to 10 | Multiplier on the daily XP on hard difficulty. |
| Looters keep away from settlements | `ai.looters.enabled` | on | on / off | Looters stay out of the area around every town, and around every village unless their party is large (below). They patrol open country instead, do not chase anyone into those areas and spawn outside them. Castles, hideouts and other bandits are not affected. |
| Looter distance from towns | `ai.looters.town_radius` | 20 | 5 to 60 | Map distance looters keep from a town's gate, whatever their size. About 20 is 5 hours of looter travel (towns are about 50 apart). |
| Looter distance from villages | `ai.looters.village_radius` | 10 | 0 to 40 | Map distance small looter parties keep from a village. About 10 is 2.5 hours of looter travel (villages are about 20 apart). 0 = villages are open to all looters. |
| Large looter party | `ai.looters.large_party` | 50 | 0 to 1000 | Looter parties with at least this many healthy troops may go near villages (never near towns). 0 = no looter party counts as large. |

### War and diplomacy

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| War exhaustion | `war.exhaustion.enabled` | on | on / off | Each kingdom builds up exhaustion (0 to 100) in each of its wars, mostly from the towns it loses, and seeks peace when it runs high. Shown in the Governance window's Wars section. |
| Town lost | `war.exhaustion.town_lost` | 25 | 0 to 100 | Exhaustion for each town the enemy takes in a siege. |
| Castle lost | `war.exhaustion.castle_lost` | 10 | 0 to 100 | Exhaustion for each castle the enemy takes in a siege. |
| Village looted | `war.exhaustion.village_looted` | 1 | 0 to 20 | Exhaustion for each own village the enemy loots. |
| Per 1,000 men lost | `war.exhaustion.per_1000_casualties` | 1 | 0 to 20 | Exhaustion for every 1,000 of the kingdom's troops killed or wounded in battles of this war. |
| Per week of war | `war.exhaustion.per_week` | 0.5 | 0 to 10 | Exhaustion added for each week the war lasts, so stalemates end too. |
| Relief per town or castle taken | `war.exhaustion.fort_taken` | 10 | 0 to 100 | Exhaustion removed for each town or castle the kingdom takes from this enemy. |
| Recovery per week of peace | `war.exhaustion.recovery_per_week` | 5 | 0 to 100 | After a war ends, the exhaustion it left falls by this much per week. Lingering exhaustion makes a kingdom slow to start new wars. |
| War goals (claims) | `war.claims.enabled` | on | on / off | When a war starts, the declarer claims the enemy towns nearest its border and the defender makes a counter-claim. AI lords focus on them, and peace comes cheaper once they are taken. |
| Claims per war | `war.claims.per_war` | 2 | 0 to 5 | Enemy towns the declaring kingdom claims when a war starts (the ones nearest its own towns and castles). |
| Counter-claims | `war.claims.counter` | 1 | 0 to 5 | Towns of the declarer that the defending kingdom claims in return. |
| Tribute cut per claim taken | `war.claims.tribute_cut` | 0.5 | 0 to 1 | When a kingdom has taken claimed towns from the side asking for peace, the daily tribute that side would pay shrinks by this share per town taken: the land is the price of peace. |
| Reunify the Empire | `war.reunify.enabled` | on | on / off | The three empire kingdoms claim every town the Empire built that another realm holds. They stay hostile to each other: no peace between them until one side is badly exhausted, no alliances between them, and new wars soon after a peace. |
| AI war and peace follow exhaustion | `war.ai.enabled` | on | on / off | AI kingdoms weigh exhaustion and war goals when they propose war or peace: exhausted kingdoms seek peace, fresh ones fight on, attackers with untaken claims refuse peace. |
| Seek peace at exhaustion | `war.ai.peace_at` | 60 | 0 to 100 | From this exhaustion a kingdom seeks peace; below it, an attacker whose claims are still untaken refuses peace. |
| Beaten enemies get peace at exhaustion | `war.ai.surrender_at` | 80 | 0 to 100 | An attacker holding out for its untaken claims still accepts peace once the other side's exhaustion reaches this: that war is won, and the tribute is larger for every claim not taken. |
| Imperial peace at exhaustion | `war.ai.imperial_peace_at` | 70 | 0 to 100 | Two empire kingdoms make peace only once one of them has at least this exhaustion (needs Reunify the Empire). |
| Seek peace weight | `war.ai.seek_peace_weight` | 2 | 0 to 10 | How strongly an exhausted kingdom wants peace (in units of the score a kingdom needs to propose it; doubles at 100 exhaustion). |
| Fight on weight | `war.ai.fight_on_weight` | 1 | 0 to 10 | How strongly a fresh kingdom (exhaustion 0) avoids peace; fades to nothing at the seek-peace exhaustion. |
| Claims weight | `war.ai.claims_weight` | 1 | 0 to 10 | Untaken claims make a kingdom avoid peace and taken claims make it welcome peace, by up to this much. |
| Imperial war weight | `war.ai.imperial_war_weight` | 3 | 0 to 10 | How strongly an empire kingdom wants war with another empire kingdom when it is not exhausted. |
| Imperial new war below exhaustion | `war.ai.imperial_rewar_below` | 30 | 0 to 100 | An empire kingdom wants a new war with another empire kingdom once its exhaustion left from their last war is below this. The game itself allows no new war within 20 days of a peace. |
| Exhausted kingdoms avoid new wars | `war.ai.exhausted_war_weight` | 1 | 0 to 10 | How strongly exhaustion (left from a recent war with the target, or from the kingdom's worst ongoing war) holds a kingdom back from declaring a new war; full weight at 100. |
| War and peace messages | `war.messages.enabled` | on | on / off | Messages when wars start (with their claims) and end (with the claims taken and both sides' exhaustion). |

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
| Armour counts in auto-resolve | `armour.autoresolve.enabled` | on | on / off | Auto-resolved battles take the armour buffs into account: a troop whose armour the buffs made stronger takes less damage from simulated hits, by as much as its real damage from a typical sword cut or spear thrust went down (scaled by the weight below). The game's own simulation looks at troop tiers only. |
| Armour weight in auto-resolve | `armour.autoresolve.weight` | 1 | 0 to 1.5 | How much of the real-battle damage reduction carries into auto-resolve: 1 = all of it (a troop whose real damage from a typical hit is halved takes half the damage from simulated hits), 0.5 = half (on a log scale, so damage x0.25 in battle becomes x0.5), 0 = none. The damage factor never goes below 0.25. |
| Heavy throwables break shields | `armour.shield_damage.enabled` | on | on / off | Thrown javelins, throwing spears and throwing axes do more damage to the shield they hit (multipliers below), so a few of them break it. Throwing knives, stones, arrows, bolts and melee hits are unchanged, and so is the damage to the man behind the shield. |
| Shield damage from javelins | `armour.shield_damage.javelin_mult` | 2.5 | 1 to 10 | Multiplier on the damage a shield takes from a thrown javelin or throwing spear. |
| Shield damage from throwing axes | `armour.shield_damage.throwing_axe_mult` | 2.5 | 1 to 10 | Multiplier on the damage a shield takes from a thrown throwing axe (on top of the game's own bonus for axes, if any). |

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
| Keep troops battle-ready | `tactics.troop_wake` | on | on / off | Field battles: soldiers the game left unalerted or with the AI paused once deployment is over are woken the way the game wakes everyone when a battle starts, so they throw, charge and fight instead of standing idle under your orders. Checked every few moments, and at once for formations ordered to charge. |
| Battle-ready check every (seconds) | `tactics.troop_wake_seconds` | 1 | 0.25 to 10 | How often the soldiers are checked once deployment is over. |
| Spears first | `tactics.spears.enabled` | on | on / off | Soldiers who carry a spear or another polearm and also a sword, axe, mace or dagger fight with the polearm. They may switch to the other weapon only while more enemies on foot are within the close range below than mounted enemies are within the cavalry range (by default: more footmen closer than 2 m than horsemen closer than 50 m). The game's own choice of weapon is weighted towards the polearm, and a soldier holding the sidearm when the rule doesn't allow it takes the polearm back up. Bows, crossbows and throwing weapons are left to the game. Battles and sieges, for the AI soldiers each machine runs; in sieges soldiers are only weighted towards the polearm, never made to switch, and those working a siege engine, a stone pile or a ladder are left alone. |
| Spears first: close range (m) | `tactics.spears.close_range` | 2 | 0.5 to 10 | Enemies on foot count towards the sidearm when they are closer than this. |
| Spears first: cavalry range (m) | `tactics.spears.cavalry_range` | 50 | 0 to 200 | Mounted enemies count against the sidearm when they are closer than this. |
| Spears first: weapon weight | `tactics.spears.weight` | 4 | 1 to 10 | While the sidearm is not allowed, the game's weight for the sidearm is divided by this and its weight for the polearm multiplied by it (the polearm's weight is left alone for soldiers who also carry a bow, crossbow or throwing weapons, so they still choose when to shoot). 1 leaves the game's weights. |
| Spears first: sidearm stays allowed for (seconds) | `tactics.spears.hold_seconds` | 3 | 0 to 20 | Once the rule allows the sidearm, it stays allowed this long after the rule last allowed it, so soldiers don't switch back and forth while an enemy steps in and out of range. |
| Archers never stand idle | `tactics.archers.enabled` | on | on / off | Archers and crossbowmen on foot in lines an AI leads don't stand still while an enemy is in reach. The game turns such a line only when it starts or stops moving, and keeps it standing while one in ten shoots; with this on, one who can't shoot from where the line faces turns to their own target, and leaves the line for a clear shot if that doesn't help. Lines you command yourself keep to your orders. Field battles, for the AI soldiers each machine runs. |
| Veteran infantry keep together | `tactics.cohesion.enabled` | on | on / off | Veteran foot soldiers (the tier below or higher) in infantry formations avoid running ahead of their own formation: one who has fewer than the allies below of its formation within the radius and is ahead of the others of its formation around it (within four times the radius), in the direction it runs, slows down until they catch up. While with its allies, level with or behind them, or fighting an enemy within reach, it runs at full speed, so veterans still charge as fast as they can. A lone veteran among recruits stays with them instead of being picked off. Field battles (sieges only with the option below), for the AI soldiers each machine runs. |
| Veterans: from tier | `tactics.cohesion.min_tier` | 4 | 1 to 7 | Troops of this tier or higher count as veterans (heroes count as tier 7). |
| Veterans: ally radius (m) | `tactics.cohesion.radius` | 5 | 2 to 15 | Allies of the same formation closer than this count as with the veteran. |
| Veterans: allies needed | `tactics.cohesion.allies` | 2 | 1 to 8 | A veteran with fewer allies than this within the radius is alone; formations with fewer than this many soldiers plus two are left alone. |
| Veterans: speed while alone | `tactics.cohesion.slow_speed` | 0.35 | 0.1 to 1 | A veteran running ahead of its formation alone is held to this share of its full speed (1 = no change). |
| Veterans: also in sieges | `tactics.cohesion.sieges` | off | on / off | Off: veterans keep together in field battles only, and the soldiers of siege assaults and sally-outs move as the game has them. On: in those too. A battle against the besiegers' camp is fought in the open, as a field battle. |

### Sieges

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Stronger defenders in siege battles | `siege.defender.enabled` | on | on / off | In a siege assault the besieged side (troops, heroes and players) has more health and deals more damage to the attackers. Sally-outs and battles outside the walls are ordinary battles. |
| Defender health (x) | `siege.defender.health_mult` | 1.25 | 1 to 5 | Health of the defenders in a siege assault, as a multiple of normal. Heroes keep their normal health bar and take damage divided by this instead, so their wounds carry over to the campaign correctly. |
| Defender damage (x) | `siege.defender.damage_mult` | 1.1 | 1 to 5 | Damage the defenders deal to attackers in a siege assault, as a multiple of normal. Walls, gates, siege engines and shields take normal damage. |
| Siege battle message | `siege.defender.notify` | on | on / off | At the start of a siege assault, a message says how much stronger the defenders are. |
| Siege auto-resolve ratio | `siege.autoresolve.enabled` | on | on / off | Auto-resolved siege assaults count every defender as worth several attackers of the same kind (the ratio below), in place of the game's own wall, siege-engine and troop-type advantages. |
| Attackers per defender | `siege.autoresolve.defender_ratio` | 2 | 1 to 5 | In an auto-resolved siege assault, this many attackers are an even match for one defender of the same kind. |
| AI assaults only when strong enough | `siege.ai.enabled` | on | on / off | Besieging AI lords storm the walls only with the strength below; until then they keep the siege up and let the defenders go hungry. |
| AI assault strength ratio | `siege.ai.assault_ratio` | 2 | 0.5 to 10 | The besiegers' strength must be at least this many times the defenders' before the AI assaults. |
| AI waits for a ram or siege tower | `siege.ai.require_engine` | on | on / off | The AI assaults only once it has built a battering ram or a siege tower, or a wall section is down. |
| More ammunition for defenders | `siege.ammo.enabled` | on | on / off | In a siege assault the defenders have several times the ammunition, more the stronger the walls: the stone piles on the walls (stones and fire pots) and the defenders' catapults and ballistas start with that many times their load, and every defender, players included, has that many quivers, bags of bolts and stacks of throwing weapons in all (each is filled up again from the extra supply once it is down to a third). The attackers' ammunition is unchanged. |
| Defender ammunition, walls level 1 (x) | `siege.ammo.level1_mult` | 4 | 1 to 20 | Ammunition of the defenders of a settlement whose walls are at level 1, as a multiple of normal. Level 2 gets the value halfway to the level 3 setting. |
| Defender ammunition, walls level 3 (x) | `siege.ammo.level3_mult` | 8 | 1 to 20 | Ammunition of the defenders of a settlement whose walls are at level 3 (fully upgraded), as a multiple of normal. |
| Hand-thrown stones hurt one or two men | `siege.hand_stones.enabled` | on | on / off | A stone a soldier throws by hand from the walls hurts at most the number of men below: the one it hits and the others closest to where it lands, instead of everyone within about a metre. Stones from catapults and fire pots, thrown or launched, are unchanged. |
| Hand-thrown stones: most men hurt | `siege.hand_stones.max_hurt` | 2 | 1 to 10 | How many men one stone thrown by hand may hurt, the one it hits directly included. |
| Defenders guard the main gate | `siege.gate_guards.enabled` | on | on / off | In a siege assault, men of AI commanders stand at the inner gate from the start. Enemies who get near it from inside are met by them and by more men who come running, and a gate the attackers open is shut again at once. |
| Gate guards | `siege.gate_guards.count` | 8 | 0 to 60 | Men posted at the gate (at most one in ten defenders); up to twice as many when enemies are near it inside the walls or it stands open. 0 = none are posted, but an opened gate is still shut. |
| Defenders are quick to push ladders off | `siege.ladder_watch.enabled` | on | on / off | While a ladder is still being raised, the nearest man of an AI commander takes the fork and stands ready, so the ladder is pushed off as soon as it touches the wall. |
| New fork after (seconds) | `siege.ladder_watch.fork_seconds` | 3 | 0 to 60 | A new fork lies ready at a ladder this long after one was taken (10 in the game). |
| Speed of pushing a ladder off (x) | `siege.ladder_watch.push_speed` | 1.6 | 1 to 4 | How fast an AI defender pushes a ladder off, as a multiple of normal. |
| Push ladders with men higher up (x) | `siege.ladder_watch.push_height` | 1.6 | 1 to 1.8 | In the game a ladder can't be pushed off once a man is past 55% of its height, or several men together are high enough. This multiplies both limits: 1.6 means a man up to 88%. |
| Mercenary players keep what they take | `siege.mercenary_capture.enabled` | on | on / off | A castle or town that you take while serving a kingdom as a mercenary is yours, not the kingdom's, when nobody but players took part in the siege (in co-op the clan that led it gets it). It stays yours when the contract ends. If a lord of the kingdom helped, the kingdom votes on an owner as usual. |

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
| Horse vulnerability | `cav.horse_damage.enabled` | on | on / off | Horses take extra damage from spear, pike and lance points, thrown javelins, arrows and bolts. |
| Horse damage from spears, pikes and lances | `cav.horse_damage.polearm_mult` | 6 | 0 to 20 | Multiplier on damage horses take from spears, pikes and lances. |
| Horse damage from arrows and bolts | `cav.horse_damage.missile_mult` | 3.5 | 0 to 20 | Multiplier on damage horses take from arrows and bolts. |
| Horse damage from javelins | `cav.horse_damage.javelin_mult` | 6 | 0 to 20 | Multiplier on damage horses take from thrown javelins and throwing spears; the same as spears and lances by default. A javelin's thrust in melee counts as a spear. |
| Horse crashes | `cav.crash.enabled` | on | on / off | A galloping horse that runs into a tree, rock, wall or fence, or onto a braced pike or a couched lance, and stops dead takes damage, and its rider may be thrown off. Protection is the average of three equal parts: the horse's tier, the saddle's tier and the rider's Riding. Tier 0 or 1 and Riding at or below the no-protection skill give none; tier 6 and Riding at or above the full-protection skill give all of it, so a tier 6 horse with a tier 6 saddle and a master rider takes no damage and keeps his seat. |
| Crash: gallop speed (share of top speed) | `cav.crash.gallop_share` | 0.6 | 0.3 to 1 | A horse counts as galloping above this share of its top speed (and above 5 m/s); only a galloping horse can crash. |
| Crash: full gallop (share of top speed) | `cav.crash.full_gallop_share` | 0.9 | 0.5 to 1 | From this share of its top speed a crash throws riders at the highest chance below; slower crashes throw less often (with the square of the speed). The damage already grows with the square of the speed. |
| Crash: stopped below (m/s) | `cav.crash.stop_speed` | 1.5 | 0.2 to 5 | Below this speed the horse has stopped. |
| Crash: stop time (s) | `cav.crash.stop_time` | 0.5 | 0.1 to 2 | A crash is a stop from a gallop within this time. A rider reining in takes longer, so he never crashes. |
| Crash: highest throw chance | `cav.crash.throw_chance` | 0.95 | 0 to 1 | Chance that the rider is thrown at full gallop with no protection: a tier 0 or 1 horse, a tier 0 or 1 saddle (or none) and Riding at or below the no-protection skill. |
| Crash: horse damage factor | `cav.crash.damage_mult` | 1 | 0 to 10 | 1 = the damage the horse's own charge would deal to an unarmoured man at that speed (with the charge impact bonus when that is on). No protection takes all of it, full protection none. |
| Crash: Riding with no protection | `cav.crash.riding_low` | 25 | 0 to 500 | A rider at or below this Riding skill adds no protection. |
| Crash: Riding with full protection | `cav.crash.riding_high` | 200 | 1 to 1000 | A rider at or above this Riding skill adds full protection. |
| Crash: count men and horses | `cav.crash.men` | off | on / off | Also count a dead stop against soldiers or horses (a charge into a shield wall). Off: only trees, rocks, walls, fences, pikes and lances. |

### Skills

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Skill XP pool | `skills.pool.enabled` | on | on / off | Player, companions and family put all skill XP into one pool that buys levels in any skill on the skill tree (XP earned riding can buy Trade and the other way round; a level costs what it costs in vanilla). Their skills no longer level up by themselves. |
| Who spends the pool automatically | `skills.pool.auto_spend` | Nobody | Companions and family \| Everyone \| Nobody | Heroes listed here have their pool spent automatically every hour; the rest keep their XP until you spend it by hand on the skill tree. In co-op this applies while players can spend by hand (next setting); otherwise the host spends every pool automatically. |
| Co-op: players develop their heroes by hand | `skills.pool.coop_requests` | on | on / off | Co-op: players buy levels and pick perks for their own character and their clan on the skill tree, as in single-player; each click is sent to the host through Coop's chat, and the host checks it and applies it. Who is spent automatically then follows the setting above. Off, or if Coop's chat can't be used: the host spends every pool automatically every hour, and perks are picked in the game's own character screen (Classic view). |
| How the pool is spent automatically | `skills.pool.auto_pick` | Skill that earned it | Skill that earned it \| Best three skills | Skill that earned it: like vanilla, each skill levels from its own XP (victory awards are spread over a hero's skills by their levels, so they follow what the hero uses). Best three skills: everything goes to the hero's three highest skills, the lowest of them first. |
| Daily reminder of unspent XP | `skills.pool.reminder` | on | on / off | Once a day, tells you when your own pool can buy a level and how to open the skill tree (single-player, and co-op players who spend their pool by hand). |
| Skill tree replaces the character screen | `skills.tree.replace_character_screen` | on | on / off | The character screen (C key and the character button on the campaign map, also when switching over from another screen) opens the skill tree instead; its Classic view button still opens the game's own screen. In Middle-earth its Career button opens your career in Tales from the Age of Men. Inside scenes (towns, battles) the game's screen stays. |
| No level-up alert | `skills.tree.hide_level_up_alert` | on | on / off | Character level-ups no longer light up the character button: their attribute and focus points do nothing with the skill tree. New perks to pick still do. |
| Mastery milestone spacing | `skills.tree.milestone_step` | 250 | 50 to 1000 | Above the last perk tier the skill tree shows a mastery stretch up to the level cap, with a marker every this many levels. |
| Take both perks of a tier | `skills.tree.both_perks` | on | on / off | Once one perk of a tier is taken, the other one can be taken as well on the skill tree ("Also take"), paid with skill XP from the hero's pool (price below); both perks then work. Player, companions and family; needs the skill XP pool. The game's own character screen (Classic view) still allows one perk per tier. |
| Price of the second perk (%) | `skills.tree.second_perk_percent` | 10 | 0 to 100 | The second perk of a tier costs this percentage of the XP a skill needs from level 0 to the tier's level, at least 1 XP: at 10%, 635 XP for a tier at 25 and 385,110 XP for one at 275. Taken from the hero's pool, the perk's own skill first; no skill loses a level. |
| Companions and family take their perks by themselves | `skills.auto_perks.enabled` | on | on / off | Companions and family of your clan take every perk their skills reach, both of each pair, at once and free. You only choose which skills their XP goes into. Your own character still picks perks by hand. In return they earn the share of skill XP below. Off: their perks are picked and paid for like yours; perks they have stay. |
| Companion and family skill XP (%) | `skills.auto_perks.xp_percent` | 85 | 10 to 100 | While the setting above is on, companions and family earn this percentage of the skill XP they would earn otherwise, from what they do and from victories and tournaments. Your own character earns the full amount. |
| Skill XP for victories | `skills.awards.enabled` | on | on / off | Winning battles (field battles, sieges, raids, hideouts), tournaments and quests puts skill XP into the pool of the player clan's heroes who took part. Without the skill XP pool it goes straight into their skills. |
| XP per enemy strength | `skills.awards.xp_per_enemy_strength` | 400 | 0 to 5000 | Battle award for every hero of yours in the winning parties: the strength of the enemies defeated (the game's own troop power of every enemy killed or wounded, a tenth of it for those who fled: a recruit about 0.7, a tier-3 soldier 1.3, a tier-6 elite 2.6, lords more) times this. Beating a party of about 50 ordinary troops gives roughly 15,000 to 25,000 XP: a few levels in a skill around 100. Not multiplied by the XP multiplier. |
| Tournament win XP | `skills.awards.tournament_xp` | 6000 | 0 to 1000000 | Skill XP for a hero of yours who wins a tournament. |
| Quest XP | `skills.awards.quest_xp` | 4000 | 0 to 1000000 | Skill XP for your character when a quest ends successfully. |
| Faster skill XP for your clan | `skills.xp_boost.enabled` | on | on / off | Multiplies skill XP for the player, companions and family by the value below. |
| XP multiplier | `skills.xp_mult` | 4 | 1 to 50 | Multiplier on skill XP for the player, companions and family. |
| Extra XP for companions and family | `skills.companion_xp.enabled` | on | on / off | Companions and family members of your clan (not you) gain skill XP this many times faster again, on top of the multiplier above: at 4 and 5 they learn 20 times as fast as in vanilla, you 4 times. |
| Companion and family XP multiplier | `skills.companion_xp.mult` | 5 | 1 to 50 | Extra multiplier on skill XP for your companions and family members, on top of the clan's XP multiplier. |
| Learning rate ignores attributes and focus | `skills.flat_learning.enabled` | on | on / off | Player, companions and family learn every skill at the rate below, whatever their attributes, focus points or skill level (no learning limit). Off: vanilla learning rates. |
| Learning rate | `skills.learning_rate` | 5 | 0.5 to 20 | Learning rate of the player, companions and family when the setting above is on (vanilla gives 5.25 for a skill with attribute 3 and two focus points). |
| No learning-rate decay | `skills.no_learning_decay` | on | on / off | With vanilla learning rates (setting above off): the rate no longer falls as skills level up past the learning limit (player, companions and family). |
| Your clan's share of the configured skill XP (%) | `skills.clan_xp_percent` | 90 | 10 to 100 | Your character, companions and family earn this percentage of the skill XP the settings above come to, also from victories, tournaments and quests. 100: the full amount. |
| AI lords learn like you | `skills.lords.enabled` | on | on / off | Lords of every other clan learn at the flat learning rate and with your XP multiplier (their share of it below), without a learning limit, so they can reach the same skill cap as you. They take their perks by themselves, one of each pair. Off: vanilla learning for them. |
| AI lords' share of your skill XP (%) | `skills.lords.xp_percent` | 75 | 0 to 200 | Skill XP of AI lords as a percentage of your character's configured XP multiplier: at 75 and a multiplier of 4 they earn 3 times vanilla's. |
| Skill level cap | `skills.max_level.enabled` | on | on / off | Skills of every hero stop rising at the cap below. Off: vanilla's 1023. A skill that is already higher keeps its level. |
| Highest skill level | `skills.level_cap` | 350 | 300 to 2334 | The level at which every skill of every hero (you, companions, family and AI lords) stops rising. Up to 2334, the most the game's XP numbers can hold. |
| Cleave (your character only) | `skills.cleave.enabled` | on | on / off | Your own character's swings cut through the first man and on into the next: a two-handed polearm with Polearm above the skill below, or a two-handed sword, axe or mace with Two Handed above its skill below. Not companions or troops; in co-op each player's own character. A shield block or a hit that does no damage still stops the swing. |
| Cleave: Polearm skill | `skills.cleave.polearm_skill` | 250 | 0 to 2334 | Your Polearm skill must be above this to cleave with a swung two-handed polearm. |
| Cleave: Two Handed skill | `skills.cleave.two_handed_skill` | 250 | 0 to 2334 | Your Two Handed skill must be above this to cleave with a two-handed sword, axe or mace. |
| Cleave: force carried on | `skills.cleave.force_kept` | 0.6 | 0.5 to 0.95 | Share of the swing's force carried into the next man: at 0.6 the second man is hit with 60% of it and the third with 36%. The game's own two-handed axes and maces keep at most half (less what armour absorbed), and nothing else carries on. |
| Cleave: most men per swing | `skills.cleave.max_men` | 3 | 2 to 10 | Most men one swing cuts through (at least two). The swing also stops when its force would drop below a quarter. |

### Control groups

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Control-group presets | `control_groups.enabled` | on | on / off | Assign a battle control group to each troop type and tier (Control groups button in the party screen, or the hotkey); your troops deploy in their group in battles you command, with any number of troops. |
| Re-apply after deployment | `control_groups.reapply_after_deployment` | on | on / off | When deployment ends, moves troops that the order-of-battle screen sorted elsewhere back into their preset group. |
| Control groups button in the party screen | `control_groups.party_button` | on | on / off | Shows a "Control groups" button at the bottom of the party screen on the campaign map, above Cancel and Done, that opens the preset editor (the hotkey works as well). Presets work with any number of troops. |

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
| Culture on the nameplate | `culture.nameplate.on_map` | off | on / off | Settlement names on the campaign map also show the culture mixture and how much it moved today. Off by default: the Governance window's Culture section and the Manage town screen show it instead. |
| Show the mixture below this leading share | `culture.nameplate.mixed_below` | 0.995 | 0.5 to 1 | The nameplate lists the mixture when the leading culture holds less than this share of the settlement. |
| Show the day's movement from (%) | `culture.nameplate.moved_from_percent` | 0.05 | 0 to 10 | The nameplate shows how much the mixture moved today when it moved at least this many percent. |
| Cultures listed on the nameplate | `culture.nameplate.max_cultures` | 3 | 1 to 6 | At most this many cultures are listed on a nameplate, largest first. |

### Towns

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| A tournament in every town | `towns.tournaments.enabled` | on | on / off | Every town's arena always holds a tournament: each one runs its full 15 days, and the next starts the day after (vanilla holds them now and then and ends them early at random). Not while the town is besieged. |
| Daily chance a new tournament starts | `towns.tournaments.start_chance` | 1 | 0 to 1 | Each day, the chance that a town without a tournament starts one (once vanilla's 15 days since the last one have passed). 1 = the next day. |
| Bigger tournament bets | `towns.tournament_bets.enabled` | on | on / off | Raises the most you can bet on yourself in each tournament round (the game's 150 denars, 300 with the Deep Pockets perk) by the multiplier below. The stake, your total bet over the rounds, can grow by the same factor. |
| Tournament bet multiplier | `towns.tournament_bets.mult` | 15 | 1 to 50 | Multiplier on the maximum bet per round: at 15, 2250 denars (4500 with Deep Pockets). |
| Three tournament prizes | `towns.tournament_prizes.enabled` | on | on / off | A tournament awards an armour piece, a weapon and a standard instead of one prize, all from the game's own prize pool and at the same relative value as the game's prize (which is one of the three; a horse is swapped for armour or a weapon). The winner's party gets all three when it is led by a player; AI winners keep one prize. |
| Players duel in co-op tournaments | `towns.tournament_duels.enabled` | on | on / off | Co-op: when two or more players enter the same tournament, round one is fought one against one and the players are drawn against each other, so the tournament opens with a live duel between you (with three players, the third faces a fighter). The game's own draw sometimes picks this format; the rest of the tournament is unchanged. Tournament fights never change a hero's health, so you leave with the health you came in with. Off: the normal random draw. Single-player is unchanged. |
| Development on the map | `towns.development.nameplate` | on | on / off | Shows each town's and castle's development on its name on the campaign map: the number of building levels completed beyond the ones every settlement starts with, for example "Pravend [12]". The Governance window lists them. |
| Tournament list at the arena | `towns.arena_info.enabled` | on | on / off | A panel beside the arena's menu lists every town holding a tournament, nearest first: how far it is at your party's speed, its prize, and the town you are in. Each town's Track button marks it on the map (Untrack removes the mark); track as many as you like. The menu stays usable while the list is shown. The arena's "Tournaments elsewhere" option shows or hides the list. |
| Show the list in the arena's menu | `towns.arena_info.popup_on_enter` | on | on / off | Shows the tournament list whenever you are in the arena's menu, until you hide it (its Hide button, or the arena's "Tournaments elsewhere" option, which shows it again). Off: the list starts hidden and that option shows it. |
| Trade tips in town markets | `towns.trade_panel.enabled` | on | on / off | When you trade in a town's market, a panel in the middle of the trade screen lists the goods on sale that sell for the most in another town, and where. It uses only what you already know: the prices on the screen and the trade rumours in the item tooltips (prices you heard in other towns in the last 10 days). It does the sums for you; your Trade skill decides how much of the working it shows. It steps aside while an item's tooltip is open. |
| Trade tips start open | `towns.trade_panel.open` | on | on / off | The trade tips panel starts open in the market. Its Hide button folds it to its title bar (Show opens it again) until the end of the session. |
| Trade tips at any skill | `towns.trade_panel.rows` | 3 | 1 to 12 | How many goods the panel lists at Trade 0. Each level of detail (see below) adds two, up to 12. |
| Trade skill per level of detail | `towns.trade_panel.skill_step` | 25 | 0 to 150 | Every this many points of Trade skill the panel shows one more figure: profit per item (25 by default), how many you can afford and the profit on them (50), a second town (75), and how old the price is and how far the town is (100). 0 shows everything at any skill. |

### Legends

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| The Chronicle of Calradia | `legends.enabled` | on | on / off | The campaign writes its own history: battles, sieges, wars, deaths, weddings, realms that rise and fall. Read it in the Chronicle (Ctrl+F8 on the campaign map). A campaign that is already running starts with what the game still remembers of it. Off: nothing new is written, and the features below rest too; what is already in the book stays. |
| Soldiers in a battle worth a name | `legends.min_battle` | 300 | 100 to 2000 | A battle with at least this many soldiers on both sides together is given a name and a place in the book. A battle one of the players fights in needs only a third of it. |
| Lords earn names | `legends.names.enabled` | on | on / off | Lords are given a second name for what they do: taking cities, winning against the odds, breaking sieges, raiding, slaying a ruler, beating a player again and again. It shows wherever the game shows the lord's name. A lord carries one, and trades it only for a greater one. Off: the names lords already carry are taken back within a day. |
| Players' clans carry their names too | `legends.names.players` | off | on / off | Off: players, their family and companions earn names in the Chronicle, but keep their own name everywhere else. On: theirs change like the lords'. |
| Rivals | `legends.rivals.enabled` | on | on / off | A lord who beats you, or whom you beat, remembers it. After enough meetings they are your rival, then your sworn enemy, then your nemesis. They speak to you before a battle, and the Chronicle keeps the score. |
| Rivals drill harder (percent per level) | `legends.rivals.drill_percent` | 25 | 0 to 200 | A rival's own party earns this much more daily troop XP per level of rivalry (rival 1, sworn enemy 2, nemesis 3): they are getting ready for you. Works on top of the daily troop XP of AI lords and needs it switched on. 0 = no difference. |
| Renown for beating a rival (per level) | `legends.rivals.renown` | 15 | 0 to 200 | Your clan's extra renown when you beat a rival in battle, times the level of the rivalry (rival 1, sworn enemy 2, nemesis 3). |

### The Ashen Host

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| The Ashen Host | `ashen.enabled` | on | on / off | An invasion from the sea. After three signs a warlord lands with an army about as strong as one realm, takes a town and burns its way inland, at war with everybody and deaf to peace. It ends when a player beats the warlord in battle. Follow it on the War Table (Ctrl+F6). Switched off, no Host lands; one that is already ashore goes on as an ordinary realm. |
| Days until the first sign | `ashen.first_sign_days` | 2 | 0 to 1000 | Counted from the first day this campaign runs with the Ashen Host. |
| Days between the signs | `ashen.sign_days` | 3 | 1 to 100 | There are three signs, then the Host lands: with 2 days until the first and 3 between them it lands on the 11th day. |
| Strength of the Host (percent) | `ashen.strength_percent` | 100 | 25 to 300 | 100: a little more than an average realm of this campaign has in the field when it lands, at least 1,200 and at most 6,000 soldiers. |
| Landings | `ashen.landings` | 3 | 1 to 10 | How often ships come in, the first landing included. More only land while the Host holds a town. |
| Days between landings | `ashen.landing_days` | 21 | 3 to 200 | Later landings are much smaller than the first and fill up the Host's parties. |
| Years until the next Host | `ashen.return_years` | 3 | 0 to 50 | After a Host is broken another gathers under another warlord. 0: never. |
| Struck realms make peace with each other | `ashen.truce` | on | on / off | A realm that loses a town or castle to the Host makes peace with every other realm the Host has robbed. Realms ruled by a player are never bound. |
| The warlord's health (times) | `ashen.warlord.health` | 8 | 1 to 50 | How much more than an ordinary lord the warlord withstands in battle. His captains withstand about a third of it. |
| The warlord's damage (times) | `ashen.warlord.damage` | 1.5 | 0.5 to 5 | His captains get half of the extra. He grows more dangerous twice: at two thirds and at one third of his health. |
| Soldiers with burning weapons (percent) | `ashen.fire.weapons_percent` | 15 | 0 to 50 | Of the Host's soldiers on foot who fight hand to hand. What they strike may burn. |
| Burning arrows (percent) | `ashen.fire.arrows_percent` | 25 | 0 to 100 | Of the arrows and bolts the Host's archers shoot. Who is hit by one burns for some seconds. |
| Fire hurts | `ashen.fire.burning` | on | on / off | On: whoever is set alight takes 4 damage a second for 5 seconds. Off: fire is only seen. |
| Relics | `ashen.relics.enabled` | on | on / off | The warlord and each of his captains carry a relic. Beat one in battle and it is yours: a burning blade, a horn that puts heart into your men, a coal that lets you stand up again. Give them to your companions on the War Table. If a lord of another realm is quicker, he carries it until somebody beats him. |
| Beacons | `ashen.beacons.enabled` | on | on / off | While the Host is ashore every player can light the beacons on the War Table: the nearest lords who aren't your enemies ride with you for some days. |
| Lords who answer the beacons | `ashen.beacons.lords` | 6 | 1 to 20 | At most so many come, the nearest first. |
| Days they stay | `ashen.beacons.days` | 10 | 1 to 60 | Then they go their own ways again. |
| Days until the beacons can be lit again | `ashen.beacons.again_days` | 21 | 1 to 200 | For each player. |

### Co-op

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| March together | `coop.march.enabled` | on | on / off | Co-op only. Start a conversation with the other player's party and pick "Let's march together": when the conversation ends your party follows theirs on the map, as the game's own follow order does. Any order you give pauses the march; it resumes when that order is done. Pick "I will go my own way now" in a later conversation to stop. Nothing is saved: loading a save ends the march. |
| Marching: move to the leader's battles | `coop.march.join_battles` | on | on / off | While you march with another player and their party fights a field battle near yours, your party moves to that battle once, as clicking on it would. The game's join menu then opens and you choose whether and how to join. |
| Marching: battle distance | `coop.march.join_distance` | 3 | 0.5 to 15 | How close (map units) your party must be to the leader's field battle before it moves there. 3 is the game's own radius for parties joining a nearby encounter. |
| Marching: seconds between checks | `coop.march.check_seconds` | 0.5 | 0.1 to 5 | How often (real seconds) the follower's game checks the march. Lower follows battles and stops more quickly. |
| Marching: seconds before resuming | `coop.march.resume_seconds` | 1 | 0 to 30 | After your own order is done (or the conversation ends), your party must stand idle this long, with the campaign running, before it follows the leader again. |
| Sieges: break in during an assault | `coop.siege.break_in` | on | on / off | Co-op only. Coop greys out "Break in to help the defenders" once the assault on a town or castle that a player defends has begun ("Not available while a player is involved in this siege."). With this on, a player who could break in before the assault (at war with the besiegers, not with the defenders) still can while it is being fought: they pay the usual break-in losses, enter, and join the running siege battle beside the defending player. Never while a player is among the besiegers, and "Assault the siege camp" stays blocked. |
| Sieges: besiegers still assault | `coop.siege.free_besiegers` | on | on / off | Co-op only, decided by the host. A player who breaks into a besieged town before the assault restarts their encounter with the besieging lord, and Coop holds that lord as if in a conversation until the player leaves: the besiegers never decide to assault while the player waits inside, and a second player who breaks in is told another player is interacting with them. With this on that lord is not held for a player inside the walls, as in single-player: the besiegers assault when they are ready and every player inside defends together. |
| Battles: troops that appear off the map | `coop.stray_spawns.enabled` | on | on / off | When a player's game leaves a co-op battle, Coop hands the battle to another player and sends in the reserves without a place to stand: the game puts them at the corner of the map, outside it, and the engine then drops them on whatever walkable ground it finds, which can be out of the fight. With this on, a soldier about to be built at the corner gets his side's reinforcement point instead (the base game never builds troops there). In sieges the log also says, once a minute, when nearly all the attackers have stopped moving, so a stalled assault shows in the log. |
| Battles: AI soldiers leave items on the ground | `coop.pickup_guard.enabled` | on | on / off | Co-op only, decided by the host. In co-op battles the AI soldiers don't pick up weapons, arrows or shields lying on the ground. Players still pick things up, and soldiers still take stones and fire pots from the piles on the walls. The game's own search for something to pick up crashed a player's game in a co-op siege: it read an item that had already been taken off the ground, while Coop was removing, re-creating and taking back items to keep both players' battles the same. Off lets them pick up again, as in single-player. |
| Battles: no crash when a horse leaves before its rider is seen | `coop.newborn_guard.enabled` | on | on / off | The game keeps a new soldier hidden until he and his horse are loaded, and crashes if the horse is taken away in that moment. Coop does that in full battles: at 2,000 soldiers and horses it holds new ones back, and later applies their arrival, their death and their horse running off all at once. That crashed a player's game. With this on, whoever stays behind is shown at once and the game stops waiting for the other. Nothing else about the battle changes. |
| Map: parties near players react in time | `coop.map_reactions.enabled` | on | on / off | Co-op only, decided by the host. Coop lets each party on the map think only once every second or two, which is up to a few hours of campaign time on fast-forward. Lords then stood still while a large army walked up to them, or ran a short way and stopped. With this on, lords, caravans, villagers and bandits near a player decide as often as in single-player: they run from an army they can't beat and keep running, and they give chase as quickly. |
| Map: distance from players | `coop.map_reactions.distance` | 30 | 10 to 100 | How near (map units) to a player's party that applies. Lords notice an enemy at 9; towns are about 50 apart. Higher covers more of the map and makes the host's server work harder. |
| Host: the server closes after you | `coop.server_close.enabled` | on | on / off | Co-op only, on the host's PC. Coop runs the campaign in a second Bannerlord window, the server, and leaves it running when you close your own game. With this on the server saves and closes by itself when your game is closed and nobody is connected: half a minute after you quit, or after the wait below when your game crashed or your friend was the last to leave, so whoever it was can come back. The save is called coop_closed_1, 2 or 3, the oldest being replaced. If it can't save, the server stays open and says so. |
| Host: minutes the server waits | `coop.server_close.wait_minutes` | 10 | 1 to 120 | How long the empty server waits after the host's game crashed, or after a friend who was playing on without the host has left, before it saves and closes. |
| Host: no party names in the server's window | `coop.server_map.no_party_names` | on | on / off | Co-op only, on the host's PC. The server's window has a map of its own on which every party of the campaign is in sight, and the game drew and sorted the names of all of them every frame. With many parties that took more than half of the server's time: in a hosted Middle-earth a day at fast-forward took 50 to 58 seconds, and without the names it takes 26. With this on the server's own map shows no names over parties. Yours and your friend's games show them as always. Switched off, the names are back the next time you host. |
| Host: the server's window takes input only in front | `coop.server_input.enabled` | on | on / off | Co-op only, on the host's PC. Coop keeps the server running while its window is behind others, and the game then still read the game controller: each press of a gamepad button, in your own game or in any other program, reached the server's map too, and one that stops or starts the time there did so for both of you. With this on the server's window takes keyboard, mouse and controller only while it is in front. Off, it takes them always, as Coop has it. |

### Interface

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| Settings screen and hotkeys | `ui.settings_screen.enabled` | on | on / off | Shows the Scarcity & Steel entry in the campaign's Esc menu and enables the hotkeys below. The main-menu entry always stays, so this can be switched back on. Personal: saved on this machine only. |
| Hotkey modifier | `ui.hotkey_modifier` | Ctrl | None \| Ctrl \| Alt \| Shift | Key to hold together with the hotkeys below. Personal: saved on this machine only. |
| Hotkey: settings screen | `ui.hotkey_settings` | F10 | Off \| F5 \| F6 \| F7 \| F8 \| F9 \| F10 \| F11 \| F12 | Opens this settings screen: in the main menu, on the campaign map (also with its Esc menu open) and on the party, inventory, clan and kingdom screens; not in battles. Personal: saved on this machine only. |
| Hotkey: skill tree | `ui.hotkey_skill_pool` | F9 | Off \| F5 \| F6 \| F7 \| F8 \| F9 \| F10 \| F11 \| F12 | Opens the skill tree on the campaign map (skills, perks and the skill XP pool of your clan's heroes). Personal: saved on this machine only. |
| Hotkey: control-group presets | `ui.hotkey_control_groups` | F11 | Off \| F5 \| F6 \| F7 \| F8 \| F9 \| F10 \| F11 \| F12 | Opens the control-group preset editor in the party screen or on the campaign map. Personal: saved on this machine only. |
| Hotkey: governance | `ui.hotkey_governance` | F7 | Off \| F5 \| F6 \| F7 \| F8 \| F9 \| F10 \| F11 \| F12 | Opens the Governance window on the campaign map: the settlement you are in (or your realm when you are in none), with approval, taxes, food and your realm's wars. Personal: saved on this machine only. |
| Hotkey: the Chronicle | `ui.hotkey_chronicle` | F8 | Off \| F5 \| F6 \| F7 \| F8 \| F9 \| F10 \| F11 \| F12 | Opens the Chronicle of Calradia on the campaign map: the campaign's history year by year, its great battles, the lords with a name, your rivals and the realms. Personal: saved on this machine only. |
| Title card before battles | `ui.battle_card` | on | on / off | Shows the name of the battle, both commanders and both armies for a few seconds when a large battle or a battle against a rival begins, with the rival's words to you. It takes no input. Needs the Chronicle (legends.enabled). Personal: saved on this machine only. |
| Celebrate the new year | `ui.new_year` | on | on / off | On the first day of every campaign year: fireworks over the map for a few seconds, and what the old year will be remembered as. Needs the Chronicle (legends.enabled). Personal: saved on this machine only. |
| Hotkey: the War Table | `ui.hotkey_war_table` | F6 | Off \| F5 \| F6 \| F7 \| F8 \| F9 \| F10 \| F11 \| F12 | Opens the War Table on the campaign map: where the Ashen Host stands, its lords, the relics and the beacons. Personal: saved on this machine only. |
| Fire of the Ashen Host | `ui.ashen_fire` | All | Off \| Some \| All | How much fire is drawn on the map and in battles against the Ashen Host. Some: about a third of the flames and no lights, for slower PCs. Off: no flames and no smoke in the air. Personal: saved on this machine only. |
| Key in battle: the Horn of Ash | `ui.horn_key` | J | Off \| H \| I \| J \| K \| N \| U | Sounds the Horn of Ash in battle, if your character carries it. Personal: saved on this machine only. |

### RTS camera

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| RTS camera | `rts.camera.enabled` | on | on / off | RTS Camera by Li Zhenhuan, built into the mod: a free camera to watch and command the battle from above, taking over any of your troops, and commanding on after your character falls. Off: none of it loads. In Middle-earth it stands in for the Seat of Seeing (Q) and the Marshal's Word of Tales from the Age of Men, which come back when it is off; the command system below is then off too. Takes effect the next time the game starts. Personal: saved on this machine only. |
| Keep commanding after you fall | `rts.camera.keep_command_after_fall` | on | on / off | When your character falls in a battle, the view switches to the free camera and you keep commanding every formation you commanded, until the battle ends. One of your troops stands in for you (the AI fights with it) so the game does not hand your formations to the AI. In co-op each player keeps commanding their own troops. Personal: saved on this machine only. |
| Take over a troop when you fall | `rts.camera.control_ally_after_death` | In the free camera only | Never \| In the free camera only \| Always | Without the option above: when you fall, take over one of your troops at once: never, only if you were in the free camera, or always. You can also take over a troop at any time with the control-troop key. Personal: saved on this machine only. |
| Prefer troops of your formation | `rts.camera.prefer_same_formation` | on | on / off | When looking for a troop to take over, prefer one from the formation your character was in. Personal: saved on this machine only. |
| Only troops of your party | `rts.camera.party_troops_only` | off | on / off | Take over only troops of your own party, not an allied lord's. Personal: saved on this machine only. |
| Only heroes | `rts.camera.heroes_only` | off | on / off | Take over only heroes (companions and lords), not ordinary troops. Personal: saved on this machine only. |
| Skip retreating troops | `rts.camera.ignore_retreating` | on | on / off | Never take over a troop that is fleeing the battle. Personal: saved on this machine only. |
| Start in the free camera | `rts.camera.default_free_camera` | During deployment | Never \| During deployment \| Always | When a battle starts in the free camera: never, while you deploy your troops, or always. Personal: saved on this machine only. |
| Free camera height | `rts.camera.raised_height` | 10 | 0 to 50 | How many metres the camera rises when you switch to the free camera. Personal: saved on this machine only. |
| Your character in the free camera | `rts.camera.character_control` | The AI | Nobody (stands still) \| The AI \| You | Who controls your character while you are in the free camera: nobody, the AI (it fights and follows orders like your troops), or your own movement keys. Personal: saved on this machine only. |
| Your character's formation | `rts.camera.player_formation` | General (none) | Infantry \| Ranged \| Cavalry \| Horse archers \| Skirmishers \| Heavy infantry \| Light cavalry \| Heavy cavalry \| General (none) | The formation your character joins (see the next setting). Personal: saved on this machine only. |
| Formation at deployment | `rts.camera.assign_player_formation` | Always the default | Default, or general \| Always the default \| The formation above | Which formation your character joins at deployment: the game's choice or the general formation, always the game's choice, or the formation chosen above. Personal: saved on this machine only. |
| Same camera speed at every height | `rts.camera.constant_speed` | off | on / off | The free camera moves at the same speed however high it is. Personal: saved on this machine only. |
| Camera height follows the ground | `rts.camera.height_follows_terrain` | off | on / off | The free camera keeps its height above the ground, except over walls, houses and rocks. Personal: saved on this machine only. |
| Camera passes through the ground | `rts.camera.ignore_terrain` | off | on / off | The free camera is not stopped by the ground and buildings. Personal: saved on this machine only. |
| Camera leaves the battlefield | `rts.camera.ignore_boundaries` | off | on / off | The free camera is not held inside the battlefield's edges. Personal: saved on this machine only. |
| Limit camera distance by skill | `rts.camera.limit_distance` | off | on / off | The free camera stays within a distance of your troops that grows with your Tactics and Scouting skills (campaign only). Personal: saved on this machine only. |
| Turn the view when leaving the free camera | `rts.camera.follow_facing` | Only for a new troop | Never \| Only for a new troop \| Always | Whether the view turns to where your character faces when you leave the free camera. Personal: saved on this machine only. |
| Free camera while ordering | `rts.camera.switch_on_ordering` | off | on / off | Opening the order menu switches to the free camera, and closing it switches back. Personal: saved on this machine only. |
| Order menu in the free camera | `rts.camera.order_on_switching` | on | on / off | Switching to the free camera opens the order menu, and switching back closes it. Personal: saved on this machine only. |
| Keep the order menu open (free camera) | `rts.camera.keep_order_ui_free` | on | on / off | In the free camera the order menu stays open after an order. Personal: saved on this machine only. |
| Keep the order menu open (raised view) | `rts.camera.keep_order_ui_elevated` | off | on / off | With the raised order view the order menu stays open after an order. Personal: saved on this machine only. |
| Raised view for orders | `rts.camera.elevated_trigger` | On opening the order menu | Never \| On opening the order menu \| On a movement order | When the view rises while you give orders from your character: never, when the order menu opens, or when you place a movement order. Personal: saved on this machine only. |
| Raised view: delay | `rts.camera.elevated_delay` | 0.35 | 0.01 to 2 | Seconds before the raised view starts to rise. Personal: saved on this machine only. |
| Raised view: rise time | `rts.camera.elevated_duration` | 0.7 | 0.01 to 3 | Seconds the raised view takes to rise. Personal: saved on this machine only. |
| Raised view: return time | `rts.camera.elevated_off_duration` | 1 | 0.01 to 3 | Seconds the raised view takes to come back down. Personal: saved on this machine only. |
| Key hints in the free camera | `rts.camera.hotkey_hint` | on | on / off | Shows the RTS camera's keys while you are in the free camera. Personal: saved on this machine only. |
| RTS camera messages | `rts.camera.messages` | on | on / off | Shows the RTS camera's messages (switching camera, taking over a troop). Personal: saved on this machine only. |
| Slow motion speed | `rts.camera.slow_motion_factor` | 0.2 | 0.05 to 1 | Battle speed in slow motion (0.2 = a fifth of normal speed). Not in co-op battles, where every player's machine runs its own troops (DECISIONS RT4). Personal: saved on this machine only. |
| Slow motion in the free camera | `rts.camera.slow_motion_in_free_camera` | off | on / off | The battle slows down whenever you are in the free camera. Not in co-op battles, where every player's machine runs its own troops (DECISIONS RT4). Personal: saved on this machine only. |
| Slow motion key | `rts.camera.slow_motion_key_mode` | Press to switch | Press to switch \| Hold | Whether the slow motion key switches slow motion on and off, or slows the battle only while held. Personal: saved on this machine only. |
| Own fast forward speed | `rts.camera.override_fast_forward` | off | on / off | Fast forward runs at the speed below instead of the game's ten times. Takes effect the next time the game starts. Personal: saved on this machine only. |
| Fast forward speed | `rts.camera.fast_forward_speed` | 3 | 2 to 10 | Battle speed in fast forward, with the setting above on. Not in co-op battles, where every player's machine runs its own troops (DECISIONS RT4). Personal: saved on this machine only. |
| Fast forward key | `rts.camera.fast_forward_key_mode` | Press to switch | Press to switch \| Hold | Whether the fast forward key switches fast forward on and off, or speeds the battle only while held. Personal: saved on this machine only. |
| Fast forward hideouts | `rts.camera.fast_forward_hideout` | Never | Never \| Until the boss fight \| Always | Hideout fights run in fast forward with the AI controlling your character: never, until the duel with the bandit leader, or always. Not in co-op battles, where every player's machine runs its own troops (DECISIONS RT4). Personal: saved on this machine only. |
| Your ship in the free camera | `rts.camera.ship_control` | The AI | Nobody \| The AI \| You | War Sails: who steers your ship while you are in the free camera. Personal: saved on this machine only. |
| When you stop steering | `rts.camera.ship_steering` | Nobody | Nobody \| A soldier \| Delegated command | War Sails: who steers your ship when you let go of the helm. Personal: saved on this machine only. |
| Swap Retreat and Delegate Command | `rts.camera.swap_retreat_delegate` | on | on / off | War Sails: swaps the keys and buttons of the Retreat and Delegate Command orders, so Delegate Command is on F6. Personal: saved on this machine only. |
| Key: free camera | `rts.camera.key_free_camera` | M | Off \| M \| ' (apostrophe) \| ; (semicolon) \| , (comma) \| . (full stop) \| / (slash) \| [ \| ] \| Home \| End \| Insert \| Delete \| Page Up \| Page Down \| Numpad 0 \| Numpad 5 \| Numpad 6 \| Numpad 7 \| Numpad 8 \| Numpad 9 | Switches between the free camera and your character. Keys typed into a text box (chat) never count. Personal: saved on this machine only. |
| Key: take over a troop | `rts.camera.key_control_troop` | ' (apostrophe) | Off \| M \| ' (apostrophe) \| ; (semicolon) \| , (comma) \| . (full stop) \| / (slash) \| [ \| ] \| Home \| End \| Insert \| Delete \| Page Up \| Page Down \| Numpad 0 \| Numpad 5 \| Numpad 6 \| Numpad 7 \| Numpad 8 \| Numpad 9 | In the free camera: takes over the troop the camera follows, or the nearest of your troops; with the order menu open, moves the camera to the selected formation. Personal: saved on this machine only. |
| Key: pick a troop | `rts.camera.key_select_character` | ; (semicolon) | Off \| M \| ' (apostrophe) \| ; (semicolon) \| , (comma) \| . (full stop) \| / (slash) \| [ \| ] \| Home \| End \| Insert \| Delete \| Page Up \| Page Down \| Numpad 0 \| Numpad 5 \| Numpad 6 \| Numpad 7 \| Numpad 8 \| Numpad 9 | Pick a troop with the mouse, to follow it with the camera or take it over. Personal: saved on this machine only. |
| Key: hide the interface | `rts.camera.key_toggle_hud` | Home | Off \| M \| ' (apostrophe) \| ; (semicolon) \| , (comma) \| . (full stop) \| / (slash) \| [ \| ] \| Home \| End \| Insert \| Delete \| Page Up \| Page Down \| Numpad 0 \| Numpad 5 \| Numpad 6 \| Numpad 7 \| Numpad 8 \| Numpad 9 | Hides and shows the battle interface (Home always brings it back). Personal: saved on this machine only. |
| Key: pause | `rts.camera.key_pause` | / (slash) | Off \| M \| ' (apostrophe) \| ; (semicolon) \| , (comma) \| . (full stop) \| / (slash) \| [ \| ] \| Home \| End \| Insert \| Delete \| Page Up \| Page Down \| Numpad 0 \| Numpad 5 \| Numpad 6 \| Numpad 7 \| Numpad 8 \| Numpad 9 | Pauses and resumes the battle. Not in co-op battles, where every player's machine runs its own troops (DECISIONS RT4). Personal: saved on this machine only. |
| Key: slow motion | `rts.camera.key_slow_motion` | , (comma) | Off \| M \| ' (apostrophe) \| ; (semicolon) \| , (comma) \| . (full stop) \| / (slash) \| [ \| ] \| Home \| End \| Insert \| Delete \| Page Up \| Page Down \| Numpad 0 \| Numpad 5 \| Numpad 6 \| Numpad 7 \| Numpad 8 \| Numpad 9 | Slow motion (see Slow motion key). Not in co-op battles, where every player's machine runs its own troops (DECISIONS RT4). Personal: saved on this machine only. |
| Key: fast forward | `rts.camera.key_fast_forward` | . (full stop) | Off \| M \| ' (apostrophe) \| ; (semicolon) \| , (comma) \| . (full stop) \| / (slash) \| [ \| ] \| Home \| End \| Insert \| Delete \| Page Up \| Page Down \| Numpad 0 \| Numpad 5 \| Numpad 6 \| Numpad 7 \| Numpad 8 \| Numpad 9 | Fast forward (see Fast forward key). Not in co-op battles, where every player's machine runs its own troops (DECISIONS RT4). Personal: saved on this machine only. |

### RTS commands

| Setting | Console key | Default | Range | What it does |
|---|---|---|---|---|
| RTS command system | `rts.command.enabled` | on | on / off | RTS Camera's Command System by Li Zhenhuan, built into the mod: select formations with the mouse, order attacks on one enemy formation, queue orders, move formations together, volley fire and formation shape fixes. Off: none of it loads. Takes effect the next time the game starts. Personal: saved on this machine only. |
| Select formations with the mouse | `rts.command.click_select` | on | on / off | With the order menu open, a middle click on one of your formations selects it (Ctrl adds or removes it). Personal: saved on this machine only. |
| Attack one enemy formation | `rts.command.attack_formation` | on | on / off | With the order menu open, a middle click on an enemy formation orders the selected formations to charge it (hold Alt to keep their movement order and only focus their attacks). Personal: saved on this machine only. |
| No attack from formation icons | `rts.command.disable_native_attack` | off | on / off | Clicking an enemy formation's icon no longer orders an attack, so attacks are not ordered by accident. Personal: saved on this machine only. |
| When the attacked formation is gone | `rts.command.after_target_eliminated` | Hold | Charge \| Hold | What formations ordered to attack one enemy formation do once it is gone: charge the rest, or hold where they are. Personal: saved on this machine only. |
| Troop highlight (your character) | `rts.command.highlight_character_mode` | Ground marker | None \| Outline \| Ground marker | How selected troops are marked while you command from your character. Personal: saved on this machine only. |
| Troop highlight (free camera) | `rts.command.highlight_rts_mode` | Ground marker | None \| Outline \| Ground marker | How selected troops are marked while you command from the free camera. Personal: saved on this machine only. |
| Highlight with the indicator key | `rts.command.highlight_with_indicators` | Always | Never \| In the free camera only \| Always | Whether holding the game's show-indicators key (Alt) also marks the troops. Personal: saved on this machine only. |
| Highlight troops without a formation | `rts.command.highlight_without_formation` | off | on / off | Troops outside any formation can be marked too. Personal: saved on this machine only. |
| Movement target (your character) | `rts.command.target_style_character_mode` | New marker only | The game's \| New marker only \| Always visible | How the target of a movement order is shown while you command from your character. Personal: saved on this machine only. |
| Movement target (free camera) | `rts.command.target_style_rts_mode` | Always visible | The game's \| New marker only \| Always visible | How the target of a movement order is shown while you command from the free camera. Personal: saved on this machine only. |
| Movement target fade-out | `rts.command.target_fade_out` | 0.5 | 0 to 2 | Seconds the movement target marker takes to fade out. Personal: saved on this machine only. |
| Order queue: flags | `rts.command.queue_flags` | In the free camera only | Never \| In the free camera only \| Always | When the targets of queued orders (hold Shift while ordering) are marked with flags. Personal: saved on this machine only. |
| Order queue: arrows | `rts.command.queue_arrows` | In the free camera only | Never \| In the free camera only \| Always | When queued orders are joined by arrows. Personal: saved on this machine only. |
| Order queue: formation shapes | `rts.command.queue_shapes` | Always | Never \| In the free camera only \| Always | When the formation's shape is shown at each queued movement target. Personal: saved on this machine only. |
| Move formations as a block | `rts.command.formation_lock` | Unless Alt is held | Never \| While Alt is held \| Unless Alt is held | When moving or turning several formations at once keeps their positions relative to each other. Hold Ctrl while dragging to keep their widths too. Personal: saved on this machine only. |
| Formations move together | `rts.command.speed_sync` | Wait for the last formation | Off \| Linear \| Catch up \| Wait for the last formation | How formations moved together keep pace: not at all, by adjusting speeds evenly, by letting slower ones catch up, or by waiting for the last one. Personal: saved on this machine only. |
| Hollow square formation | `rts.command.hollow_square` | on | on / off | Your square formations are hollow, and can be resized. Personal: saved on this machine only. |
| Square formation corners face out | `rts.command.square_corner_fix` | on | on / off | Soldiers at the corners of a square formation face diagonally outwards, so no side is left open. Personal: saved on this machine only. |
| Circle formation | `rts.command.circle_spacing` | Tight | Minimum \| Tight \| Loose | How closely soldiers stand in a circle formation. Personal: saved on this machine only. |
| Own spacing rule for mounted troops | `rts.command.override_mounted_spacing` | off | on / off | Uses the share below instead of the game's: above that share of mounted soldiers, a formation keeps the wider spacing of horsemen. Takes effect the next time the game starts. Personal: saved on this machine only. |
| Mounted share for wide spacing | `rts.command.mounted_spacing` | 0.1 | 0.01 to 0.5 | With the setting above on: the share of mounted soldiers above which a formation keeps horsemen's spacing (game: 0.1). Personal: saved on this machine only. |
| Face the enemy at the start | `rts.command.face_enemy_by_default` | off | on / off | Your formations face the enemy when the battle starts. Personal: saved on this machine only. |
| Clickable order menu | `rts.command.clickable_orders` | off | on / off | Order buttons and troop cards can be clicked with the mouse. This makes the game load every screen from its XML files instead of its built-in versions, which can slow screens down, so it is off by default (DECISIONS RT6). Takes effect the next time the game starts. Personal: saved on this machine only. |
| Clickable order menu: pick targets | `rts.command.clickable_orders_targets` | off | on / off | With the clickable order menu: hold Alt while giving a facing or engage order, then click its target. Personal: saved on this machine only. |
| Engage order for throwers | `rts.command.throwing_fix` | on | on / off | Formations with throwing weapons keep their distance under the Engage order and throw, instead of running into melee. Personal: saved on this machine only. |
| Engage order for throwers: AI too | `rts.command.throwing_fix_ai` | off | on / off | The setting above applies to the AI's formations too. Personal: saved on this machine only. |
| Throwers needed | `rts.command.thrower_ratio` | 0.5 | 0 to 1 | Share of a formation that must carry throwing weapons for it to keep its distance. Personal: saved on this machine only. |
| Throwing ammunition needed | `rts.command.remaining_ammo_ratio` | 0.1 | 0 to 1 | Share of their throwing weapons the throwers must have left for the formation to keep its distance. Personal: saved on this machine only. |
| Closer as ammunition runs out | `rts.command.shorten_range` | off | on / off | The less throwing ammunition is left, the closer the formation stands. Personal: saved on this machine only. |
| Defensive hold order | `rts.command.defensive_hold` | off | on / off | Adds an order that keeps troops in a shield wall or square in place with their shields up, instead of leaving the line to fight. Personal: saved on this machine only. |
| Defensive hold: strike back | `rts.command.attack_if_hit` | on | on / off | Troops on defensive hold attack an enemy who hits them. Personal: saved on this machine only. |
| Volley fire | `rts.command.volley` | on | on / off | Ranged formations can fire in volleys: auto volley (they fire together when most are ready), manual volley (they fire on your command), and the volley fire key. Personal: saved on this machine only. |
| Volley: aim while waiting | `rts.command.volley_pre_aim` | In auto and manual volley | In auto volley only \| In auto and manual volley | Whether archers keep aiming while they wait for the volley. Personal: saved on this machine only. |
| Auto volley: ready share | `rts.command.volley_ready_ratio` | 0.8 | 0.1 to 1 | Share of the formation that must be ready before an auto volley. Personal: saved on this machine only. |
| Volley: longest aim | `rts.command.volley_max_aim_time` | 1.5 | 0.1 to 10 | Seconds archers aim before they lower their bows while waiting. Personal: saved on this machine only. |
| Auto volley for bows and crossbows | `rts.command.auto_volley_bows` | on | on / off | Formations with bows or crossbows start in auto volley. Personal: saved on this machine only. |
| Auto volley for throwers | `rts.command.auto_volley_thrown` | off | on / off | Formations with throwing weapons start in auto volley. Personal: saved on this machine only. |
| Keep orders while disembarking | `rts.command.disembark_fix` | on | on / off | War Sails: troops rejoining their formation as they leave a ship in a naval raid keep its land movement order. Personal: saved on this machine only. |
| Key: auto volley | `rts.command.key_auto_volley` | Insert | Off \| M \| ' (apostrophe) \| ; (semicolon) \| , (comma) \| . (full stop) \| / (slash) \| [ \| ] \| Home \| End \| Insert \| Delete \| Page Up \| Page Down \| Numpad 0 \| Numpad 5 \| Numpad 6 \| Numpad 7 \| Numpad 8 \| Numpad 9 | Switches auto volley for the selected ranged formations. Personal: saved on this machine only. |
| Key: manual volley | `rts.command.key_manual_volley` | Delete | Off \| M \| ' (apostrophe) \| ; (semicolon) \| , (comma) \| . (full stop) \| / (slash) \| [ \| ] \| Home \| End \| Insert \| Delete \| Page Up \| Page Down \| Numpad 0 \| Numpad 5 \| Numpad 6 \| Numpad 7 \| Numpad 8 \| Numpad 9 | Switches manual volley for the selected ranged formations. Personal: saved on this machine only. |
| Key: volley fire | `rts.command.key_volley_fire` | End | Off \| M \| ' (apostrophe) \| ; (semicolon) \| , (comma) \| . (full stop) \| / (slash) \| [ \| ] \| Home \| End \| Insert \| Delete \| Page Up \| Page Down \| Numpad 0 \| Numpad 5 \| Numpad 6 \| Numpad 7 \| Numpad 8 \| Numpad 9 | Orders the selected formations in manual volley to fire. Personal: saved on this machine only. |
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
  They start over each time the game starts.
- Lag in battles (1.7.4): after each battle the mod's log has a line starting `[perf]`: frames per second, how many
  frames were slow, the number of soldiers, how long the game's own battle simulation took each frame, and how close
  the camera was to the crowd (`general.perf_log`), because what the camera sees can change the frame rate. With
  `general.perf_profile` on, the line also lists the mod's own cost. In co-op, both
  players' lines together show where a slow battle came from; [LAG.md](LAG.md) explains the numbers.
- After a crash, run `ScarcityAndSteel-CrashReport.exe` (the host sends it to the friend like the setup) **before
  starting the game again**, and send the zip it saves on the Desktop (`ScarcityAndSteel-CrashReport-<date>_<time>.zip`,
  usually under 1 MB). It takes Bannerlord's, Scarcity & Steel's and Coop's logs, Coop's and Bannerlord's crash
  folders, what Windows recorded about the game stopping, the setup's log and the launcher's module list. It uploads
  nothing and changes nothing. Steam ids, network addresses, the Windows user and account names, the PC's name and the
  game's machine id are replaced by placeholders; player names stay; memory dumps are left out. `about.txt` in the zip lists every file taken or left
  out. The other player can run it too, for the battle as their game saw it. Windows may warn about an unrecognised
  app, as with setup: More info → Run anyway.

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
- The build makes both setups; `tools\autotest.ps1 -Taom` runs any of the tests with TAOM, which must be installed.
- Design notes are in [DECISIONS.md](DECISIONS.md), status in [PROGRESS.md](PROGRESS.md), and the architecture in
  [docs/DEV_GUIDE.md](docs/DEV_GUIDE.md), which also says how to release an update (a new setup exe).

## Credits and licences

Nothing of *Tales from the Age of Men* is in this mod, its repository or its setups; it belongs to Team TAOM. The
Middle-earth setup also fetches `TAOM.CoopCompat` (MIT licence) from its makers' GitHub release.

Scarcity & Steel is original work, with one exception: since 1.7.4 it carries **RTS Camera and RTS Camera Command
System v5.5.5 by Li Zhenhuan** (MIT licence, © 2020 Li Zhenhuan; https://github.com/lzh-mb-mod/RTSCamera), built from
their source with the changes the mod needs, together with their MissionLibrary. Parts of that source are adapted from
Bannerlord's own code; those remain TaleWorlds' and are not covered by the MIT licence, as in the original. The mod
also bundles Harmony 2.4.2 (MIT licence, © Andreas Pardeike). Both licences, in full, are in `THIRD-PARTY-NOTICES.txt`
in the module folder.
