**English** | [Español](CHANGELOG.md)

# Changelog

## 1.2.0-beta — 2026-12-23

- **Live Level 2 Battle VM Controller for Total War: Rome II (`twai_rome2.pack` v1.2.0, 10 Lua files — MIT pattern adapted from `twaitwai/TWAI-Rome2_Battle-AI`):**
  - New [twai_r2_battle_vm.lua](game-mods/rome2/twai_r2_battle_vm.lua) packed at `twaihub\twai_r2_battle_vm.lua` (zero Python, zero external DLLs, zero `string.find`/`string.sub` calls):
    - **Automatic campaign & custom battle VM hook:** [twai_r2_battle.lua](game-mods/rome2/twai_r2_battle.lua) registers `game:add_custom_battlefield("twaihub", ..., "twaihub/twai_r2_battle_vm.lua", ...)` on `UICreated("Campaign UI")` (excluding tutorial prologues) and loads `twaihub.twai_r2_battle_vm` on `UICreated("Battle UI")` after `FrontEnd UI` in custom battles.
    - **Live battlefield telemetry every 2.5s (`twai_rome2_battle_state.json`):** phase (`deploy`/`battle`), active/routing unit counts by class (infantry/missile/cavalry), average HP %, tactical center `(X, Z)`, and general status/HP %, automatically injected by [StudioController.cs](src/TWAIHub.Studio/StudioController.cs) and [BattleLogTailer.cs](src/TWAIHub.Adapters/BattleLogTailer.cs) into every battle prompt.
    - **Real Level 2 tactical order execution (`twai_rome2_battle_directives.jsonl` → `twai_rome2_battle_acks.log`):** executes `HOLD_LINE`, `PROTECT_GENERAL`, `FLANK_LEFT`, `FLANK_RIGHT`, `PRESS_CENTER`, `SKIRMISH`, `WITHDRAW_REFORM`, and `RELEASE_AI` via `alliance:create_ai_unit_planner()` / `unitcontroller` on AI-controlled armies (never hijacking human-controlled armies), wrapped in `pcall` crash guards with emergency kill-switch `twai_r2_l2_off.txt`.
- **MIT attribution & tests:** credited `twaitwai/TWAI-Rome2_Battle-AI` in [THIRD_PARTY_NOTICES.en.md](THIRD_PARTY_NOTICES.en.md); expanded static Lua safety audit to all **10 Lua scripts** + added `Level2LiveBattleTelemetryDirectivesAndTenFilePackWorkEndToEnd` (**61/61 tests**).

## 1.1.3-beta — 2026-12-23

- **Live Rome II campaign state auto-injected into LLM prompts:**
  - [StudioController.cs](src/TWAIHub.Studio/StudioController.cs) automatically reads `twai_rome2_state.json` on every Rome II turn/chat request (when Spatial Planner is enabled) and injects real **turn, faction, treasury, region count, armies, active wars, and ASCII spatial map** into the prompt.
  - [twai_r2_console.lua](game-mods/rome2/twai_r2_console.lua): added `propose_non_aggression` (`"non aggression pact"`) and aligned `propose_alliance` with `"defensive alliance"` verified against `data_rome2.pack\campaigns\prologue_03\p3_start.lua`.
  - [DiplomacyOrchestrator.cs](src/TWAIHub.Core/DiplomacyOrchestrator.cs): also accepts Spanish `"respuesta"` JSON key.
- **Full audit of all 78 playable Total War: Rome II factions (all 7 campaigns + all DLCs/FLCs):**
  - Verified exact engine faction keys against `data_rome2.pack`, `divided.pack`, `gaul.pack`, `greeks.pack`, `invasion.pack`, and `punic.pack`: added **10 missing Grand Campaign factions** (`rom_boii`, `rom_galatia`, `rom_nervii`, `rom_arevaci`, `rom_lusitani`, `rom_syracuse`, `rom_getae`, `rom_ardiaei`, `rom_odryssia`, `rom_tylis` → **36/36**) and fixed **16 mismatched engine keys** (`rom_ptolemaics`, `3c_gallicemp`, `3c_gothi`, `3c_saxoni`, `pel_athenai`, `pel_korinthos`, `pel_boiotia`, and all 9 `inv_*` keys in *Rise of the Republic*).
  - Added **14 new historically grounded `soul.md` leaders** in [HistoricalLeaderPersonas.cs](src/TWAIHub.Core/HistoricalLeaderPersonas.cs) and [LeaderSoulCatalog.cs](src/TWAIHub.Core/LeaderSoulCatalog.cs) (Hiero II, Viriathus, Burebista, Teuta, Kings of Armenia, Kandake Amanirenas of Kush, Nabatea/Saba, Syphax, Steppe Lords, Attalids, Brennus/Boii, Corinth/Boeotia, Gaius Pontius, and Cniva) with classical sources and 5 strategies per faction.
- **Custom application & executable icon:** designed obsidian-and-gold imperial eagle + strategist helm + neural circuits circular emblem ([twaihub.ico](src/TWAIHub.Studio/Assets/twaihub.ico) multi-size `16–256 px` with alpha transparency + [twaihub.png](src/TWAIHub.Studio/Assets/twaihub.png)), embedded in `TWAIHub.Studio.exe`, titlebars, taskbar, battle monitor, and sidebar brand header; [Abrir-TWAIHub.cmd](Abrir-TWAIHub.cmd) launches `TWAIHub.Studio.exe` with automatic `DOTNET_ROOT`.
- **Release portability:** removed all hardcoded local drive paths and personal host/model names across [Abrir-TWAIHub.cmd](Abrir-TWAIHub.cmd), code, tests, and ES/EN docs.

## 1.1.2 — 2026-12-23

- **TTS speech sanitizer (`VoiceSynthesisService.SanitizeForSpeech`) & hardened battle directive parser:**
  - Automatically strips Markdown (`**`, `*`, `#`, ```` ``` ````, bullets, links), raw JSON blocks, and emojis (`⚔️`, etc.) before speaking via SAPI / local TTS, with sentence-boundary truncation so the voice reads natural prose only.
  - [BattleAdvisorService.cs](src/TWAIHub.Core/BattleAdvisorService.cs): supports ES/EN keys (`reply`/`respuesta`/`status`), extracts the spoken line from `**Respuesta:**` Markdown blocks, silences voice on HTTP/network errors, and prompts for plain JSON without Markdown or emojis.
- **Rome II pack `v0.9.0` (9 Lua files — improvements #1, #4 & Level 2 Battle VM hook):**
  - [twai_r2_battle.lua](game-mods/rome2/twai_r2_battle.lua): guards against duplicate listener registration and deduplicates identical battle events within 3s; adds `init_battle_vm()` and safe whitelisted directive polling (`twai_rome2_battle_directives.jsonl` → `twai_rome2_battle_acks.log`).
  - New [battle_script_header.lua](game-mods/rome2/battle_script_header.lua): clean vanilla passthrough that executes the **Level 2 Probe inside the real Battle Script VM** (`__lib_type_battle`) after `Lib_Header`, where `empire_battle` / `script_ai_planner` live.
  - [twai_r2_diplomacy.lua](game-mods/rome2/twai_r2_diplomacy.lua) + [twai_r2_planner.lua](game-mods/rome2/twai_r2_planner.lua): safe active-wars tracking (`wars` in `twai_rome2_state.json`) via `FactionLeaderDeclaresWar` / `FactionLeaderSignsPeaceTreaty` without calling `:model()`.
- **Resilience for large local / LM Link & thinking models:**
  - Raised [StudioController.cs](src/TWAIHub.Studio/StudioController.cs) timeout from 15s → 180s (keeping 8–10s for health/model discovery); raised `MaxOutputTokens` (`900` diplomacy / `640` battle), added `reasoning_content` fallback, and added automatic retry (3s / 6s) for transient LM Link reconnect errors (`No models loaded` / `Channel Error` / `502–504`) in [OpenAiCompatibleProvider.cs](src/TWAIHub.Providers/OpenAiCompatibleProvider.cs).
  - [MainWindow.xaml.cs](src/TWAIHub.Studio/MainWindow.xaml.cs): filters unrelated AI-vs-AI diplomacy chatter, deduplicates identical battle events (< 3s), and writes tactical directives to `twai_rome2_battle_directives.jsonl`.

## 1.1.1 — 2026-12-23

- **Definitive root cause of all 5 `0xC0000005` `Empire.Retail.dll` crashes identified and fixed** (`twai_rome2.pack` v0.8.0):
  - **Forensic analysis of all 5 `.mdmp` crash dumps + `Empire.Retail.dll`:** Creative Assembly's 32-bit Warscape engine overrides standard Lua `string.find` (`0x12D5BC0`) and `string.sub` (`0x12D5D80`) via `CA_LUA_WRAPPER`. Their `string.find` accepts only 2 or 3 arguments (`str, substr [, start]`); passing Lua's standard 4th `plain = true` boolean in `twai_r2_extender.lua` (`split_pipe`) and `twai_rome2_bridge.lua` (`twai_load_feature_config`) caused `PopString` (`0x12D24B0`) to emit `"Trying to retrieve type string, found type boolean"` and **permanently poison `CA_LUA_WRAPPER->ok = 0`** for the entire Lua VM. The very next vanilla CA C++ call (`conditions.SlotIsLocal`, `conditions.FactionIsLocal`, `save_named_value`, or `conditions.IsComponentType` on any campaign menu button) skipped `PopContext`, left `EventContext* = NULL`, and crashed with `0xC0000005` at `0x0`.
  - **Fix:** replaced **all** `string.find` and `string.sub` calls across `game-mods/rome2/*.lua` with untouched standard Lua 5.1 `string.match` / `string.gmatch`. Removed nonexistent `NegativeDiplomaticEvent` hook in `twai_r2_diplomacy.lua` (6/6 verified events against `data_rome2.pack\lua_scripts\events.lua`).
  - **Regression guard:** `Rome2AllVariantsVerificationTests.StaticAuditOfAllEightRome2LuaFilesBlocksKnownCrashAndUnsafePatterns` now explicitly forbids `string.find(` and `string.sub(` in all Rome II Lua files.

## 1.1.0 — 2026-12-23

- **End-turn stability fix & verification across all 7 Total War: Rome II variants** (`twai_rome2.pack` v0.7.0):
  - **Root cause fixed:** verified against CA's `export_ancillaries.lua` and `export_advice.lua` in `data_rome2.pack` that `FactionLeaderDeclaresWar` and `FactionLeaderSignsPeaceTreaty` do NOT expose `context:target()` in Rome II. Removed all `context:target()`, `:model()`, and `:lines()` calls; `SettlementOccupied` uses verified `ch:has_region()` / `ch:region():name()`; every `events.*` callback returns `false`. Added `NegativeDiplomaticEvent`.
  - **Integrated 4-Mod + Battle Checkboxes (`ModFeaturesConfig`):** 5 toggles in `TWAIHub.Studio` (**Games & Staging**) synced live to both C# (`DiplomacyOrchestrator` / `StudioController`) and Rome II Lua via `twai_rome2_config.txt` (no `.pack` rebuild needed).
  - **Strict per-game action buttons:** `Check Attila TWASE` is shown only when `Attila` is selected; Rome II buttons only when `Rome2` is selected.
  - **Full verification (`Rome2AllVariantsVerificationTests.cs`):** static Lua safety audit across all 8 files + verification against all **7 real installed Rome II campaign packs** (`main_rome`, `main_emperor`, `main_3c`, `main_gaul`, `main_greek`, `main_invasion`, `main_punic`) with **0 collisions**. **58/58 tests passed**, 0 errors, 0 warnings.

## 1.0.0 — 2026-12-23

- **Battle Mode (Levels 1–3) + Level 2 Technical Probe** (`twai_rome2.pack` v0.6.0, **8 Lua files**):
  - New [twai_r2_battle.lua](game-mods/rome2/twai_r2_battle.lua): captures 13 verified `events.lua` battle events (`PreBattle`, `BattleDeploymentPhaseCommenced`, `BattleConflictPhaseCommenced`, `BattleUnitRouts` with 15s cooldown, `BattleCommandingUnitRouts`, siege, naval, `BattleCompleted`...) to `twai_rome2_battle.log` and executes the **Level 2 Probe** (`twai_rome2_battle_probe.json`) inspecting `empire_battle`, `battle_manager`, and `script_ai_planner`.
  - Stability fix for *Caesar in Gaul* (`Escape` intro cutscene skip): [campaign_script_header.lua](game-mods/rome2/campaign_script_header.lua) restored to clean vanilla passthrough; TW-AI-Hub attaches exclusively via `all_scripted.lua` and `events.*`.
  - New [BattleAdvisorService.cs](src/TWAIHub.Core/BattleAdvisorService.cs) + [BattleLogTailer.cs](src/TWAIHub.Adapters/BattleLogTailer.cs) + SQLite `battle_debug_log`: produces battle counsel, whitelisted tactical directives, and post-battle chronicles linked to `faction_memories` and `faction_inbox`.
- **Ally / Enemy Role, Level 3 Stealth Rule & Selectable Voice (Level 1):**
  - Added **Campaign / Battles** mode selector and **AI Role (`Ally` vs `Enemy`)** selector in `TWAIHub.Studio`.
  - New [VoiceSynthesisService.cs](src/TWAIHub.Core/VoiceSynthesisService.cs): supports **Silent**, **Windows Native (SAPI)**, **Local AI Model** (`/v1/audio/speech`), and **Local Voice Pack** (`%LOCALAPPDATA%\TWAIHub\voices\`).
  - **Level 3 Stealth Rule:** when `Role == Enemy`, directives stay silent aloud (never tipping off the human player) while logging every decision to `battle_debug_log`.
- **Live Hot-Swap, Multi-Faction & 2nd Monitor Window:**
  - New [DynamicFactionRouter.cs](src/TWAIHub.Core/DynamicFactionRouter.cs) + **Assign live faction** button: hot-swap faction/leader/role/model while already in-game and run multi-faction assignments simultaneously.
  - New compact [BattleMonitorWindow.xaml](src/TWAIHub.Studio/BattleMonitorWindow.xaml) for a second screen (optional Always-on-top + Level 3 staff order composer).
  - Multi-faction & multiplayer feasibility study: [docs/en/MULTIPLAYER_AND_MULTIFACTION.md](docs/en/MULTIPLAYER_AND_MULTIFACTION.md).
- **Verification:** **7/7 projects OK in `bin\Release`, 0 errors, 0 warnings, 54/54 tests passed** (including `BattleAndMultiFactionTests.cs`).

## 0.9.0 — 2026-12-22

- **4 dedicated functional clones for Total War: Rome II** (PFH4 Lua pack `v0.5.0` + C# runtime [Rome2Clones.cs](src/TWAIHub.Adapters/Rome2Clones.cs)):
  - **Clone #1 (`twai_r2_planner.lua` + `Rome2SpatialAndPlanner`, MIT pattern `JosipTheorem/total-war-attila-llm-ai`):** collects real `turn`, `treasury`, `regions`, `armyCount`, and `wars` from Rome II Lua and writes `twai_rome2_state.json`; builds real ASCII spatial grids and campaign-specific plan milestones.
  - **Clone #2 (`twai_r2_extender.lua` + `Rome2ExtenderBridge`, safe MIT-inspired alternative to `rfuzzo/TWASE`):** DLL-free bidirectional transport with `twai_rome2_processed.txt`, `twai_rome2_acks.log`, `SendPingAsync`, `RequestSnapshotAsync`, `SendNotifyAsync`, and health inspection.
  - **Clone #3 (`twai_r2_diplomacy.lua` + `Rome2LivingDiplomacy`, clean-room):** listeners for `WorldCreated`, `FactionTurnStart`, `FactionLeaderDeclaresWar`, `FactionLeaderSignsPeaceTreaty`, `PositiveDiplomaticEvent`, `SettlementOccupied`, `BattleCompleted`, and `FactionJoinsConfederation`; proactive inbox dispatches using real Rome II `soul.md` leader names.
  - **Clone #4 (`twai_r2_console.lua` + `Rome2ConsulConsole`, clean-room, zero GPL-3.0):** safe console adding `ping`, `snapshot`, `notify`, and `r2state` (zero `loadstring`/`dofile`), quick buttons in `TWAIHub.Studio`, and CLI integration in `TWAIHub.Companion`.
- **Packaged & installed:** `twai_rome2.pack` v0.5.0 (**7 Lua files**, 25,362 B, SHA-256 `6B9A0EEBE3FCE12AF29E521B89672FF3912496BB28FF5886F86391B23820800C`) installed to `<STEAM_LIBRARY>\steamapps\common\Total War Rome II\data` with SHA-256 backup in `%LOCALAPPDATA%\TWAIHub\backups\rome2`.
- **Verification:** **7/7 projects OK in `bin\Release`, 0 errors, 0 warnings, 50/50 tests passed** (including new `Rome2ClonesTests.cs`).

## 0.8.0 — 2026-12-22

- **Full end-to-end integration of the 4 evaluated mods** ([docs/en/INTEGRATION_PLAN_4MODS.md](docs/en/INTEGRATION_PLAN_4MODS.md)):
  - **Mod #1 (`JosipTheorem/total-war-attila-llm-ai`, MIT):** new [SpatialContextExtractor.cs](src/TWAIHub.Core/SpatialContextExtractor.cs) synthesizes a fog-of-war ASCII grid automatically injected by `DiplomacyOrchestrator` into `request.SpatialSummary`. The orchestrator also auto-creates initial SQLite `StrategicPlan` records and flags urgent replans in both **ES and EN**.
  - **Mod #2 (`rfuzzo/TWASE`, MIT):** new [AttilaTwaseCommandWriter.cs](src/TWAIHub.Adapters/AttilaTwaseCommandWriter.cs) (idempotent JSONL `TwaseActionEnvelope` writer + ACK reader, zero bundled DLLs), CLI `--check-twase <dir>`, and **Check Attila TWASE** button in `TWAIHub.Studio`.
  - **Mod #3 (*Living Diplomacy*, clean-room improved):** `DiplomacyOrchestrator` now runs `EvaluateExpirations(...)` every turn (`Active → Fulfilled`), detects promise breaches on both **ES** (`Guerra declarada`) and **EN** (`War declared`) events as well as approved `declare_war` actions. Added **Mark all read** and **Strategic Plans** view to the **Inbox & Promises** panel.
  - **Mod #4 (`ConsulScriptum`, clean-room improved):** `SafeCampaignConsole` extended with `plan review <faction> <stance> <objective>`, `read <id>`, `soul <leaderId>`, `history [n]`, strict faction token validation, and explicit rejection of `loadstring`/`dofile`/`eval`/`exec`/`require`. Quick-action buttons added to `TWAIHub.Studio`.
- **Verification:** **7/7 projects OK in `bin\Release`, 0 errors, 0 warnings, 48/48 tests passed** (including new `FourModsIntegrationTests.cs`).

## 0.7.0 — 2026-12-22

- **Sourced `soul.md` leader profiles + 5th character-specific trait option:**
  - New [LeaderSoulCatalog.cs](src/TWAIHub.Core/LeaderSoulCatalog.cs): all 95 historical/canon leaders across all 6 games carry bilingual ES/EN `soul.md` metadata (`SourceBasis`, `VoiceStyle`, `RedLines`) grounded in **primary historical sources** (Polybius, Livy, Plutarch, Caesar's *De Bello Gallico*, Tacitus, *Res Gestae*, *Historia Augusta*, Procopius, Priscus, Einhard, *Shinchō Kōki*, *Kōyō Gunkan*, *Sanguozhi*, Homer, Hattusa tablets, Medinet Habu...) or **official lore** (*Warhammer Fantasy* Army Books / novels).
  - `FactionPersonaRegistry.GetStrategyOptionsForLeader`: exposes **5 choices** per leader: **`★ <signature character trait>`** (selected by default) + the **4 base strategies** (`pragmatic_diplomat`, `proud_expansionist`, `cautious_guardian`, `mercantile_hegemon`), always user-overridable.
  - New **View soul.md** modal viewer in `TWAIHub.Studio` with clipboard copy button.
- **Bidirectional Leader ↔ Faction sync & 3-column layout:**
  - Changing `Target faction` updates `Leader / Persona` and selects its `★` trait; changing `Leader / Persona` automatically syncs `Target faction` within the active campaign.
  - `Target faction | Leader / Persona | General strategy` now uses an even 3-column `Grid`.
- **Direct game launch from `TWAIHub.Studio`:**
  - New [GameLauncher.cs](src/TWAIHub.Adapters/GameLauncher.cs) (`steam://rungameid/<AppId>` or local `.exe`) with running-process detection.
  - **▶ Launch game** button on the Hero Banner paired with **Start bridge first** (enabled by default for Rome II so events are captured from the start of the session).
- **Verification:** **7/7 projects OK in `bin\Release`, 0 errors, 0 warnings, 44/44 tests passed**.

## 0.6.0 — 2026-12-22

- **Expanded DLC/campaign, faction, historical leader, and combinable strategy catalogs (bilingual ES/EN):**
  - **4 combinable general strategies** (`FactionPersonaKind.StrategyArchetype`): `pragmatic_diplomat`, `proud_expansionist`, `cautious_guardian`, and new `mercantile_hegemon`.
  - **Historical & canon leader personas** ([HistoricalLeaderPersonas.cs](src/TWAIHub.Core/HistoricalLeaderPersonas.cs)): **100 total entries** in `FactionPersonaRegistry` across all 6 games and DLC campaigns (e.g. Karl Franz, Elspeth, Malakai, Katarin, Miao Ying, Settra, Skarbrand, Aurelian, Zenobia, Julius Caesar, Vercingetorix, Hannibal, Cleopatra, Oda Nobunaga, Takeda Shingen, Tokugawa Ieyasu, Attila, Belisarius, Charlemagne, Abd al-Rahman I, Cao Cao, Liu Bei, Lu Bu, Achilles, Hector, Odysseus, Ramesses, Suppiluliuma II...).
  - **Prompt composition** (`FactionPersonaRegistry.ComposePrompt`): combines the leader/character persona **+** the chosen (or default historical) general strategy cleanly with zero duplication in both ES and EN.
  - **Per-game & per-DLC catalog** ([GameCampaignCatalog.cs](src/TWAIHub.Adapters/GameCampaignCatalog.cs) + [GameCatalog.cs](src/TWAIHub.Adapters/GameCatalog.cs)): base campaigns and official DLCs for all 6 games (Warhammer III, Rome II [7 campaigns], Shogun 2 [3], Attila [3], Three Kingdoms [7], Troy/Pharaoh [2]), mapping each faction to its default leader and strategy.
  - **`TWAIHub.Studio` v0.6.0:** **DLC / Campaign** selector in the sidebar, campaign badge on the Hero Banner, cascading **Faction → Leader / Persona → General strategy** selectors (auto-selecting historical defaults while remaining user-editable), live combined-profile preview, and persistence in `studio-settings.json`.
  - **`TWAIHub.Companion` CLI:** added `--list-campaigns`, `--list-factions`, `--list-strategies`, and `--strategy <id>`.
  - **Tests:** `CatalogAndPersonaTests` (**43/43 passed**, 0 errors, 0 warnings).

## 0.5.0 — 2026-12-22

- **MIT-attributed modules & clean-room improved features (zero GPL / zero closed-source code):**
  - `SpatialAsciiMapBuilder` (**MIT**, `JosipTheorem/total-war-attila-llm-ai` pattern): compact fog-of-war ASCII tactical/strategic map (ES/EN).
  - `StrategicPlanner` (**MIT**, `JosipTheorem/total-war-attila-llm-ai` pattern): SQLite-backed multi-turn plans (`strategic_plans`) with periodic reviews and urgent event-driven replanning.
  - `TwaseBridgeContract` (**MIT**, `rfuzzo/TWASE` target): Attila extender detector & JSON action envelopes (no external DLLs bundled).
  - `DiplomacyNarrativeService` (clean-room improved implementation): **proactive faction inbox** (`faction_inbox`), court briefings, **diplomatic promise tracker** (`diplomatic_promises`), and automatic breach detection on war.
  - `SafeCampaignConsole` (clean-room improved implementation): whitelisted sandbox console (`status`, `map`, `events`, `acks`, `inbox`, `promises`, `promise`, `break`, `plan`, `war`, `trade`, `peace`, `alliance`, `gift`), **zero arbitrary Lua `eval`**, SQLite history (`console_history`), and CLI flag `--console-cmd`.
  - New `TWAIHub.Studio` sidebar panels: **Inbox & Promises** and **Sandbox Console** (bilingual ES/EN, obsidian & gold theme).

## 0.4.1 — 2026-12-22

- **Complete visual redesign of `TWAIHub.Studio`:**
  - New theme dictionary [Theme.xaml](src/TWAIHub.Studio/Theme.xaml) (obsidian `#0B0E14`, slate cards `#151C27`, antique bronze/gold accent `#D4AF6A`, fonts `Palatino Linotype` / `Segoe UI Variable Display` / `Cascadia Mono`).
  - Modern left sidebar navigation with gold active indicator, quick game selector, **Single-Player Safe** pill, and **ES / EN** toggle.
  - **6 custom widescreen (16:9) painterly banners** generated and embedded as WPF resources under `src/TWAIHub.Studio/Assets/Banners/` (`warhammer3.jpg`, `rome2.jpg`, `shogun2.jpg`, `attila.jpg`, `threekingdoms.jpg`, `troypharaoh.jpg`), switching dynamically with the selected game.
  - Integrated **Start / Stop Rome II bridge** button dynamically using whichever provider, model, persona, and language are selected in the launcher.

## 0.4.0 — 2026-12-22

- **Live bidirectional Total War: Rome II integration** (`v0.4.0`):
  - Confirmed in live gameplay (*Empire Divided*): `twai_rome2.pack` accepted in `mods.log.txt`, **`io_open=true`**, `BRIDGE_READY listeners=6`, and 6/6 valid JSON v1 events in `twai_rome2_events.log`.
  - [twai_rome2_bridge.lua](game-mods/rome2/twai_rome2_bridge.lua): real turn via `model():turn_number()`, campaign inference, treasury/region context, per-turn deduplication, and safe whitelisted `ACTION|...` command execution from `twai_rome2_commands.jsonl` (no `loadstring`/`dofile`) with `twai_rome2_processed.txt` and `twai_rome2_acks.log`.
  - [Rome2CommandWriter.cs](src/TWAIHub.Adapters/Rome2CommandWriter.cs) + CLI flags `--rome2-game-dir` and `--process-once`.
  - Fixed `DiplomacyOrchestrator`: `HttpClient.Timeout` now returns a clean `TIMEOUT` `BridgeResponse` and audits to SQLite instead of crashing the companion. Default timeout raised to 60 s.
  - **Live round-trip verified:** real event `r2-t1-1` (`3c_palmyra`) → LM Studio (local model) → SQLite (`twaihub.db`) → `twai_rome2_commands.jsonl` (`Processed 1 event(s).`, 48.6 s).
  - `scripts/Verify.ps1`: **7/7 projects OK, 0 errors, 0 warnings, 35/35 tests passed**.

## 0.3.0 — 2026-12-22

- Complete **Total War: Rome II** integration verified against real `.pack` files in `<STEAM_LIBRARY>\steamapps\common\Total War Rome II\data`:
  - `Pfh4PackFile`: byte-exact **PFH4** reader/writer (verified against `boot.pack`, `invasion.pack`, and `data_rome2.pack`).
  - `game-mods/rome2/campaign_script_header.lua` + `twai_rome2_bridge.lua`: safe `pcall` hook across all campaigns, uses Rome II's real **`out.ting(...)`** API, verified `events.lua` listeners, dual output to `twai_rome2_events.log`, and multiplayer guard.
  - `Rome2ModInstaller`: build, PFH4 verification, reversible install into `data/` + UTF-16 LE BOM `user.script.txt`, and exact SHA-256 restore (blocks changes while `Rome2.exe` is running).
  - New CLI flags (`--pack-rome2`, `--install-rome2`, `--uninstall-rome2`) and buttons in `TWAIHub.Studio` (**Games & Staging** tab).
  - `Rome2IntegrationTests` (real read-only pack parsing, isolated byte-for-byte install/restore, and E2E `twai_rome2_events.log` → `ScriptLogTailer` → `FileMailboxBridge` → `DiplomacyOrchestrator` → SQLite).

## 0.2.1 — 2026-12-22

- **`TWAIHub.Studio`:**
  - Editable, persisted URLs (`%LOCALAPPDATA%\TWAIHub\studio-settings.json`) for `Ollama` and `LM Studio` with `http://`/`https://` validation.
  - Auto-loading model dropdown (`ComboBox` editable + `↻` button) refreshed automatically on startup, provider switch, and URL save.
  - Strict per-game filtering (`GameCatalog`): selecting a game shows ONLY that game's **personas** (plus universal archetypes), **factions** (auto-reset on game change), and **supported actions/mode summary**.
  - Improved visual contrast for tabs and dropdowns.
- Added unit tests for `GameCatalog` and `ProviderFactory` local URL validation.

## 0.2.0 — 2026-12-22

- Real zero-dependency **SQLite** store via Windows `winsqlite3.dll` (`SqliteMemoryStore`: faction memories, redacted audit log, and per-campaign token ledger).
- Real **Windows Credential Manager** store via `advapi32.dll` (`WindowsCredentialStore` + `CompositeApiKeyStore`, zero plain-text secrets on disk).
- `TokenBudgetTracker` (per-turn and per-campaign caps) and `FactionPersonaRegistry` (6 built-in bilingual ES/EN archetypes, JSON persistable).
- `ScriptLogTailer` (incremental read, partial lines, rotation handling for `script_log_*.txt`), `GameInstallationDetector` (read-only `libraryfolders.vdf` + manual overrides), `ModProfileManager`, and `ModStagingExporter` (SHA-256 manifest ready for RPFM).
- Expanded game adapters & starter Lua templates to **6 games**: `Warhammer3`, `Rome2`, `Shogun2`, `Attila` (TWASE MIT), `ThreeKingdoms`, `TroyPharaoh`.
- Desktop app **`TWAIHub.Studio`** (WPF `net10.0-windows`, live ES/EN switcher) and launcher `Abrir-TWAIHub.cmd`.
- Expanded `TWAIHub.Companion` CLI (`--detect-games`, `--list-personas`, `--set-key`/`--delete-key`, `--export-staging`, `--db`, `--tail-log`, `--persona`, `--budget-tokens`).
- Testing docs [docs/en/TESTING.md](docs/en/TESTING.md) / [docs/TESTING.md](docs/TESTING.md).

## 0.1.0 — 2026-12-22

- Created independent repository `TW-AI-Hub` (Project B).
- License audit documented in `THIRD_PARTY_NOTICES.en.md` / `THIRD_PARTY_NOTICES.md` (reused operator's NTWR contracts; MIT attribution to `JosipTheorem/total-war-attila-llm-ai` and `rfuzzo/TWASE`; GPL-3.0 and closed-source code excluded).
- Implemented `TWAIHub.Contracts` (AI contracts, JSON bridge protocol v1, `ContentLanguage` ES/EN, and game adapter interfaces).
- Implemented `TWAIHub.Core` (`ModelRouter` with explicit cloud consent, `ProposalIntegrity`, `SecretRedactor`, `CampaignMemoryStore`, bilingual `CampaignContextFormatter`, and `DiplomacyOrchestrator` with multiplayer guard).
- Implemented `TWAIHub.Providers` (`Ollama`, `LM Studio` / OpenAI-compatible, `OpenAI API`, `Google Gemini API`, `Anthropic API`) with streaming, cancellation, and typed HTTP error handling.
- Implemented `TWAIHub.Adapters` (`FileMailboxBridge`, `Warhammer3Adapter`, `Rome2Adapter`, `Shogun2Adapter`) with bilingual ES/EN system prompts.
- Implemented `TWAIHub.Companion` CLI (`--lang es|en`, `--self-test`, `--list-models`, `--health`, mailbox loop).
- Added starter Lua templates in `game-mods/` with bilingual READMEs for Warhammer III, Rome II, and Shogun 2.
- Added full bilingual documentation (English + Spanish) and `TWAIHub.Tests` mock-HTTP suite.
