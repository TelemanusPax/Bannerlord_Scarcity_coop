# Battle lag at 800-1000 soldiers (1.7.4)

The brief: co-op battles turn into a slideshow; find the cause, make them smooth at 800-1000 soldiers, measure before
changing anything. Decisions: DECISIONS PF1-PF4 and RT6. The ready-to-send report for the Coop team:
[docs/coop-battle-lag-report.md](docs/coop-battle-lag-report.md).

## The cause

**The slideshow is Coop's.** In the user's words, both players "experienced intense lag" in the session of
2026-12-13 (mod 1.7.3, battle size 1000, the user's PC as battle host).

1. **Troops that move in steps.** Coop v0.1.8 runs a copy of the battle on each player's machine and sends each
   machine's soldiers' movement to the other. The battle host, the first player ready, runs every NPC soldier as well
   as its own: in that session up to 1,161 of 1,273 agents. Coop then:
   - spent a median 105 ms of every second (up to 193 ms) of the host's main thread sending their movement;
   - cut the movement rate from its designed 40 updates a second to 15 on average (10 in a quarter of the reports),
     because its sender ceiling follows the frame rate: below 35 fps it allows 15 Hz, below 45 fps 20 Hz, and 40 Hz
     only from 55-58 fps;
   - let the other player's movement queue up for up to 1.8 s on the host (35 "severe" desync warnings), although the
     connection had 16 ms ping and used about 0.6 MB/s of a 4 MiB/s budget: the queue builds while frames are slow.

   So on each screen the other machine's troops update 10-20 times a second and arrive up to a couple of seconds
   late, then snap. On the second player's screen that is nearly the whole battle (the host runs the NPCs), which is
   why both players saw it, whichever PC is faster. The movement goes directly between the two players' games, through
   a Steam tunnel the battle host opens when the battle starts (relayed by Steam, 15-17 ms ping, up to about 950 KB/s
   out of the host); the Coop server process is not on that path. It handled the campaign's updates during the battles
   (about 10-14 KB/s: scoreboard, experience, rosters) and ran at 22-56 fps on the same PC.
2. **A lower frame rate in co-op, which feeds item 1.** The host ran at a median 33 fps (34-38 in the 30 s windows of
   the fighting, 15 at worst). In single-player the same PC runs 1,000 soldiers at 51-58 fps from the general's place
   behind the army at the lowest graphics (the table below), and by estimate 45-50 fps at the user's own graphics,
   which cost 10-20% in the one run made at them. So the co-op battle cost the host about a third of its frame rate.
   What co-op adds: Coop's sending (about 10% of the main thread), its receiving and applying of the other machine's
   movement, the Coop server process on the same PC, and in 1.7.3 the mod's 2.2 ms a frame. The lower the frame rate,
   the lower Coop's movement rate.

At these sizes the game's own battle simulation (the mission tick) takes 11-15 ms of each frame on the main thread,
the largest single part. The mod's part was real but small: 2.2 ms a frame at 1000 soldiers in 1.7.3, 0.8 ms in 1.7.4.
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
- The camera follows the player's character, played by the AI, and **the view moves the frame rate a lot.** With the
  RTS on, the character first rejoined its own formation after deployment (the RTS's "formation at deployment" rule;
  cavalry 97 instead of 96), so the camera rode ahead of the army with most soldiers behind it, and those runs measured
  25-60% faster than the others. That is not a gain anyone gets in play. Measured runs now keep the character with
  the general in every setup, and the `[perf]` line records the view (soldiers within 30 m of the camera, the share of
  time in the RTS free camera). Single battles of the same setup still differ by up to 15%.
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

- **Single-player with the mod is level with the game alone**, within the spread of single battles, with the RTS
  on or off. In the RTS runs the camera was among 190-280 soldiers and in the others near none, so that comparison is
  rough; it doesn't favour the game alone. Fewer than 2.3% of frames were slower than 30 fps in any measured battle.
- **The mod's own work** (the profile, `general.perf_profile`): 1.7.3 took 2.19 ms a frame at 1000 soldiers (0.84 at
  600, 0.50 at 300). 1.7.4 takes 0.82 ms at 1000 and 0.67 at 800, about 5% of a frame at 60 fps: cavalry 0.53 (its
  speed postfix 0.23, its update 0.21, horse crash 0.08), tactics 0.18 (spears first 0.08, veteran cohesion 0.04,
  troop readiness 0.03), everything else 0.04 or less. Those profiles don't include the RTS code; the profiler now
  times it too (areas RtsCamera, RtsCommand, RtsLibrary, RtsAgent), but that run was stopped for the user's playtest.
- **Coop loaded without a session** costs nothing that single battles can show (73 and 41 fps, inside the spread);
  Coop's battle sync only runs in a session, which needs two players.
- **800 against 1000:** 800 gives the frame rate about 10-15% more room.

## What changed in 1.7.4

- **Veteran cohesion** (PF2): every soldier's position is read once per check, by formation, instead of a 20 m search
  per veteran. 0.90 → 0.08 ms a frame at 1000 soldiers.
- **Cavalry** (PF3): the charge cycle's threat check reads the riders once per update (`ThreatCount`); the horse-crash
  check looks at galloping horses 20 times a second instead of every frame and finds the horses once a second; spears
  first checks distance before the (engine) team check. Horse crash 0.34 → 0.13 ms, the cavalry update 0.32 → 0.23 ms.
- **No per-frame garbage, no error floods** (PF4).
- **The RTS camera stays cheap** (RT6): the Command System's per-agent AI callback is only turned on for soldiers whose
  formation gets a volley or defensive-hold order; the clickable order menu, which makes every screen load from XML, is
  off by default. With it on, the measured battles were no slower (the table).
- **The measurement itself** (PF1): the `[perf]` line with the view, the profile (with the RTS code) and the autotest's
  measured battles, which now place the player's character the same way in every setup.

Nothing was switched off and no rule changed: every feature costs less for the same result.

## What is left

- **Coop's replication** (above). Options without touching Coop's files, best first:
  1. **Keep the faster PC as the battle host.** It runs every NPC soldier and pays nearly all of Coop's sending cost.
     Today the first player ready hosts; Coop's `preferredBattleHosts` in
     `Documents\Mount and Blade II Bannerlord\CoopData\mod-config.json` fixes the order (a list of Coop's player ids,
     which in your logs look like Steam ids; fill in your own, highest priority first). In the logged session your PC
     was already the host; whether that is right depends on the second PC.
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
  (99% of frames under 31-32 ms). That is Bannerlord's; the mod adds about 0.8 ms a frame to it.
- **Still to measure:** a co-op battle at 800-1000 with 1.7.4 on both PCs, with the `[perf]` lines from both
  players' logs (PLAYTEST.md, 1.7.4), and the second PC's specs; the RTS code's own time (one profiled run); a run
  at the user's graphics with the character placed as in the other runs; and whether commanding from the RTS free
  camera raises the host's frame rate in co-op (the view alone moved it by 25-60% in the tests).
