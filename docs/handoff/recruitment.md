# Handoff: recruitment (refill window, own-fief price, recruiting premium)

Branch `worktree-agent-a1f3f8af53e31a518`. Decision IDs RE31–RE40. Details, tables and the full checklist are in
[docs/features/recruitment-economy.md](../features/recruitment-economy.md).

User requests covered:

- 1.1 and Imp: recruits replenish "extremely slowly … minimum 1 year up to 1/2 years" → the refill window.
- 1.6: own-fief recruiting "heavily reduced and may even be free based on the government policies / laws" → the
  own-fief price.
- 1.7: lords and players recruiting in fiefs they don't own pay "an additional premium" → the recruiting premium.

## Settings

The lead must run `tools/gen-docs.ps1` (docs/SETTINGS.md, the README settings block, workshop/description.bbcode).

| Key | Type | Default | Range | Status |
|---|---|---|---|---|
| `recruit.slow_refill.min_days` | Int | 84 | 1 to 1000 | new |
| `recruit.slow_refill.max_days` | Int | 126 | 1 to 1000 (below `min_days` counts as `min_days`) | new |
| `recruit.slow_refill.days_per_slot` | Float | 84 | 1 to 400 | **removed** (a saved or ini line is ignored with the usual "unknown setting" warning) |
| `recruit.rights.premium_percent` | Float | 50 | 0 to 500 | new |
| `recruit.own_fief.enabled` | Bool | true | | new |
| `recruit.own_fief.price_percent` | Float | 25 | 0 to 100 | new |
| `recruit.own_fief.free_by_policy` | Bool | true | | new |

No key was renamed. Labels and help texts changed, keys and defaults unchanged: `recruit.slow_refill.enabled`
(help), `recruit.rights.free_relation` (label "Relation for rights without a fee", help), `recruit.rights.paid_relation`,
`recruit.rights.fee_percent` and `recruit.rights.ai_respects` (help). Catalogue order: `premium_percent` follows
`fee_percent`; the three `own_fief` settings follow `ai_respects`.

## DECISIONS.md rows

| ID | Decision | Reason |
|---|---|---|
| RE31 | An empty recruit slot refills on a random day between one year and a year and a half after it was emptied (84 to 126 days, `recruit.slow_refill.min_days` / `max_days`), never sooner. Replaces the daily chance of `days_per_slot`, which is removed. | The user: "minimum 1 year up to 1/2 years". A daily chance can refill a slot the next day and has a long tail; a window bounds both ends. |
| RE32 | Each notable has a list of due days on the host. Before the game's daily recruit update the list is matched to the empty slots (a newly empty slot gets a due day; with fewer empty slots the earliest due days go), and only the slots that are due may fill that day. | The game reorders a notable's recruits after each fill, so per-slot timers would follow the wrong slot. The game's own fill code still writes the slots, so Coop's recruit sync needs nothing new. |
| RE33 | The game's own refill modifiers stretch or shrink the window in proportion (the campaign's recruitment-rate option, −90%: ten times longer). | Keeps those options meaningful, as with the old setting. |
| RE34 | The due days are saved as one string under a new key, `sns_refill_due_v1`. Missing or unreadable data starts a full window, with a log warning. Old saves and new campaigns start every empty slot's window on the first day; a new campaign's first recruits are the game's. Turning the feature off clears the lists. | A save still loads without the mod, and nothing refills sooner than a year after the update. |
| RE35 | In single-player, hovering an empty recruit slot says roughly when its recruit arrives. Co-op players see the game's hint. | The due days live only on the host; sending them to clients would need new network messages for a hint. |
| RE36 | In one's own fief (a village counts as its town's or castle's owner's), recruits cost 25% of the price, at least 1 gold, and nothing while the owner's kingdom has Serfdom or Noble Retinues (`recruit.own_fief.*`). Clans without a kingdom pay 25%. Players and AI lords alike. | The user: "heavily reduced and may even be free based on the government policies / laws". |
| RE37 | The mod adds no laws: the game's Serfdom and Noble Retinues policies stand in for "policies / laws". | Both are about lords raising troops from their tenants. New policies would need save data, texts and AI voting. |
| RE38 | Wherever another lord grants recruiting rights (by relation, by the other player's answer or the partner policy, or for a fee), recruits cost 50% more (`recruit.rights.premium_percent`), paid to that lord; in the fee band the fee comes on top (250% in all). Lordless settlements, one's own fiefs and refusals have no premium. | The user: lords and players recruiting in fiefs they don't own pay "an additional premium". It is passed on to the lord through the fee's existing routes, so it needs no new patches. |
| RE39 | The premium follows `recruit.rights.enabled` and, for AI lords, `ai_respects`. The own-fief price has its own toggle and works with the rights off. Neither applies to upgrade costs, ransom values, garrison auto-recruitment or tavern mercenaries. | The premium is part of the rights' terms. The game uses recruit prices as a yardstick in those places, and mercenaries have their own price. |
| RE40 | Texts now call granted rights "granted" or "without a fee" instead of "free". The key `recruit.rights.free_relation` keeps its name. A recruit's price is always whole gold. | No granted recruit is free any more. The key keeps its meaning, so RE30 needs no rename. Whole gold means the lord gets exactly what the buyer paid on top. |

## PLAYTEST.md

Rows to change in "Recruitment and recruiting rights":

- "Relation from −10 to 9 … recruit prices doubled; the price tooltip has a "Recruiting rights fee" line" → "**Expect:**
  recruit prices 2.5 times the usual (the fee plus the 50% premium). Buy one: your gold drops by the price shown, once,
  and the lord's rises by 1.5 times the usual price." (The game's recruit price has no tooltip breakdown in v1.5.7: it
  builds the price without descriptions, so that line was never visible.)
- "Relation 10 or more, or your own fief. **Expect:** normal prices." → two rows:
  - "**S2** Relation 10 or more with a town's lord. **Expect:** prices 1.5 times the usual; the lord gets the extra."
  - "**S2** Your own town or a village of your own town or castle. **Expect:** a quarter of the usual price; nothing
    at all while your kingdom has Serfdom or Noble Retinues. Host and client show the same price, and the gold taken
    matches it."
- The refusal text: "…he sells recruiting rights from -10 and grants them free from 10." → "…and grants them without a
  fee from 10."
- The refill row → "**S3** Empty one notable's open slots and note the day. Look again after 83 days, then until
  day 126. **Expect:** nothing refills before day 84; between days 84 and 126 the slots refill on scattered days, and
  by day 126 they are all full again. Both players see the same slots. (Single-player: hovering an empty slot says
  'a new recruit should appear here in about N days', counting down.)"

Rows to change in "Recruiting rights between the two players (S3)":

- "A: *Grant rights at X* … at the normal price" → "at 1.5 times the usual price (A receives the extra)".
- "… *Grant rights at all my fiefs* … **Expect:** free at every fief of A's except that village" → "granted at every
  fief …".
- "B buys recruits in X. **Expect:** B pays the doubled price once, and A's gold rises by the fee." → "B pays 2.5 times
  the usual price once (as shown); A's gold rises by the fee and premium, 1.5 times the usual price."
- B's *Ask A* tooltip now includes the cost, for example "(now: granted; recruits cost 150% of the price (the 50%
  premium goes to the lord))".

New rows (the next version's "New in" section; co-op first):

- [ ] **S2** Co-op: B recruits in B's own fief (a village counts if B owns its town or castle). **Expect:** a quarter
  of the usual price on both screens, the gold taken matches; with Serfdom or Noble Retinues in B's kingdom, 0 and
  the recruits still join.
- [ ] **S3** Co-op: B empties a notable's open slots and both play on. **Expect:** no refill before day 84; the slots
  refill between days 84 and 126 on both machines at once. A's `sns.status` counts the timed slots; B's says "timed
  by the host". B's hint on an empty slot is the game's own.
- [ ] **S2** Either: check a troop's upgrade cost and a captured lord's ransom value in your own fief, then in a town
  where you pay the fee. **Expect:** the same values in both places. Tavern mercenaries in your own town cost their
  tavern price.
- [ ] **S1** Load a 1.1.1 save that still has `recruit.slow_refill.days_per_slot` in settings.ini. **Expect:** one
  "unknown setting … ignored" warning in the log; empty slots refill 84 to 126 days after loading, none sooner.

## COMPATIBILITY.md

Summary table:

- "1 Slow volunteer refill" → `recruit.slow_refill.*` | authority (daily-update prefix and the volunteer model's answer);
  single-player hint local | Coop's volunteer sync (the refills are the game's own slot writes) | `sns_refill_due_v1` | Low.
- "1 Recruiting rights, fee, clan tier" → "1 Recruiting rights, premium, fee, clan tier" | every machine; UI local; AI
  and payments to lords on authority | same rule; gold via Coop | – | Medium.
- New row: "1 Cheaper recruits in your own fiefs" | `recruit.own_fief.*` | every machine (price) | same rule
  (ownership, clan, kingdom policies; Coop syncs policy changes) | – | Low.

Settings section: add that the next version removed `recruit.slow_refill.days_per_slot` in favour of `min_days` and
`max_days` (a saved or ini line is ignored with a warning).

Replace "Slow volunteer refill":

- **Where it runs:** authority. A prefix (after the 30-slot prefix) and a finalizer on the game's daily recruit
  update keep each notable's due days and allow today's fills; the volunteer model (every machine, but only the
  authority's daily update asks it about empty slots) answers 1 for a due slot and 0 for any other empty slot. Filled
  slots keep the game's chance. The single-player hover hint is local UI.
- **How state reaches both players:** the refills are the game's own writes to the slots on the server, which Coop
  syncs. The due days are never sent (clients don't need them).
- **Save safety:** key `sns_refill_due_v1`, format `v1;notable|day,day;…` (StringIds, whole campaign days; dead
  notables left out). An unknown format or unreadable entries are skipped with a warning and get a full window. A save
  loads without the mod; the game's own daily refill then resumes.
- **Co-op risk: Low.** Another mod that replaces the daily update, or a VolunteerModel added after ours, can change
  the timing; the lists heal (unused due days are put back, extra fills trim the list). If the prefix can't be applied
  (another game version), the old daily-chance refill applies and the log and `sns.status` say so.

"Recruiting rights, the rights fee and the clan-tier gate":

- Rename to "Recruiting rights, premium and fee, and the clan-tier gate".
- Where it runs: the premium joins the fee everywhere (same price decorator; paid to the lord by the same three
  routes).
- Co-op risk: unchanged, with "the fee" read as "the premium and the fee". Add: "Coop prices a purchase before it
  empties any slot, with the same decorator, so the client's shown price is the price charged."

New section "Cheaper recruits in your own fiefs (`recruit.own_fief.*`)":

- **Where it runs:** every machine (the same PartyWageModel decorator as the premium; deterministic).
- **How state reaches both players:** computed from the settlement's owner, the buyer's clan and the owner kingdom's
  policies, which Coop syncs; purchases go through Coop as before.
- **Save safety:** nothing saved.
- **Co-op risk: Low.** A policy change reaches a client a moment later; the server's price is the one charged.
  Upgrade costs, ransom values, garrison auto-recruitment and tavern hires are unaffected.

## README feature list (section "1. Recruitment scarcity")

Replace the first bullet:

- **Five times the recruits, refilling over a year or more** (`recruit.slots.*`, `recruit.slow_refill.*`): every
  notable offers 30 recruits instead of 6, in a bigger recruitment screen. An empty slot refills on a random day
  between one year and a year and a half after it was emptied (84 to 126 days), never sooner; in single-player,
  hovering an empty slot says roughly when. Relation and perks open the slots five at a time, where the game opens
  them one by one. AI lords can take up to five recruits from a notable at each visit.

Replace the rights bullet:

- **Recruiting rights** (`recruit.rights.*`): recruiting in someone else's town or village needs its lord's goodwill,
  and costs more. Relation 10 or more: granted, with a 50% premium for the lord (`recruit.rights.premium_percent`).
  From −10 to 9: you also pay a fee of 100% of the price (250% in all). Below −10, or at war: refused. Players need
  clan tier 2 to recruit from towns and villages at all (`recruit.rights.player_min_tier`; set it to 0 to recruit from
  the start). *Recruit troops* says why when it is refused, and hovering a locked recruit gives the reason. AI lords
  follow the same rules and pay the same.

New bullet after it:

- **Cheap recruits at home** (`recruit.own_fief.*`): in your clan's own towns and villages, recruits cost a quarter
  of the price, and nothing at all while your kingdom has the Serfdom or Noble Retinues policy. The same goes for AI
  lords.

In the co-op bullet, add at the end: "Rights they grant still pay them the premium."

## Notes for the lead

- Not done here, as briefed: the version bump (Directory.Build.props and SubModule.xml), `tools/gen-docs.ps1`, and
  rebuilding the setup exe that carries the update.
- PLAYTEST.md line 282 quotes the old refusal text ("grants them free from"); the game now says "grants them without
  a fee from".
- The 1.1.0 PLAYTEST row about the refill ("a third of the 30 after 30 days…") no longer applies.
- In the IL the game's daily recruit ordering leaves empty slots where they are (it only reorders the filled ones),
  rather than moving them right as the brief said; the list design doesn't depend on it.
- The tooltip lines "Own fief (Scarcity & Steel)", "Recruiting premium (Scarcity & Steel)" and "Recruiting rights fee"
  exist in the price's ExplainedNumber, but v1.5.7 never displays a recruit price breakdown.
