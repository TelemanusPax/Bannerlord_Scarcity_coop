# The Chronicle of Calradia (1.14.0)

Settings area "Legends" (`legends.*`), and `ui.hotkey_chronicle`, `ui.battle_card`, `ui.new_year` under Interface. Code:
`Features/Legends/`, `Core/Legends/`. Decisions LG1-LG9. Calradia only: in Middle-earth all of it gives way (LG9).

## What players see

| What | When | How |
|---|---|---|
| **The Chronicle** | Ctrl+F8 on the campaign map, and by itself the first time | A book: its cover, every year newest first, *Great battles*, *Names of renown*, *Your rivals*, *The realms*. Entries about your own clan have a red mark. *Keep a copy* writes the whole book as a web page into `Documents\Mount and Blade II Bannerlord\Chronicles` |
| **Names** | Once a day, from what lords did | A lord becomes "the Wolf", "Ironhand", "the Unbroken" ... wherever the game shows their name |
| **Rivals** | After enough meetings with one lord | Rival, sworn enemy, nemesis: they speak to you before a battle, drill their men harder, and beating them brings your clan extra renown |
| **The title card** | A battle of a third of `legends.min_battle` (100 soldiers) or against a rival, once the armies are placed | The battle's name, both commanders, realms and numbers, the rival's words; nine seconds, no input |
| **The new year** | The first day of a campaign year, on the map | Fireworks and what the old year will be remembered as; sixteen seconds, no input |

## What is written down

Battles of `legends.min_battle` soldiers (300; a third of it with a player in them) in which the smaller side has at least 50 men (25)
and a tenth of the larger one, storms, fiefs that change hands, wars and peace,
alliances, realms that rise, fall or change their ruler, clans that change sides, deaths, weddings, births in the ruling and
the players' clans, rulers and players taken prisoner, tournaments players win, new names, new rivalries. Each entry has a
weight. The book keeps the weightiest of an old year (`Chronicle.Trim`), so it doesn't grow without end.

A battle is named after its place, told apart from earlier ones there ("The Second Battle of ..."); the wording comes from the
battle's own data through `StableChoice`, never from chance, so every machine and every reading gives the same text.

A finished year gets its title from what weighed most in it (`YearReview`).

**A campaign that is already running** begins with *what the elders told* (`EldersTales`): the game's own log still has weddings,
births, alliances and prisoners of long ago, but battles, wars and fiefs only of the last week.

## Names

`Epithets.cs` has them all, with a rank each. A lord carries one and trades it only for a greater one. At most three living lords carry
the same name at a time (Kingslayer and a player's Bane aside); a name is free again when its bearer dies or moves on.

| Rank | Names |
|---|---|
| 9 | Kingslayer (slew a ruler); the Great (25 battles won, 6 of them with 1,000 soldiers or more) |
| 8 | Bane of *player* (beat the same player three times) |
| 7 | the Conqueror (6 places stormed); the Unbroken (12 battles won, none lost; gone with the first defeat) |
| 6 | the Wall (4 sieges broken); the Lionheart (4 wins against half again as many); the Reaper (3 lords slain) |
| 5 | the Wolf / the She-Wolf (8 lords captured); the Victorious (12 battles won) |
| 4 | Ironhand (3 places stormed); the Bold (2 wins against the odds); the Red (8 villages raided); the Steadfast (2 sieges broken) |
| 3 | the Fox / the Vixen (4 escapes); the Champion (6 tournaments won) |
| 1 | the Luckless (8 battles lost, at most a quarter as many won) |

- The name goes into the game through `Hero.SetName`, as the game's own renaming does; Coop carries it to every player.
- Players' clans earn names in the book but keep their own elsewhere unless `legends.names.players` is on.
- Somebody already known by one ("... the Robber") keeps it and earns no other. Players' clans take nobody's place among the three. A player who renames a lord wins over the book.
- **Off** (`legends.names.enabled`, or the whole area): the names are given back within a day.
  **Without the mod** a lord keeps the name they carry at that moment: it is the game's own data then.

## Rivals

Grudge = 3 for each time they beat you + 1 for each time you beat them + 3 for each time they held you + 1 for each time you held them.
3 makes a rival, 6 a sworn enemy, 10 a nemesis. Only the leader of the other side counts.

- Their own party earns `legends.rivals.drill_percent` (25%) more daily troop XP (`ai.troop_xp`) per level.
- Beating one gives your clan `legends.rivals.renown` (15) renown per level.
- Their words before a battle come from how the last meeting went (`RivalWords`).

## Technical

- **Authority:** `ChronicleBehavior` listens to campaign events and writes; a fault in it stops the writing until the next
  load and never reaches the campaign. The book is saved as text under `sns_legends_v1` through `SavedTextStore`.
- **Players' games** ask for a few lines of news once a campaign day (`legends.news`), for the index (`legends.index`) when the book is
  opened or a battle starts, and for a year (`legends.year`) when its page is. Answers are cut to 24,000 characters: the lightest
  battles, names and entries stay behind.
- **Drawing:** `SnsFireworksWidget` draws `FireworkShow`'s sparks (1,000 at most) with the game's own soft circle;
  `SnsParchmentWidget` has its paper made once by `Parchment`. No picture or sound file comes with it.
- **The two passing scenes** are `PassiveLayer`s: no focus, no mouse, on real time.
- **Testing:** `tools\autotest.ps1 -Legends` opens every page, keeps a copy, celebrates and photographs; with `-Battles N` it
  photographs each battle's card.
