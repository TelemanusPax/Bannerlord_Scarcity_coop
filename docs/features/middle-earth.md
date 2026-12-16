# Middle-earth: Scarcity & Steel with Tales from the Age of Men

The same mod, played in the world of *Tales from the Age of Men* (TAOM), with the same co-op. Decisions ME1 to ME5 in
DECISIONS.md; the setup is described in README.md.

## How the mod knows the world

At module load `GameWorld.Detect()` asks which modules run. With `TAOM` among them the edition is Middle-earth, else
Calradia. The edition (`Core/Settings/Edition.cs`, `Editions.cs`) decides:

- **the settings file**: `settings-middle-earth.ini` beside Calradia's `settings.ini`, so the two worlds never change
  each other's settings;
- **which features give way** to TAOM's (next section): off whatever the file says, and not shown in the settings window;
- **settings with another default** in Middle-earth (none so far);
- **the army templates** (`ArmyTemplates.Use`), see below.

Coop only lets players with the same modules join, so all machines of a session are in the same world.

## What gives way to TAOM

The rule (the user's): where a feature of this mod directly contradicts TAOM, TAOM's stays.

| Off in Middle-earth | Settings | TAOM has instead |
|---|---|---|
| Skill pool: battle experience that you spend on skills yourself | `skills.pool.*` | Careers: a choice tree with ranks and a battle ability, opened by character level |
| Skill tree window and its perks | `skills.tree.*` | Careers |
| Skills that cost the same at every level, and the learning rate that goes with it | `skills.flat_learning.enabled`, `skills.learning_rate` | Careers, where attributes and focus points count as in the game |
| Swings that hit several enemies | `skills.cleave.*` | Its own cleaving blows |
| Mixed cultures, culture that drifts with its lords, the culture map | `culture.*` | Culture conversion: a conquered settlement takes its owner's culture |
| "Reunify the Empire" and the settings of the three imperial realms | `war.reunify.enabled`, `war.ai.imperial_*` | The War of the Ring |
| Bigger tournament bets | `towns.tournament_bets.*` | Its own, higher bets |

**Extra experience stays.** Without the skill pool the share that victories give goes straight into the skills a hero
already uses most (`SkillAwards.SpreadByLevel`), on the machine that runs the campaign; Coop brings the result to the
other player.

## Armies of the peoples of Middle-earth

Lords recruit toward an army template of their culture and fight with its battle plan, as in Calradia. Calradia's
templates would fit nobody here: TAOM gives some of the game's culture ids to other peoples (Dunland is `empire`, Rohan
`vlandia`, Dale `sturgia`, Harad `aserai`, Rhun `khuzait`). So Middle-earth has its own list, one or two for each of 26
peoples (`ArmyTemplates.MiddleEarth.cs`), and a plan for each in `TacticPlans.cs`. A lord's clan decides which of two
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
| Dunland (`empire`) | Dunlending Warband | 70 | 15 | 0 | 10 | 5 | Javelins at close range and an early charge of the whole warband. |
| Rhudaur (`rhudaur`) | Hillmen of Rhudaur | 70 | 25 | 0 | 5 | 0 | The hillmen advance under their archers' cover and charge early. |
| Harad (`aserai`) | Riders of Harad | 20 | 20 | 0 | 60 | 0 | Riders circle to the flanks and charge again and again; foot and archers hold the middle. |
| Harad (`aserai`) | Host of the Haradrim | 40 | 30 | 0 | 30 | 0 | Spears in the centre with archers behind; riders on both flanks use every opening. |
| Shaghana (`shaghana`) | Host of Shaghana | 45 | 30 | 0 | 25 | 0 | Spears in the centre with archers behind; riders on both flanks use every opening. |
| Rhun (`khuzait`) | Dragon Host of Rhun | 60 | 20 | 5 | 15 | 0 | A closed advance of shields and long spears with archers behind; riders guard the flanks. |
| Rhun (`khuzait`) | Wainriders | 20 | 15 | 0 | 40 | 25 | Mounted archers harass from every side; the riders charge the flanks when the enemy is spread out. |
| Umbar (`umbar`) | Corsairs of Umbar | 70 | 25 | 0 | 5 | 0 | The corsairs go forward under their archers' arrows and charge early. |

## The first co-op campaign

Coop's *Host* button hosts a campaign that was begun and saved in single-player. So for a new co-op campaign in
Middle-earth the host starts a TAOM campaign in single-player, makes the character, saves on the map, goes back to the main
menu and hosts that save. The other player joins and makes a character of their own. A later session hosts the same
save again.

## Tests

`tools\autotest.ps1 -Taom` runs the scripted tests in Middle-earth, `-World` writes down what the world is made of (peoples,
troop trees, kingdoms, game rules, patches that meet), and `-MakeSave` makes the single-player campaign that a hosted test
starts from (docs/DEV_GUIDE.md).
