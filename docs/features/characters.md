# Characters: names, looks, and soldiers who become companions (1.11.0)

Settings area "Characters" (`characters.*`). Code: `Features/Characters`, `Features/Promotion`, `Core/Characters`.
Decisions CH1-CH3 and PR1-PR6.

## Names and looks

| Step | Where | What |
|---|---|---|
| Panel beside the Members page | player's game | `ClanMemberPanel` puts *Rename*, *Edit appearance* and (`characters.age`) *Change age* beside the member the Clan screen shows, and makes the name itself a button with the clan name's pen icon. |
| Editing | player's game | `SnsAppearanceScreen` shows the game's own face editor (`BodyGeneratorView`) in a screen of its own; the character creation is never entered. |
| Request | SnsNet `characters.name`, `characters.look`, `characters.age` | Key: the hero's id. `CharacterLook` writes the eight parts of the face code, weight, build and gender. |
| Check and change | authority (`CharacterEdits`) | Own clan, alive, not another player's own character, grown (looks, age). Names: one line, no control characters, at most 50 letters (`CharacterName`). |
| Reaching both players | Coop's own sync of the hero | `FaceWatch` draws a party's figure on the map again when its leader's face changes. |

Nothing is saved beyond the hero itself, so names and looks stay when the mod is removed.

## Exceptional soldiers

1. `VeteranCountLogic` (every player's own game) counts the enemies each soldier of the player's own party kills or knocks
   out in a campaign battle, on foot or by their horse.
2. When the mission ends, `VeteranRules.Eligible` keeps those with enough kills and tier who aren't dead.
3. `PromotionQueue` waits until the map has been in front for 1.5 s with no battle, encounter, pop-up or window, then opens
   `SnsPromotion` once.
4. *Promote* sends `characters.promote`. The authority checks the troop, the kills it is told, the tier and the companion
   limit, makes the hero (`HeroCreator.CreateSpecialHero` from the troop, age 24-38, occupation Wanderer like every
   companion), gives the skills and attributes, takes one such troop out of the party and adds the companion.

The authority can't count a player's kills itself, so it believes the number that player's game sends; the two of you play
together, and the check on troop, tier and limit is the host's.

## Edge cases

| Case | What happens |
|---|---|
| Several eligible soldiers | All listed, best first; up to `characters.promotion_per_battle`. |
| Wounded | Can be promoted, joins wounded. |
| Killed | Not offered. |
| Companion limit reached | The window says so; nobody can be promoted unless `characters.promotion_over_limit` is on. |
| Garrison, allies, a clan member's party | Not counted. |
| Lost battle, player captured | Not asked. |
| Auto-resolved battle | Nobody is counted. |
| Troop upgraded or dismissed before the window opens | No longer offered. |
