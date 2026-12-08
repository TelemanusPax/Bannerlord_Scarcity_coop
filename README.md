# Scarcity & Steel

A Mount & Blade II: Bannerlord overhaul for a two-player campaign with the Bannerlord Coop mod. Soldiers are
precious and defeat is costly; logistics and armour matter; the AI campaigns like a real commander. Every feature has
its own on/off switch, and every number can be changed (the defaults are the design values).

- **Game:** Bannerlord **v1.5.7** (Steam). The War Sails DLC must be disabled (Coop doesn't support it).
- **Co-op:** Bannerlord Coop **v0.1.8** (optional: the mod also works in single-player).
- **No other mods needed.** Harmony is bundled; it doesn't use ButterLib, UIExtenderEx or MCM. Only official
  TaleWorlds modules are dependencies.

## Install

- **Workshop:** subscribe to the item (Friends Only, so you must be on the uploader's friends list). Steam installs
  it into `steamapps\workshop\content\261550\<item id>`.
- **Manual:** copy the `ScarcityAndSteel` module folder into
  `steamapps\common\Mount & Blade II Bannerlord\Modules`.

Then enable **Scarcity & Steel** in the launcher's Singleplayer → Mods tab. Required: Native, SandBoxCore and
Sandbox. Optional: StoryMode and CustomBattle. Coop is needed only for co-op.

The launcher may ask you to confirm before "loading unverified code". It does this for every mod that contains code
(Coop included), because the Steam version of the game has no mod verifier.

## Load order

Scarcity & Steel declares Coop as an **optional dependency**, so the launcher always puts it **after Coop** when both
are enabled, and loads it on its own when Coop is off. A typical co-op list:

`Native, SandBoxCore, Sandbox, StoryMode, CustomBattle, Coop, Scarcity & Steel`

Loading after Coop means Coop's patches are in place before ours. All our changes either decorate the game's own
calculation models or patch vanilla methods that Coop still runs, so neither mod depends on running first. Coop
requires the **same module list in the same order** on every machine.

## Co-op

- Both players install the same version of Scarcity & Steel and enable the same modules in the same order.
- **The host's settings apply to everyone.** Each campaign carries its own copy of the settings in the save. The
  host's server creates or loads the campaign, and every player who joins gets the server's save. When you join,
  the mod shows the settings' fingerprint; if your own local defaults differ, a yellow note says how many values
  differ. Clients can't change campaign settings.
- **Dedicated server:** copy the module folder into the server's `DedicatedServer\engine\Modules` and add
  `ScarcityAndSteel` after `Coop` in the module list in `server-config.json`.
- What runs where, how each feature's state reaches both players, save safety and known co-op limits:
  [COMPATIBILITY.md](COMPATIBILITY.md). The first-session checklist: [PLAYTEST.md](PLAYTEST.md).

## Features

<!-- FEATURES:BEGIN -->
<!-- FEATURES:END -->

## Settings

Local defaults live in `Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\settings.ini`. The file is
rewritten at start-up so it always lists every setting with its description. A new campaign copies these defaults
into its save; after that the campaign keeps its own settings.

Developer console commands (Alt + ~):

| Command | What it does |
|---|---|
| `sns.status` | Version, role (local / co-op server / co-op client), where the settings came from, their fingerprint, and each feature's state. |
| `sns.settings [filter]` | Lists settings (optionally only keys containing the filter) with current values. |
| `sns.set <key> <value>` | Changes a setting for this campaign (single-player or co-op server only). |
| `sns.reset <key>` / `sns.reset all` | Back to the default. |
| `sns.save_defaults` | Saves the current campaign's settings as your local defaults for new campaigns. |
| `sns.reload_defaults` | Re-reads `settings.ini`. |

Every setting, with its console key, default and range (generated from the mod's settings catalogue; also in
[docs/SETTINGS.md](docs/SETTINGS.md)):

<!-- SETTINGS:BEGIN -->
<!-- SETTINGS:END -->

## Logs and troubleshooting

- The mod's log is `C:\ProgramData\Mount and Blade II Bannerlord\logs\ScarcityAndSteel_<role>.log`, where the role
  is `local` (single-player), `server` (Coop server) or `client` (Coop client). The previous session's log is kept
  as `.prev.log`. Errors are also written to the game's `rgl_log`.
- If a feature hits an error, the game shows a red message once per session naming the feature. Switch that
  feature off with its setting; the mod never switches a feature off by itself, because that could make co-op
  machines disagree.
- Coop's own logs are `Coop_client.log` and `Coop_server.log` in the game's `bin\Win64_Shipping_Client` folder.

## Saves and uninstalling

The mod saves only plain strings in the campaign (no custom save types), so a save made with it loads without it.
Removing it mid-campaign leaves the world as it is (for example smaller armies and the current settlement cultures)
and returns every rule to vanilla from then on.

## Development

- `dotnet build ScarcityAndSteel.sln -c Release` builds against the installed game's assemblies and stages the
  module to `artifacts\module\ScarcityAndSteel`.
- `dotnet test tests/ScarcityAndSteel.Tests -c Release` runs the unit tests.
- `tools\autotest.ps1 -Days 30` deploys a test copy and runs an automated 30-day campaign at fast-forward. It never
  saves.
- Design notes are in [DECISIONS.md](DECISIONS.md), status in [PROGRESS.md](PROGRESS.md), and the architecture in
  [docs/DEV_GUIDE.md](docs/DEV_GUIDE.md). Uploading is in [UPLOAD.md](UPLOAD.md).

## Credits and licences

Scarcity & Steel is original work; it contains no code or assets from other mods. It bundles Harmony 2.4.2
(MIT licence, © Andreas Pardeike); see `THIRD-PARTY-NOTICES.txt` in the module folder.
