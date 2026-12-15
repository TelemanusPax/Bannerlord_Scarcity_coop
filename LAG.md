# Battle lag at 800-1000 soldiers (1.7.4, with Coop v0.1.9 since 1.8.0)

The brief: co-op battles turn into a slideshow; find the cause, make them smooth at 800-1000 soldiers, measure before
changing anything. Decisions: DECISIONS PF1-PF4 and RT6. The ready-to-send report for the Coop team:
[docs/coop-battle-lag-report.md](docs/coop-battle-lag-report.md).

## The cause

**Most of it comes from co-op itself, in battles of this size; the mod's own part was small** (2.2 ms of a 30 ms
frame). In the user's words, both players "experienced intense lag" in the session of 2026-12-13 (mod 1.7.3, battle
size 1000, the user's PC as battle host). Its logs show two things:

1. **Coop's movement updates fell behind.** Coop v0.1.8 runs a copy of the battle on each player's machine and sends each
   machine's soldiers' movement to the other. The battle host, the first player ready, runs every NPC soldier as well
   as its own: in that session up to 1,161 of 1,273 agents. Coop then:
   - spent a median 105 ms of every second (up to 193 ms) of the host's main thread sending their movement;
   - cut the movement rate from its designed 40 updates a second to 15 on average (10 in a quarter of the reports),
     because its sender ceiling follows the frame rate: below 35 fps it allows 15 Hz, below 45 fps 20 Hz, and 40 Hz
     only from 55-58 fps;
   - let the other player's movement queue up on the host, for up to 1.4 s (34 "severe" warnings with soldiers on the
     field; in the larger battle the queue stayed "severe" for 427 s in all, 180 s at the longest), although the
     connection had 16 ms ping and used about 0.6 MB/s of a 4 MiB/s budget: the queue builds while frames are slow.

   The likely picture on each screen: the other machine's troops get 10-20 updates a second, and while the queue is
   full they arrive a second or more late and then catch up. On the second player's screen that is nearly the whole
   battle (the host runs the NPCs), which would explain why both players saw it, whichever PC is faster. (How the other
   machine's soldiers moved on screen was not measured in that session; for the next one see *The session on 1.7.4*.)
   The movement goes directly between the two players' games, through
   a Steam tunnel the battle host opens when the battle starts (relayed by Steam, 15-17 ms ping, up to about 950 KB/s
   out of the host); the Coop server process is not on that path. It handled the campaign's updates during the battles
   (about 10-14 KB/s: scoreboard, experience, rosters) and ran at 22-56 fps on the same PC.
2. **A lower frame rate in co-op, which feeds item 1.** The host ran at a median 33 fps (34-38 in the 30 s windows of
   the fighting, 15 at worst). In single-player the same PC runs 1,000 soldiers at 51-58 fps from the general's place
   behind the army at the lowest graphics (the table below). At the user's own graphics that would be 45-50 fps, by
   estimate (the one run made at them measured 10-20% less, with another camera position), so co-op cost the host very
   roughly a third of its frame rate.
   What co-op adds: Coop's sending (about 10% of the main thread), its receiving and applying of the other machine's
   movement, the Coop server process on the same PC, and in 1.7.3 the mod's 2.2 ms a frame. The lower the frame rate,
   the lower Coop's movement rate.

At these sizes the game's own battle simulation (the mission tick) takes 11-15 ms of each frame on the main thread,
the largest single part. The mod's part was real but small: 2.2 ms a frame at 1000 soldiers in 1.7.3, 0.8 ms in 1.7.4
(without the built-in RTS code, whose own time has not been measured).
The rest is inside Coop's code, which this mod may not change without the user's go-ahead, so the options below are
settings and workarounds, plus the bug report.

## How it was measured

- Each battle writes a `[perf]` line to the mod's log (`general.perf_log`, on): frame times (median, 95%, 99%, worst),
  the share of frames slower than 30 and 10 fps, soldiers and horses, and the game's own mission tick on the main thread.
  `general.perf_profile` adds the mod's own time a frame, by area and method.
- `tools\autotest.ps1 -Perf -BattleSizes 800,1000` fights measured battles in a fresh campaign: the same scene each time
  (`battle_terrain_biome_092`), the player's army against looters, both grown to fill the battle size, 60 s of fighting
  at normal speed from the first casualty, then a retreat. The graphics are at their lowest in a 1280x720 window, so
  the numbers compare runs with each other; one run was made at the user's own graphics (2560x1440, with their
  approval).
- The camera follows the player's character, played by the AI. With the RTS on, the character first rejoined its own
  formation after deployment (the RTS's "formation at deployment" rule; cavalry 97 instead of 96), and those runs
  measured 25-60% faster than the others. **The likely reason is the view**, a camera that rides with the cavalry
  instead of standing with the general; that was not tested on its own, and it is not a gain to expect in play. Measured
  runs now keep the character with the general in every setup. The views are closer but still not the same (190-280
  soldiers within 30 m of the camera with the RTS on, near none without), so the `[perf]` line records the view
  (soldiers near the camera, the share of time in the RTS free camera). Single battles of the same setup usually differ
  by up to 15%, and in two cases by 40-60% (the table), so small differences between setups mean little.
- *Vanilla* runs start the mod with none of its features: the game on its own, with the same harness and measurement.
  *Coop loaded* runs have Coop's assemblies and start-up patches loaded but no session (Coop applies its battle
  patches only in a session), so they show Coop's idle cost, not its replication. A real session needs two players.
- Runs were made with nothing else running. An earlier set measured alongside a compile varied by up to 25 fps on the
  same scene, so it was discarded and repeated.

## Measurements

All at 800 and 1000 soldiers on the development PC (Ryzen 7 3800XT, RTX 5060 Ti), the fighting only. "Tick" is the
game's mission tick on the main thread; "99%" means 99% of frames were faster than that.

| Setup (lowest graphics unless noted) | 800 soldiers | 1000 soldiers | Battles |
|---|---|---|---|
| The game alone | 56-64 fps; tick 11-12 ms; 99% 28-37 ms | 54-57 fps; tick 13 ms; 99% 31-32 ms (one battle 88 fps, not explained by the log) | 6 |
| Mod 1.7.4, RTS off | 62-65 fps; tick 11-12 ms; 99% 24-25 ms | 51-58 fps; tick 13-15 ms; 99% 33-36 ms | 4 |
| Mod 1.7.4, RTS on (the default), character with the general | 67 fps; tick 12 ms; 99% 27 ms | 70 fps; tick 12 ms; 99% 24 ms | 2 |
| Coop loaded without a session, the game alone | 73 fps | 41 fps | 2 |
| *Flawed view:* mod with RTS, character with its cavalry | 78-109 fps | 82-92 fps | 6 |
| *Flawed view:* the same with Coop loaded | 82 fps | 74 fps | 2 |
| *Flawed view:* the same at the user's graphics (2560x1440) | 82-90 fps; 99% 21-25 ms | 68-72 fps; 99% 31-32 ms | 4 |
| Co-op session of 2026-12-13 (1.7.3, user's graphics, user's PC battle host) | | median 33 fps, 15 at worst | 2 |
| Co-op session of 2026-12-14 (1.7.4, user's graphics, the other PC battle host) | | 35-37 fps; tick 18-21 ms; 99% 45-48 ms | 2 |

- **Single-player with the mod is level with the game alone**, within the spread of single battles, with the RTS
  on or off. In the RTS runs the camera was among 190-280 soldiers and in the others near none, so that comparison is
  rough; it doesn't favour the game alone. Without Coop loaded, at most 2.3% of the frames in a measured battle were
  slower than 30 fps.
- **The mod's own work** (the profile, `general.perf_profile`): 1.7.3 took 2.19 ms a frame at 1000 soldiers (0.84 at
  600, 0.50 at 300). 1.7.4 takes 0.82 ms at 1000 and 0.67 at 800, about 5% of a frame at 60 fps: cavalry 0.53 (its
  speed postfix 0.23, its update 0.21, horse crash 0.08), tactics 0.18 (spears first 0.08, veteran cohesion 0.04,
  troop readiness 0.03), everything else 0.04 or less. Those profiles don't include the RTS code; the profiler now
  times it too (areas RtsCamera, RtsCommand, RtsLibrary, RtsAgent), but that run was stopped for the user's playtest.
- **Coop loaded without a session: not settled.** There is one battle of each kind. The game alone ran at 73 fps with
  800 soldiers and at 41 fps with 1000 (tick 17.9 ms, 9.5% of frames slower than 30 fps), which is below every battle of
  the game alone without Coop (54-88 fps). With the mod it was 82 and 74 fps, against 78-109 and 82-92 without Coop.
  That can be a cost of Coop's start-up patches or two slow battles; repeats would tell. Coop's battle sync only runs
  in a session, which needs two players.
- **800 against 1000:** without the RTS, 800 ran about 10-15% faster; with it on, the single battles came out level (67
  and 70 fps).

## What changed in 1.7.4

- **Veteran cohesion** (PF2): every soldier's position is read once per check, by formation, instead of a 20 m search
  per veteran. 0.90 → 0.08 ms a frame at 1000 soldiers.
- **Cavalry** (PF3): the charge cycle's threat check reads the riders once per update (`ThreatCount`); the horse-crash
  check looks at galloping horses 20 times a second instead of every frame and finds the horses once a second; spears
  first checks distance before the (engine) team check. Horse crash 0.34 → 0.13 ms, the cavalry update 0.32 → 0.23 ms.
- **No per-frame garbage, no error floods** (PF4).
- **The RTS camera stays cheap** (RT6): the Command System's per-agent AI callback is only turned on for soldiers whose
  formation gets a volley or defensive-hold order; the clickable order menu, which makes every screen load from XML, is
  off by default. With the RTS on, the two measured battles were not slower (the table; the views differed).
- **The measurement itself** (PF1): the `[perf]` line with the view, the profile (with the RTS code) and the autotest's
  measured battles, which now place the player's character the same way in every setup.

Nothing was switched off and no rule changed: every feature costs less for the same result.

## The session on 1.7.4 (2026-12-14)

The user's PC, at the user's graphics (2560x1440), two co-op battles at 1000 soldiers (with horses up to 1,284 agents in
the field, 1,002 in the siege). This time the other PC was the battle host in both, so the user's PC ran only its own
party (at most 481 agents).

| | Average fps | Median / 99% / worst frame | Slower than 30 fps | Mission tick | Soldiers (average / most) |
|---|---|---|---|---|---|
| Field battle, 659 s of fighting | 36.6 | 27.0 / 48.0 / 121 ms | 21.1% | 18.3 ms | 744 / 1000 |
| Siege of a castle, 200 s of fighting | 35.2 | 28.0 / 44.5 / 115 ms | 11.6% | 20.9 ms | 863 / 1000 |

- No frame was slower than 10 fps.
- **On this screen the other machine's soldiers moved on every frame** (the time between two changes of a soldier's
  position was 27-28 ms, the frame time), although Coop sent 15 updates a second: it smooths the movement in between.
  So with a short queue the lower update rate alone doesn't make troops move in steps.
- The receive queue was short: a median of 31-32 ms and 0.44 s at most, "severe" for 31 s in all in the field battle and
  3 s in the siege. So what was left on this PC was the frame rate.
- **Against the large battle of 2026-12-13** (1,273 agents, 1.7.3, this PC the battle host), by Coop's own reports: a
  median of 37 fps instead of 29, 21 at worst instead of 15, and 45 ms a second spent on sending instead of 111. Several
  things changed at once (this PC no longer ran the NPCs, the mod got cheaper, it was another battle), so their shares
  can't be told apart.
- The game's own mission tick is longer than in the single-player tests (18-21 ms against 13-15 ms at the lowest
  graphics). What it spends that time on in co-op is not known.
- Missing: the same lines from the other PC, which was the battle host, and how it felt to each player.

## Coop v0.1.9 (2026-12-15, mod 1.8.0)

Read in its source and its list of changes; **what it gains with two PCs is not measured**.

- **Less movement data per soldier**: positions are packed without loss, by an estimate from the source about 49 bytes
  instead of 65 for a man on foot before compression, so a third more soldiers fit into each packet.
- **Less work to send and receive it**: what a soldier is doing is read once instead of twice, and the soldiers of the
  other machine are no longer all looked through every frame.
- **Battle traffic relayed by the server has a channel of its own**, so it no longer waits behind the campaign's.
- **Not changed**, so items 1 to 3 below still hold: the movement rate still follows the sender's frame rate (15 Hz below
  35 fps), updates are still applied one by one on the main thread, and a burst of sending isn't spread over frames.

The automated co-op player fought the same kind of battle on both versions (750 of its men against 256, lowest
graphics, fast-forward): 63 fps on v0.1.8, 60 and 58 on v0.1.9, each over only three to four measured seconds of fighting.
That is too short to compare, and with one player nothing goes to another PC, so it says nothing about the lag.

To measure it: one battle of 800-1000 with both of you, then both PCs' `ScarcityAndSteel_client.log` (`[perf]`) and
Coop's own movement reports in its log, against the sessions above.

## What is left

- **Coop's replication** (above). Options without touching Coop's files, best first:
  1. **Keep the faster PC as the battle host.** It runs every NPC soldier, so it has the most movement to send.
     Today the first player ready hosts; Coop's `preferredBattleHosts` in
     `Documents\Mount and Blade II Bannerlord\CoopData\mod-config.json` fixes the order (a list of Coop's player ids,
     which in your logs look like Steam ids; fill in your own, highest priority first). Your PC was the host in the
     first session and the other one in the second, which went better on yours. Whether it is the better choice for
     both of you depends on the second PC, whose logs are still missing.
  2. **Give the battle host's game more headroom.** Coop's movement rate follows its frame rate (15 Hz below 35 fps,
     20 Hz below 45). At 1000 soldiers the CPU's main thread is the limit, and the user's graphics are already near
     their lowest (shaders, shadows, particles and terrain at the minimum, corpses and ragdolls near the minimum) at
     2560x1440, so graphics settings have little left to give. The battle host's processor matters most: a newer one
     with faster single cores raises the frame rate at 1000 soldiers more than anything else. Within the 800-1000
     range you prefer, 800 gives the frame rate more room than 1000 (see the table); that stays your choice.
  3. **The Coop server process on the host's PC** ran at 22-56 fps during the battles and competes for the same CPU
     and graphics card, while battle movement doesn't pass through it. Setting its priority to *Below normal* in Task
     Manager (Details tab, the `Bannerlord.exe` that is the server) during a battle may give the battle host's game
     some of that time back without delaying the troops. Untested: try it in one battle and compare the `[perf]` lines.
     If it helps, the mod could do it by itself in the server process for the length of each battle (not built).
  4. Coop's own log sink to its Seq server can be switched off with the environment variable `COOP_DISABLE_SEQ=1`.
     Its cost was not measured; it is unlikely to matter much.
  5. Not useful: raising Coop's movement budgets (`coop_options.json`); the link used a fraction of what it allows.
- **The report for the Coop team** ([docs/coop-battle-lag-report.md](docs/coop-battle-lag-report.md)) asks for a sender
  ceiling based on its own cost rather than the frame rate, dropping superseded movement from an old receive queue, and
  spreading the sending over frames.
- **The game's own cost** at 1000 soldiers: 54-57 fps on this PC at the lowest graphics, with a slow frame now and then
  (99% of frames under 31-32 ms). That is Bannerlord's; the mod adds about 0.8 ms a frame to it, the RTS code not
  counted.
- **Still to measure:** the second PC's `[perf]` lines for the 1.7.4 session and its specs; the RTS code's own time
  (one profiled run); a run at the user's graphics with the character placed as in the other runs; Coop loaded
  without a session, repeated; and whether commanding from the RTS free camera changes the host's frame rate in co-op.
