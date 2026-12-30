# The Ashen Host (1.15.0)

Settings area "The Ashen Host" (`ashen.*`), and `ui.hotkey_war_table`, `ui.ashen_fire`, `ui.horn_key` under Interface. Code:
`Features/Ashen/`, `Core/Ashen/`. Decisions AH1-AH19. Calradia only: in Middle-earth all of it gives way (AH14).

## What players see

| What | When | How |
|---|---|---|
| **The signs** | From `ashen.first_sign_days` (2) after the campaign is first opened with this version, one every `ashen.sign_days` (3) | Three cards over the map with drifting embers; a line for each in the Chronicle |
| **The landing** | After the third sign | A town at the edge of the land falls in a night. The camera goes there; it burns on the map from then on, and so does every place the Host takes |
| **The War Table** | Ctrl+F6 on the campaign map | The campaign's own map as a painted sheet, with the Host's places and its warlord glowing on it; its strength, its lords, the relics and who has them, the news. Buttons: *Light the beacons*, *Let them come now*, *Give* |
| **The warlord** | In battle | A health bar, words of his own, a ring of fire each time he loses a third of his health; he fights on foot in the first line. His captains are lesser versions of him |
| **Fire** | Battles with the Host | Pyres and red haze over the field, burning weapons, burning arrows, men who catch fire |
| **The relics** | From the warlord and each captain a player beats | Seven, each does something the player can see or feel; they can be given to family, companions and other players |
| **The beacons** | While the Host is ashore, every `ashen.beacons.again_days` (21) | Fires on the castles around the player, and the nearest lords ride to him for `ashen.beacons.days` (10) |

## The story's clock

`AshenPlan.Next` decides once a day from the saved state, the day and what the map says:

1. **Quiet**, then three **signs**.
2. **The landing.** An AI clan's town far from the middle of the land, with a port if there is one, not besieged, with no player in
   or near it. The Host has 1.15 times the soldiers an average realm has in the field (1,200 to 6,000; `ashen.strength_percent`).
   The garrison is gone, the town is theirs, as when a town rebels in the game.
3. **War** with every realm and every player's clan. It never makes peace (`IsAtConstantWar`). `ashen.landings` (3) landings in all,
   `ashen.landing_days` (21) apart, each with 40% of its share; they stop when it holds no town. Its lords' parties mend in its own
   places, an eighth of what is missing a day. Realms that lost a place to it make peace with each other (`ashen.truce`), except
   those a player rules.
4. **Broken** when a player's side beats the warlord in battle, when lords of the AI have beaten him three times, or when it has no
   place left and fewer than 8% of its soldiers. Its places go back to the clans that held them, else to the nearest realm's ruler.
   Its lords and its realm are gone, and every player sees fireworks over the map.
5. After `ashen.return_years` (3; 0 = never) the signs begin again, with another warlord, other captains and other relics.

*Let them come now* on the War Table skips to the landing, on the next day.

## The warlords

| Host | Warlord | Relic |
|---|---|---|
| 1st | Odrak the Ash King | Cinderbrand |
| 2nd | Yselka Widow of Embers | Heart of the Pyre |
| 3rd | Hrothmar Kiln-Born | Mantle of Smoke |
| 4th | Sarvane of the Last Pyre | The Horn of Ash |

`ashen.warlord.health` (8) times a hero's health, `ashen.warlord.damage` (1.5) times the damage, 15% more after each turn. Captains
have about a third of the extra health and half of the extra damage. The health is a hero's own (it is written back to the
campaign), so in truth the warlord takes an eighth of each blow. Nothing knocks him down.

A player who beats the warlord gets 50,000 denars, 150 renown and 10 relation with every AI ruler; a captain brings 12,000 and 40.
Several players share the money.

## The relics

| Relic | What it does |
|---|---|
| Cinderbrand | Your melee weapon burns: 25% more damage, and those it strikes go on burning |
| Heart of the Pyre | Once per battle a blow that would fell you leaves you standing in a ring of fire, with half your health |
| Mantle of Smoke | Arrows, bolts and javelins do 40% less damage to you |
| The Horn of Ash | `ui.horn_key` (I) in battle: your soldiers within 45 m take heart and strike 25% harder for 20 s, the enemy's courage breaks. Again after two minutes |
| Emberstride | Your horse is 15% faster in battle |
| The Black Standard | Your soldiers begin with higher morale and don't run while you stand |
| The Hollow Eye | Your party sees 35% further on the map; the War Table shows every lord of the Host |

A relic is a line in the saved story, not an item: it is never lost with a baggage train, sold by mistake or left in a save the mod
is removed from. A lord who beat a captain first carries the relic until a player beats him. A bearer's death passes it to the head
of the clan.

## In battle

- Someone set alight takes 4 damage a second for 5 seconds (`ashen.fire.burning`). `ashen.fire.weapons_percent` (15) of the Host's
  footmen carry burning weapons, `ashen.fire.arrows_percent` (25) of its arrows burn.
- The ring of fire reaches 7.5 m: 28 damage in the middle, half at the edge, and it knocks down.
- `ui.ashen_fire` (Off, Some, All) is each player's own and only changes what is drawn: damage is the same for everybody. At *All* at
  most 48 burning weapons, 24 burning men, 60 arrows, 14 pyres and 6 lights.

## Co-op

- The authority runs the story and makes the Host out of the game's own clans, lords, realm and parties, which Coop carries.
- A player's game asks for the story (`ashen.state`) once a campaign day, when a battle begins and when the War Table is opened.
- The damage rules are part of the game's damage model: who strikes computes them. Who controls a fighter burns him. So each blow and
  flame counts once.
- In a battle of two players each champion's health and a horn's call go over the same channel (`ashen.fight`), every two seconds at most.
- The buttons are wishes sent to the authority (`ashen.beacon`, `ashen.give`, `ashen.now`).

## Save

One text entry, `sns_ashen_v1`. The realm, its clans and lords are ordinary ones of the game: a save made while the Host is ashore opens
without the mod too, and then has one more realm in it that is at war with everybody.

**Off** (`ashen.enabled`): no signs and no landings. A Host that is ashore stays and can be beaten, but gets no more ships and may make
peace.
