# Handoff: skills-ui (perk descriptions on the skill tree, both perks of a tier, party-screen control-group button)

Branch `worktree-agent-a2e8645e8dee459a8`. Details and the full playtest list: [docs/features/skills-ui.md](../features/skills-ui.md).
The user's reports:

- "In the skill tree I can't see the description of the skill choices. You should also be able to invest slightly extra
  xp to take both of the skills at a level."
- "I'm in the Party menu, and I have no idea how to assign the control groups I requested. I am not sure if it unlocks
  later in the game, I never reached 25 troops, but it should be immediately available."

What changed:

1. **Perk descriptions on the cards.** Every perk card on the skill tree shows the game's own effect texts (primary and
   secondary, with the game's "(Captain)" role and land/sea notes), readable without hovering. Cards are 560 wide and as
   tall as the skill's longest text needs; the tree scrolls and opens at level 0. The hover tooltip works now: it could
   not show before, because the game's `HintWidget` only relays its parent's hover and the card's own frame widgets
   took the hover. The settings window's rows had the same fault (a setting's help tooltip never showed); fixed the
   same way in `SnsSettings.xml`.
2. **Both perks of a tier.** Once one perk of a tier is taken, the other shows "Also take (N XP)": N = 10% (setting) of
   the XP from level 0 to the tier's level, at least 1 XP (635 XP at 25, 385,110 at 275), paid from the hero's pool
   (the perk's own skill's unspent XP first; no level drops). Player, companions, family. Co-op: a new form of the
   existing skill request tag, checked and applied by the host.
3. **"Control groups" button in the party screen.** Bottom-right corner of the campaign-map party screen (own party),
   tooltip with the hotkey, opens the existing editor. Own small Gauntlet layer, no patch. The small-battle path was
   checked in the game's code: below 20 controllable troops the game skips the order-of-battle screen, but presets
   are applied as troops spawn, so they already work with any number of troops (no code change; the texts now say so).

No Harmony patches added or changed. No new save data. Version not bumped.

## Settings

Added (regenerate SETTINGS.md, the README settings block and the workshop description with `tools/gen-docs.ps1`):

| Key | Type | Default | Range | Area |
|---|---|---|---|---|
| `skills.tree.both_perks` | toggle | on | – | Skills |
| `skills.tree.second_perk_percent` | whole number | 10 | 0–100 | Skills |
| `control_groups.party_button` | toggle | on | – | Control groups |

Renamed or removed: none. Only the help text of `control_groups.enabled` changed (its default and meaning did not, so
it keeps its key).

## DECISIONS.md (Skills table, after SK24)

| ID | Decision | Reason |
|---|---|---|
| SK25 | Perk cards on the skill tree show the game's own effect texts (primary and secondary description, with the game's role and land/sea notes, as its tooltip words them), readable without hovering; the hover tooltip stays. | The user: "In the skill tree I can't see the description of the skill choices." The game's texts follow its language, balance patches and other modules' perks. |
| SK26 | The tree scrolls inside its area instead of fitting one screen: every card of a skill is as tall as its longest text needs (estimated from the font's glyph widths in Core), the tree opens at level 0 for each skill and hero, and clicks keep the scroll position. The "Level N" marker sits on the trunk. | The descriptions of a skill's twenty-odd perks don't fit the 704-pixel tree area; cards of one height keep the tree regular. |
| SK27 | Each perk card's face, and each settings row's name, is a single hover area holding the tooltip, with buttons on top. | The game's `HintWidget` only relays its parent's hover; the old cards' frame widgets and the rows' name text took the hover, so those tooltips never showed. |
| SK28 | Once a perk of a tier is taken, the other can be bought too ("Also take"): `skills.tree.second_perk_percent` (10%) of the XP from level 0 to the tier's level, at least 1 XP; `skills.tree.both_perks` switches it off. | The user: "invest slightly extra xp to take both of the skills at a level." The price scales with the tier like the levels themselves (635 XP at 25, 385,110 at 275). |
| SK29 | The price comes out of the hero's pool without lowering any level: the perk's own skill's unspent XP first, then the skills holding the most; the perk is added with the game's `HeroDeveloper.AddPerk`, and the XP goes back if the game doesn't take it. | Levels the player bought stay; vanilla keeps both perks of a pair active, and Coop syncs the XP and the perk like any other. |
| SK30 | Second perks only for heroes whose XP is pooled (player, companions, family) and only with the pool on; the game's character screen (Classic view) keeps one perk per tier. | The pool pays for them; the game's screen is left as the game made it. |
| SK31 | In co-op a second perk is a skill request carrying the price the player saw (`[sns:skill:<hero>:+<perk>:<price>]`); the host recomputes the price from its own settings, refuses a higher one with nothing spent, and charges its own. | Reuses the tested request path; nobody pays more than the window showed. |
| SK32 | "Also take" is active only where the window may take perks and spend the pool and the pool holds the price; the host checks everything again. | Same rights as buying levels, since it spends the pool. |
| SK33 | The party screen gets a "Control groups" button (bottom right): the mod's own small Gauntlet layer, added while the party screen (own party, normal mode) is in front and removed otherwise, taking the mouse only over the button. `control_groups.party_button` switches it off. | The user didn't find the presets ("I have no idea how to assign the control groups"). A separate layer needs no patch of the game's screen and no prefab-extension library. |
| SK34 | `control_groups.party_button` is a campaign setting in the Control groups area, so in co-op the host's value applies. | It sits with the feature it belongs to; it only shows or hides a button. |
| SK35 | No change to battles with few troops: presets already apply with any number of troops (they are applied as troops spawn, also when the game skips the order-of-battle screen below 20 troops); the editor, the button's tooltip and the settings now say so. | The user thought presets unlock later ("I never reached 25 troops"); checked in the game's code, they don't. |

## PLAYTEST.md

Under **New in 1.1.x** or the matching sections (A host, B client):

**Skills**

- [ ] **S1** Both: open the skill tree (C on the map), pick a skill with perks. **Expect:** every perk card shows its
  effect texts (one line per effect, e.g. "(Captain) ..."), nothing cut off; hovering a card shows the game's tooltip.
  The tree opens at level 0 and scrolls with the mouse wheel over the cards; another skill starts at level 0 again.
- [ ] **S1** B, with a perk taken at a tier and at least the shown price in the pool: press "Also take (N XP)" on the
  other card. **Expect:** "Request sent to the host: <perk> as well (N XP). Waiting for its answer...", then "Skill
  tree: <your name> also took <perk> (N XP from the pool)." in the status line and chat; both cards "Taken"; "Skill XP
  to spend" N lower; no skill level lower. A's server log: one `[skills.pool.requests] ... took perk ... as a second
  perk ...` line. A repeats it on A's own character.
- [ ] **S2** With a companion: "Also take" works for the companion too. With too little XP the button is greyed out.
- [ ] **S1** Both: open the settings (Ctrl+F10) and hover a setting's name. **Expect:** a tooltip with its help, range
  and default.
- [ ] **S3** A sets `skills.tree.both_perks` off between sessions. **Expect:** the other card says "Other perk chosen"
  and has no button; perks already bought as second perks stay taken.

**Control groups** (replaces the first row, which expected the Ctrl+F11 chat hint)

- [ ] **S2** Both: open the party screen (P). **Expect:** a "Control groups" button in the bottom-right corner,
  covering nothing of the game's; its tooltip names Ctrl+F11 and says presets work with any number of troops. Click it:
  the preset editor opens; its first line says presets apply from the next battle, with any number of troops. Close:
  the party screen works as before (drag troops, Done, Esc). Done: the button is gone. The loot screen after a battle
  has no button.
- [ ] **S2** With fewer than 20 troops: set presets, start a battle you command. **Expect:** no order-of-battle screen,
  and the troops are in their preset groups from the start.

## COMPATIBILITY.md

**7. The skill tree and players' requests** — add:

- Where it runs: "Also take" (second perk of a tier, `skills.tree.both_perks`): single-player in the window itself; a
  co-op client sends a request, the Coop server checks and applies it (`SkillPerks.TryPickSecond`: XP from the pool
  with the game's `SetSkillXp`, the perk with `HeroDeveloper.AddPerk`). Perk card texts are local UI.
- How state reaches both players: a second perk is `[sns:skill:<hero>:+<perk>:<price>]`, the price the player saw;
  the host charges its own price (never more), and the XP and perk arrive through Coop's sync like other changes.
- Save safety: nothing new saved; second perks are ordinary perks and stay taken (and working) without the mod.
- Co-op risk: unchanged (Medium). New: if the host changed `skills.tree.second_perk_percent` since the player joined,
  a higher host price is refused with nothing spent. How a client's Classic view shows a pair with both perks taken is
  untested.

**8. Control-group presets** — add:

- Where it runs: the party screen's "Control groups" button (`control_groups.party_button`): local UI on machines with
  a player, never on the Coop server; its own Gauntlet layer, no patch.
- How state reaches both players: nothing to share; the setting is the campaign's (the host's).
- Save safety: nothing in the save.
- Co-op risk: Low. Presets work with any number of troops (also when the game skips the order-of-battle screen below
  20 troops).

**Testing status** — add a row: "skills-ui (perk texts on the cards, second perks, party-screen button): unit tests of
the price, the pool payment, the request tag and checks, the card height estimate and the settings (1177 tests pass);
not used in game yet: card layout, scrolling, tooltips, the button's place and click-through, and the co-op round trip
of a second perk."

**Known gaps** — add: the card height estimate (glyph widths of the game's Fira Sans at size 16) may fall short in
other languages or fonts; the game then shrinks that card's text to fit.

## README feature list

- **Perk descriptions on the skill tree.** Every perk card shows the game's own description of what the perk does, its
  primary and secondary effect, without hovering; hovering still shows the game's tooltip. The tree scrolls and opens
  at level 0.
- **Both perks of a tier.** Once you have taken one perk of a tier, you can buy the other one as well with skill XP
  from the hero's pool: 10% of the XP the skill needs to reach that tier (635 XP at 25), adjustable or switched off in
  the settings. Works for you, your companions and family, and in co-op.
- **Control groups button.** The party screen has a "Control groups" button in its bottom-right corner that opens the
  control-group presets. They work with any number of troops, from your next battle on.
