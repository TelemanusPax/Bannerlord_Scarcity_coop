# Bug report for the Bannerlord Coop team: large co-op battles move in steps

Ready to send (the user decides whether and where). It holds no Steam ids, names or addresses. Measurements are from
the host's Coop log of one session on 2026-12-13 and from single-player runs on the same PC on 2026-12-14
([LAG.md](../LAG.md) has the details).

---

**Title:** Battles of 800-1,300 agents: movement rate pinned at 10-20 Hz and receive queue up to 1.8 s on a 16 ms link

**Versions:** Bannerlord v1.5.7 (War Sails installed), Coop v0.1.8 (GitHub release, files checked against the release
checksums). One gameplay mod alongside (Scarcity & Steel 1.7.3); it doesn't touch Coop's battle sync or its patches,
and its own cost in battle was about 2 ms a frame at battle size 1,000 (0.8 ms in its next version).

**Setup:** two players over Steam (route reported as relayed, ping 15-18 ms). The host's PC runs the Coop server
process and the host's client: AMD Ryzen 7 3800XT (8 cores), 32 GB RAM, RTX 5060 Ti. The host's client was the
battle host. `mod-config.json`: `battleSize` 1000, `preferredBattleHosts` empty; `coop_options.json` at its defaults.

**Steps to reproduce**

1. Host a co-op campaign with `battleSize` 1000; the second player joins.
2. Both players enter the same field battle with about 900-1,300 agents (here 873 in the first battle, 1,161-1,273 in
   the second).
3. Fight for a few minutes. Watch the other player's troops, and read `Coop_client.log` on the battle host.

**What happens:** both players see heavy lag. The other player's troops, and on the second player's screen the NPCs,
move in visible steps and snap into place. From the battle host's `Coop_client.log` (990 `[MovementRate]` reports while 100 or more agents were
on the field, over 30 minutes):

| Measure | Value |
|---|---|
| Agents run by the battle host (`localAgents`) | up to 1,161 of 1,273 |
| Main-thread time spent sending movement (`senderMsPerSecond`) | median 105 ms a second, highest 193 |
| Frame rate in those reports (`fps`) | median 33, lowest 15 |
| Movement rate (`localAdaptiveHz`) | 10 Hz in 27% of the reports, 15 Hz in 47%, 20 Hz in 26%, 30 Hz in 1%; mean 15 Hz |
| `reason` | `battle-performance` in 928 of 990 reports, `battle-recovered` in 62 |
| Receive health (`[BattleDesync]`) | 35 changes to `severe`; `receiverQueueMs` up to 1,796 ms, at 17.7-30 fps |
| The link (`SteamTunnelHost`) | ping 15-18 ms; about 0.6 MB/s on the wire on average (1.0 MB/s at most) against a 4 MiB/s send rate; `pendingReliable` 0 |
| `[Fps]` 30 s windows during the fighting | host's client 34-38 fps (each window's minimum about 15); server process on the same PC 22-56 fps |

**What we expected:** troops that move smoothly on both screens, and a receive queue well under a second. The link has
spare bandwidth and low latency, so the queue builds on the receiving machine while its frames are slow.

**Why it stays this way for a whole battle:** the sender's ceiling follows the frame rate. In this session it sat at
15 Hz below 35 fps and 20 Hz below 45 fps (`performanceCeilingHz` 15/20 in 77% of the reports). In single-player the
same PC runs battle size 1,000 (about 1,350 agents with horses) at 51-58 fps at the lowest graphics, without mods or
with this one; in the co-op battle the host's client ran at a median 33 fps. So the co-op battle itself takes the
frame rate below the rungs that would allow 30-40 Hz, and the lower rate makes the receive queue grow. The sender's
own cost limits it as well: about 7 ms per update cycle at 1,100 local agents (105 ms a second at 15 Hz), so 30 Hz
would take about 21% of the main thread, past the 20% rung. Once a battle is this large, the movement rate doesn't
recover until it thins out.

**Suggestions** (from the outside, for your judgement):

- Base the ceiling on the sender's own cost (`senderMsPerSecond`) rather than the frame rate alone. A frame rate that
  is low because of the battle's size doesn't mean the sender can't afford more updates; here sending took about 10%
  of the main thread.
- When the receive queue is old, apply only the newest movement for each agent and drop updates it supersedes, so a
  slow stretch doesn't leave the other player's troops a second or more in the past.
- Spread the sending over frames (a share of the agents each frame, nearest to the other player's camera first), so
  the cost doesn't arrive in bursts.

We can provide the full logs privately on request.
