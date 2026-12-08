# Decisions

Choices made where the brief left room, with the reason. Newest at the bottom of each section.

## Platform and packaging

| # | Decision | Why |
|---|---|---|
| P1 | Build for **Bannerlord v1.5.7** (changeset 125802) and **Coop v0.1.8**. | The brief said v1.4.8 but asked to trust the installed game. Steam has 1.5.7 installed. Coop's current Workshop release v0.1.8 (21 Nov 2026) targets 1.5.7. The Coop copy on this PC is still v0.1.7 (built for 1.4.8), so Steam needs to update it. |
| P2 | Module Id `ScarcityAndSteel`, name "Scarcity & Steel", version v1.0.0. | Working title kept. |
| P3 | Load order: `<DependedModule Id="Coop" Optional="true"/>`. | Optional dependencies only order modules. We load after Coop when it is enabled and still work without it. The module manager doesn't support `LoadBeforeThis` / `DependedModuleMetadatas`. |
| P4 | Dependencies: Native, SandBoxCore and Sandbox (v1.5.7), plus optional StoryMode and CustomBattle. | These are official modules only. |
| P5 | Ship `0Harmony.dll` 2.4.2.0 (net472) from the Lib.Harmony 2.4.2 NuGet package. | Coop ships the same build from the same commit; its copy is only additionally Authenticode-signed. Tested on the .NET Framework CLR: once Coop's copy is loaded, our assembly binds to it, so there is only ever one Harmony in the process. Without Coop, ours is used. Licence notice is in THIRD-PARTY-NOTICES.txt. |
| P6 | Binaries go in both `bin\Win64_Shipping_Client` and `bin\Win64_Shipping_Server`. | The Coop dedicated server runs its own engine copy, which may load modules from the server bin folder. |
| P7 | Projects: Core (netstandard2.0, no game refs), the mod (net472, refs to the installed game DLLs, `Private=false`), tests (net8.0, xunit). | Pure maths can be tested without the game and is portable to the .NET Core server. The mod is compiled against exactly the installed assemblies. |
| P8 | Decompiling: ildasm (Windows SDK) and a reflection dumper instead of ILSpy. | Installing ilspycmd was refused by the environment's safety check, so I used the tools already installed. |

## Settings and co-op architecture

| # | Decision | Why |
|---|---|---|
| S1 | Settings live in a catalogue in Core. Each value has a key, label, help text, type, default (the spec value) and range. | One list drives the INI file, the console, the settings screen and the docs. |
| S2 | Local defaults go in `Documents\Mount and Blade II Bannerlord\Configs\ScarcityAndSteel\settings.ini`. It is rewritten on start so it always lists every setting with its description. | The file is easy to edit by hand and needs no extra mod (no MCM). |
| S3 | Every campaign stores its own copy of the settings in the save, as one string. In co-op the server creates or loads the campaign, and clients get the server's save on join. So the **host's settings are authoritative**. | No network code is needed, and settings can't diverge between players. |
| S4 | Mismatch display: on joining, every player sees the settings fingerprint. A co-op client is also told, in yellow, how many values differ from its own local defaults. Clients can't edit campaign settings. | Covers the brief's "host authoritative or mismatch shown clearly" requirement. Both apply. |
| S5 | Keys missing from a save or file take the catalogue default, never a local file. | Every machine resolves the same text to the same values. |
| S6 | Toggles are read at run time. Patches and models are always installed and check their toggle. | Switching a feature off works instantly and identically on all machines. |
| S7 | A feature that throws is logged and reported once on screen, but never switched off automatically. | Disabling it on one machine only would make co-op machines diverge. The player switches it off deliberately in the settings. |
| S8 | Roles: single-player and the Coop server are the "authority" and change campaign state. Coop clients only read. Models and mission rules are deterministic and run on every machine. | This matches Coop's design: the server simulates, AutoSync replicates vanilla API calls, and battles run on the mission host and owning clients. |
| S9 | Save data uses strings and primitives only, under versioned keys. No custom saveable types. | Saves still load if the mod is removed. |
| S10 | Our log is `ScarcityAndSteel_<role>.log` in `C:\ProgramData\Mount and Blade II Bannerlord\logs` (the folder the brief names), with a fallback to Documents. Errors are also written to the game's rgl log. | One file per role makes host/client comparison easy. |

## Feature defaults chosen where the spec gave no number

| # | Decision | Why |
|---|---|---|
| F1 | An empty volunteer slot refills in **63 days** on average (¾ of an 84-day in-game year). | The spec says "several months to a year". |
| F2 | Recruiting rights: free at relation ≥ 10. Between −10 and 10 rights cost a fee of 100% of the recruit's price, paid to the settlement's lord. Below −10, or at war, rights are refused. Players need clan tier 2. | "Good relations, or pays them". The thresholds sit near vanilla's friend/enemy bands. |
| F3 | Tavern mercenaries: ×0.25 chance to appear and ×0.5 group size. | "Much rarer than vanilla", while still the player's main early source of troops. |
| F4 | Army templates: a dash in the spec's table means 0%. Each AI clan uses one of its culture's two templates, chosen by a stable hash of the clan id. Battle tactics use the template closest to the army's actual make-up. | Deterministic on every machine, and a lord's doctrine stays the same between sessions. |
| F5 | AI lords keep the large party limit as a hard cap but **judge their strength against the vanilla limit**. A Harmony postfix on `MobileParty.PartySizeRatio` reports members ÷ (limit − the mod's extra tier bonus) for AI lord parties. The troops they share with their own garrisons follow the vanilla size too: v1.5.7 splits a lord's and a garrison's troops in proportion to their "ideal sizes", and an AI lord's ideal is capped at its vanilla limit. Their wish to visit a fief for troops is scaled the same way. Players' parties and co-op players' parties are untouched. Setting `party.size.ai_vanilla_judgement`, on by default. | With limits of 1,391 or 3,250, a normal 150-troop lord reads as 5–10% full. The army code needs the founder and every called lord above `AIMobilePartySizeRatioToCallToArmy`, so no armies (and no sieges) would form. Lords would also keep running home to refill, and would strip each garrison to its floor (125 in a town, 75 in a castle) on their first visit: the first 30-day soak lost 23% of all garrison troops on day 1. Under the no-spawn rule those troops never come back. Lords still recruit, take prisoners and hire mercenaries up to the large limit, because that code reads the limit directly. Patching the getter also covers Coop's own copies of the army code, which read the same property. |
