# Handoff: coop-march (CO11-CO19)

Branch `worktree-agent-a72567d1d7bbaa5d2`. Full description: [docs/features/coop.md](../features/coop.md).
Not done here (lead's files): version bump, `tools/gen-docs.ps1` (five new settings in the *Co-op* area), and the rows
below. `PartnerRightsChatPatches.cs` was not touched (the design needs no hidden chat tags).

## DECISIONS.md

| ID | Decision | Reason |
|---|---|---|
| CO11 | "Merge families" is Coop's own *join clan* (and Coop's player marriage); the mod adds no code for it. A sibling relation between the two player heroes is not built. | Parents can only be written on the server and can't be undone; Coop's clan-leave rules then refuse leaving the clan for a player related to its leader; a player's hero may have no parents; Coop never syncs removals from a hero's children. One clan already makes them one family for fiefs, money and members. |
| CO12 | "March together" (`coop.march`) runs only on the follower's co-op client and only gives the calls the follower's own clicks make for their own party: follow (`SetMoveEscortParty`), a click on a battle (`SetMoveEngageParty`), a click on the own party (`SetMoveModeHold`). No Harmony patch, no server code, no sync; `Army` and `AttachedTo` are never set. | Coop already carries a player's own orders to the server; the leader's party is never steered by anyone but its player. A real army stays the game's and Coop's (kingdom, influence, *join army*). |
| CO13 | The entry is one player line under Coop's token `coop_player_party_interaction_initial` (priority 10000, after Coop's options), shown only while Coop's first options are up (read by reflection), not hostile, not at war, picker not in an army, other party a human player's. Its consequence only records the leader locally; a short reply line leads back to Coop's options, so the conversation closes only through Coop's *I must leave now*. Missing token or state: no line, one log line. | Coop shows options only to the player who started the conversation, so the follower is the one who starts it. The conversation and its session stay Coop's. |
| CO14 | The follow order is given only when the follower's party is idle (holding or its order done) for `coop.march.resume_seconds` (1) with the campaign running; any player order pauses the march with a message and it resumes when that order is done. No order while the party is in a battle, encounter, settlement, conversation, menu, siege, mission or army. Checks every `coop.march.check_seconds` (0.5). | The player keeps full control of their own party. Counting idle time only while campaign time runs means a paused game never overrides a fresh click whose path isn't computed yet. |
| CO15 | When the leader enters a settlement the follower stops outside and follows again when the leader leaves. | The game's follow order walks into the settlement; leaving holds the party, which would follow straight back in: a loop. |
| CO16 | Battles: once per map event, when the leader fights a land field battle within `coop.march.join_distance` (3, the game's encounter-joining radius), the follower's party gets the order a click on that battle gives; the game's join menu decides. If the battle is gone before arrival the order is switched back to following at the next check. `coop.march.join_battles` turns this off. | It is the vanilla and Coop path for joining a battle (Coop's server lets an encounter with a party in a battle through as "joining"). At worst one Coop conversation opens when the battle ends at the moment of arrival: never a fight (war is checked first) and never a loop (one order per battle; following never starts an encounter). |
| CO17 | The march stops on the player's *I will go my own way now*, the leader gone (dead, captured, not a player, no party), war, the leader in an army or siege, the follower in an army, or the setting off; the follower gets on-screen messages for start, pause, resume, waiting and stop, and the leader a plain visible direct chat line on start and stop ("<name> marches with your party (Scarcity & Steel)" / "<name> goes their own way (Scarcity & Steel)"). | Both players see what happens without a new channel; the leader's game runs nothing. |
| CO18 | Nothing of the march is saved or synced; it lives on the follower's machine for the session and ends on load, game end or leaving the session. | A march is one player's intent for a session; no save keys means nothing to migrate or clean up. |
| CO19 | Audit after *join clan*: the Diplomacy war-claims panel now uses the local hero's current clan, because Coop sets `Clan.PlayerClan` only when a player joins the session. Other clan-leader assumptions are listed for their owners (skills windows use `Clan.PlayerClan`; party size gives the joined player the member share; only the clan leader sets taxes, food decrees and clan heroes' skills). | Small display fix in an area no other package edits; the rest are other packages' code or design questions. |

## PLAYTEST.md (two players, both in the session; "B" follows, "A" leads)

- [ ] **CO13** B clicks A's party (not at war, neither in an army). **Expect:** Coop's conversation; after Coop's options
  *Let's march together: I will follow your party. (Scarcity & Steel)*. A, the responder, sees no line of ours.
- [ ] **CO13** B picks it. **Expect:** reply "You will follow A's party when you leave this conversation…", Coop's options
  again with *I will go my own way now. (Scarcity & Steel)*; the conversation stays open; A's chat shows
  "B marches with your party (Scarcity & Steel)".
- [ ] **CO14** B picks *I must leave now.*, time runs. **Expect:** about a second later B follows A ("You march with A's
  party…"); A moves freely and B keeps following.
- [ ] **CO14** B clicks a point on the map. **Expect:** "March with A paused…"; after arriving, "You follow A's party again."
- [ ] **CO15** A enters a town. **Expect:** B stops outside ("…your party waits outside"), follows again when A leaves.
- [ ] **CO16** A attacks bandits with B within about 3 map units. **Expect:** "A is in battle: your party moves there…",
  then the join menu. *Help*: B fights with their own troops. *Leave*: B follows A again and is not sent to that battle again.
- [ ] **CO16** Host turns `coop.march.join_battles` off; A fights again. **Expect:** B only follows.
- [ ] **CO17** A joins an army (or besieges). **Expect:** B "March with A ended: …"; A's chat "B goes their own way (Scarcity & Steel)".
- [ ] **CO17** B talks to A again and picks *I will go my own way now.* **Expect:** "You go your own way…"; A's chat line; B stays put.
- [ ] **CO18** Host saves and reloads; both rejoin. **Expect:** no march, no line in the log about one.
- [ ] **CO19** B joins A's clan (Coop's *join clan*), then opens a town's war claims panel. **Expect:** claims coloured from
  A's (now B's) realm, not B's old clan.

## COMPATIBILITY.md

- **Co-op: march together (`coop.march`).** Runs only in the follower's game (co-op client). Gives only the follower's
  own party orders a click would give (follow, go to a battle, stop); Coop sends them to the server like any order.
  Reads Coop's player-conversation state (`PlayerPartyInteractionDialogState`) by reflection and adds three lines under
  Coop's token `coop_player_party_interaction_initial`; if Coop renames them, the lines don't show and the log says so
  once. No Harmony patch, no save data, no new sync; the leader is told through a plain Coop direct chat line.
  Risks: battle joining may open one Coop player conversation if the leader's battle ends exactly as the follower
  arrives (switch `coop.march.join_battles` off to leave battles to the player); settlements are not entered
  automatically.
- **Merging families** is Coop's *join clan* / marriage. After *join clan*, `Clan.PlayerClan` in the joined player's game
  names their old clan until they rejoin the session (Coop sets it on joining).

## README feature list

**Co-op: march together.** In a co-op session, start a conversation with the other player's party and pick *Let's march
together*: your party then follows theirs on the map whenever you have given it nothing else to do, waits outside their
towns, and moves to their nearby battles so you can join through the game's menu, commanding your own troops. Your own
orders always come first; *I will go my own way now* ends it. To merge families, use Coop's *join clan* or marriage.

## For other packages (found in the audit, not changed)

- Skills: `SkillTreeVM.cs:124`, `SkillRequestClient.cs:125`, `SkillAwardBehavior.cs:131` (and `PlayerHeroes.IsPlayerLike`'s
  client fallback) use `Clan.PlayerClan`, which stays the old clan in a joined player's game until they rejoin. Use
  `Hero.MainHero?.Clan` on players' games. After rejoining, the server's rule `SenderLeadsHeroClan`
  (`CoopChat.ControllerOfClan`) lets only the clan leader's player spend on the merged clan's companions and family.
- Party size (`PartySizeFeature.Effect`): a player who joined another player's clan gets the member share (0.6) of the
  clan-tier bonus, so their party limit drops (tier 3: about 161 instead of 255). Lead's choice: keep, or count human
  players like clan leaders.
- Army templates (`TemplateRecruiting.TemplateOf`): `clan == Clan.PlayerClan` on Coop's server is not a player's clan,
  so companion-led parties of players' clans can follow AI templates (independent of joining).
- Governance / food: only the clan's leader sets taxes and food decrees at the merged clan's fiefs (as designed).
- Recruiting rights: keyed by heroes; the joined player recruits at the clan's fiefs as owner; earlier answers stay and
  apply again only if they leave the clan. Ammunition starting crates are keyed by hero: unaffected.

## Only a two-player session can confirm

Coop's order sync for escort and engage orders given by code on a client; that the join menu (not Coop's conversation)
opens when the follower reaches the leader's battle; the timing of Coop's hold after the conversation; that the other
party's follow order is visible on the leader's game (used to hide the line for mutual following); the chat lines.
