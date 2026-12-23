**English** | [Español](README.md)

# Live Integration — Total War: Rome II (`twai_rome2.pack` v1.2.0-beta)

- **Status:** native **PFH4** pack builder/reader verified byte-for-byte against official Steam packs (`<STEAM_LIBRARY>\steamapps\common\Total War Rome II\data`), with **0 collisions** across all **7 official campaigns** (`main_rome`, `main_emperor`, `main_3c`, `main_gaul`, `main_greek`, `main_invasion`, `main_punic`) and **0 crashes** verified live in both campaign and battle.
- **Files packed into the mod (`Mod`, PFH4 — 10 Lua files):**
  1. `lua_scripts\all_scripted.lua` — non-destructive universal hook attaching TW-AI-Hub across all campaigns and battles without overwriting `campaigns\*\scripting.lua`.
  2. `lua_scripts\campaign_script_header.lua` — clean vanilla passthrough (prevents intro-cutscene `Escape` freezes).
  3. `lua_scripts\battle_script_header.lua` — clean vanilla passthrough with Level 2 probe for the real Battle Script VM (`__lib_type_battle`).
  4. `lua_scripts\twai_rome2_bridge.lua` — bridge core (`out.ting(...)`, `twai_rome2_events.log`, live feature toggles via `twai_rome2_config.txt`, automatic `MULTIPLAYER_DISABLED` guard).
  5. `lua_scripts\twai_r2_planner.lua` — exports live campaign state (`turn`, `faction`, `treasury`, `regions`, `armyCount`, `wars`) to `twai_rome2_state.json`.
  6. `lua_scripts\twai_r2_extender.lua` — idempotent bidirectional command queue (`twai_rome2_commands.jsonl` → `twai_rome2_processed.txt` + `twai_rome2_acks.log`) without external DLLs.
  7. `lua_scripts\twai_r2_diplomacy.lua` — listeners verified against `events.lua` (`WorldCreated`, `FactionTurnStart`, `FactionLeaderDeclaresWar`, `FactionLeaderSignsPeaceTreaty`, `PositiveDiplomaticEvent`, `SettlementOccupied`, `BattleCompleted`, `FactionJoinsConfederation`).
  8. `lua_scripts\twai_r2_console.lua` — whitelisted execution of diplomatic actions (`declare_war`, `propose_peace`, `propose_trade`, `propose_non_aggression`, `propose_alliance`, `send_gift`) and diagnostic commands (`ping`, `snapshot`, `notify`, `r2state`).
  9. `lua_scripts\twai_r2_battle.lua` — deduplicated battle event capture (`twai_rome2_battle.log`) and automatic Level 2 VM hook on `UICreated("Campaign UI")` (`add_custom_battlefield`) and `UICreated("Battle UI")` (custom battles).
  10. `twaihub\twai_r2_battle_vm.lua` — **Level 2 Live Battle VM Controller** (MIT pattern `twaitwai/TWAI-Rome2_Battle-AI`): exports live battlefield telemetry every 2.5s (`twai_rome2_battle_state.json`) and executes tactical directives (`HOLD_LINE`, `PROTECT_GENERAL`, `FLANK_LEFT`, `FLANK_RIGHT`, `PRESS_CENTER`, `SKIRMISH`, `WITHDRAW_REFORM`, `RELEASE_AI`) via `ai_unit_planner` / `unitcontroller` on AI armies only, with emergency kill-switch `twai_r2_l2_off.txt` and live `battle_l2` toggle in `twai_rome2_config.txt`.
- **Critical stability rule (`CA_LUA_WRAPPER`):** in `Empire.Retail.dll` (32-bit Warscape), Creative Assembly overrode Lua's `string.find` and `string.sub`; passing Lua's 4th boolean argument poisons the Lua VM and causes `0xC0000005`. All TW-AI-Hub Lua scripts use standard `string.match` / `string.gmatch` exclusively (enforced by automated static audit test).
- **Licenses:** zero GPL-3.0 (`ConsulScriptum`) or closed-source (*Living Diplomacy*) code.
- **How to build and reversibly install (with Rome II closed):**
  1. Launch and close **Rome II** once if `%APPDATA%\The Creative Assembly\Rome2\scripts` does not exist yet.
  2. From `TWAIHub.Studio` (**Games & Staging** tab): click **Build Rome II .pack**, then **Install Rome II mod** (creates a SHA-256 backup in `%LOCALAPPDATA%\TWAIHub\backups\rome2\`).
  3. Or via CLI: `--pack-rome2 twai_rome2.pack` → `--install-rome2 "<STEAM_LIBRARY>\steamapps\common\Total War Rome II\data" --pack twai_rome2.pack`.
  4. To revert byte-for-byte: click **Restore Rome II** or run `--uninstall-rome2`.
