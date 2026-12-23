[English](README.en.md) | **Español**

# Integración real — Total War: Rome II (`twai_rome2.pack` v1.2.0-beta)

- **Estado:** packager **PFH4** verificado byte a byte contra los packs oficiales de Steam (`<STEAM_LIBRARY>\steamapps\common\Total War Rome II\data`), con **0 colisiones** en las **7 campañas oficiales** (`main_rome`, `main_emperor`, `main_3c`, `main_gaul`, `main_greek`, `main_invasion`, `main_punic`) y **0 cierres** verificados en vivo tanto en campaña como en batalla.
- **Archivos incluidos en el mod (`Mod`, PFH4 — 10 archivos Lua):**
  1. `lua_scripts\all_scripted.lua` — gancho universal no destructivo que carga TW-AI-Hub en todas las campañas y batallas sin sobrescribir `campaigns\*\scripting.lua`.
  2. `lua_scripts\campaign_script_header.lua` — passthrough vanilla limpio (evita bloqueos en *cutscenes* de intro al pulsar `Escape`).
  3. `lua_scripts\battle_script_header.lua` — passthrough vanilla limpio con sonda de Nivel 2 para la VM real de batalla (`__lib_type_battle`).
  4. `lua_scripts\twai_rome2_bridge.lua` — núcleo del puente (`out.ting(...)`, `twai_rome2_events.log`, lectura de toggles en `twai_rome2_config.txt`, bloqueo automático `MULTIPLAYER_DISABLED`).
  5. `lua_scripts\twai_r2_planner.lua` — exporta estado real de campaña (`turn`, `faction`, `treasury`, `regions`, `armyCount`, `wars`) a `twai_rome2_state.json`.
  6. `lua_scripts\twai_r2_extender.lua` — cola bidireccional idempotente (`twai_rome2_commands.jsonl` → `twai_rome2_processed.txt` + `twai_rome2_acks.log`) sin DLLs externas.
  7. `lua_scripts\twai_r2_diplomacy.lua` — listeners verificados contra `events.lua` (`WorldCreated`, `FactionTurnStart`, `FactionLeaderDeclaresWar`, `FactionLeaderSignsPeaceTreaty`, `PositiveDiplomaticEvent`, `SettlementOccupied`, `BattleCompleted`, `FactionJoinsConfederation`).
  8. `lua_scripts\twai_r2_console.lua` — ejecución en lista blanca de acciones diplomáticas (`declare_war`, `propose_peace`, `propose_trade`, `propose_non_aggression`, `propose_alliance`, `send_gift`) y comandos de diagnóstico (`ping`, `snapshot`, `notify`, `r2state`).
  9. `lua_scripts\twai_r2_battle.lua` — captura deduplicada de eventos de batalla (`twai_rome2_battle.log`) y registro automático del puente Nivel 2 en `UICreated("Campaign UI")` (`add_custom_battlefield`) y `UICreated("Battle UI")` (batallas personalizadas).
  10. `twaihub\twai_r2_battle_vm.lua` — **Controlador Nivel 2 en VM real de batalla** (patrón MIT `twaitwai/TWAI-Rome2_Battle-AI`): exporta telemetría real cada 2,5 s (`twai_rome2_battle_state.json`) y ejecuta directivas tácticas (`HOLD_LINE`, `PROTECT_GENERAL`, `FLANK_LEFT`, `FLANK_RIGHT`, `PRESS_CENTER`, `SKIRMISH`, `WITHDRAW_REFORM`, `RELEASE_AI`) vía `ai_unit_planner` / `unitcontroller` solo en ejércitos de IA, con interruptor de emergencia `twai_r2_l2_off.txt` y toggle `battle_l2` en `twai_rome2_config.txt`.
- **Regla crítica de estabilidad (`CA_LUA_WRAPPER`):** en `Empire.Retail.dll` (Warscape 32-bit), Creative Assembly sobrescribió `string.find` y `string.sub`; pasar el 4.º parámetro booleano de Lua envenena la VM y provoca `0xC0000005`. Todos los scripts de TW-AI-Hub usan exclusivamente `string.match` / `string.gmatch` (garantizado por prueba estática automática).
- **Licencias:** cero código GPL-3.0 (`ConsulScriptum`) ni cerrado (*Living Diplomacy*).
- **Cómo generar e instalar de forma reversible (con Rome II cerrado):**
  1. Inicia y cierra **Rome II** una vez si aún no existe `%APPDATA%\The Creative Assembly\Rome2\scripts`.
  2. Desde `TWAIHub.Studio` (pestaña **Juegos y Staging**): pulsa **Generar .pack Rome II** y luego **Instalar mod Rome II** (guarda respaldo SHA-256 en `%LOCALAPPDATA%\TWAIHub\backups\rome2\`).
  3. O desde CLI: `--pack-rome2 twai_rome2.pack` → `--install-rome2 "<STEAM_LIBRARY>\steamapps\common\Total War Rome II\data" --pack twai_rome2.pack`.
  4. Para revertir al estado exacto original: pulsa **Restaurar Rome II** o usa `--uninstall-rome2`.
