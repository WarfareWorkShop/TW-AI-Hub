[English](CHANGELOG.en.md) | **Español**

# Changelog

## 1.2.0-beta — 2026-12-23

- **Nivel 2 real en batallas de Total War: Rome II (`twai_rome2.pack` v1.2.0, 10 archivos Lua — patrón MIT adaptado de `twaitwai/TWAI-Rome2_Battle-AI`):**
  - Nuevo [twai_r2_battle_vm.lua](game-mods/rome2/twai_r2_battle_vm.lua) empaquetado en `twaihub\twai_r2_battle_vm.lua` (sin Python, sin DLLs externas y con 0 llamadas a `string.find`/`string.sub`):
    - **Enganche automático en batallas de campaña y personalizadas:** [twai_r2_battle.lua](game-mods/rome2/twai_r2_battle.lua) registra `game:add_custom_battlefield("twaihub", ..., "twaihub/twai_r2_battle_vm.lua", ...)` en `UICreated("Campaign UI")` (excluyendo prólogos tutoriales) y carga `twaihub.twai_r2_battle_vm` en `UICreated("Battle UI")` tras `FrontEnd UI` en batallas personalizadas.
    - **Telemetría real cada 2,5 s (`twai_rome2_battle_state.json`):** fase (`deploy`/`battle`), unidades activas/huyendo por tipo (infantería/proyectiles/caballería), salud media %, centro táctico `(X, Z)` y estado/salud del general, inyectada automáticamente por [StudioController.cs](src/TWAIHub.Studio/StudioController.cs) y [BattleLogTailer.cs](src/TWAIHub.Adapters/BattleLogTailer.cs) en todos los prompts de batalla.
    - **Ejecución táctica real de directivas (`twai_rome2_battle_directives.jsonl` → `twai_rome2_battle_acks.log`):** traduce `HOLD_LINE`, `PROTECT_GENERAL`, `FLANK_LEFT`, `FLANK_RIGHT`, `PRESS_CENTER`, `SKIRMISH`, `WITHDRAW_REFORM` y `RELEASE_AI` en órdenes reales de `alliance:create_ai_unit_planner()` / `unitcontroller` sobre ejércitos controlados por la IA (nunca roba el control de las unidades manuales del jugador humano), con *crash guards* `pcall` y interruptor de emergencia `twai_r2_l2_off.txt`.
- **Atribución MIT y pruebas:** añadido crédito MIT a `twaitwai/TWAI-Rome2_Battle-AI` en [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md); auditoría estática ampliada a los **10 scripts Lua** + nueva prueba `Level2LiveBattleTelemetryDirectivesAndTenFilePackWorkEndToEnd` (**61/61 pruebas**).

## 1.1.3-beta — 2026-12-23

- **Contexto real de campaña inyectado automáticamente al LLM en Total War: Rome II:**
  - [StudioController.cs](src/TWAIHub.Studio/StudioController.cs) lee automáticamente `twai_rome2_state.json` en cada turno y mensaje de chat de Rome II (cuando el planificador espacial está activo) e inyecta el **turno real, facción, tesoro, número de regiones, ejércitos, guerras activas y mapa espacial ASCII** en el prompt del modelo.
  - [twai_r2_console.lua](game-mods/rome2/twai_r2_console.lua): añadido soporte real para `propose_non_aggression` (`"non aggression pact"`) y ajustada `propose_alliance` a `"defensive alliance"` según los nombres verificados en `data_rome2.pack\campaigns\prologue_03\p3_start.lua`.
  - [DiplomacyOrchestrator.cs](src/TWAIHub.Core/DiplomacyOrchestrator.cs): soporte también a la clave JSON `"respuesta"` en español.
- **Auditoría completa de las 78 facciones jugables de Total War: Rome II (7 campañas + todos los DLCs/FLCs):**
  - Verificadas las claves reales del motor contra `data_rome2.pack`, `divided.pack`, `gaul.pack`, `greeks.pack`, `invasion.pack` y `punic.pack`: añadidas las **10 facciones que faltaban** en Gran Campaña (`rom_boii`, `rom_galatia`, `rom_nervii`, `rom_arevaci`, `rom_lusitani`, `rom_syracuse`, `rom_getae`, `rom_ardiaei`, `rom_odryssia`, `rom_tylis` → **36/36**) y corregidas **16 claves internas** (`rom_ptolemaics`, `3c_gallicemp`, `3c_gothi`, `3c_saxoni`, `pel_athenai`, `pel_korinthos`, `pel_boiotia` y las 9 `inv_*` de *El Alzamiento de la República*).
  - Añadidos **14 nuevos perfiles históricos `soul.md`** en [HistoricalLeaderPersonas.cs](src/TWAIHub.Core/HistoricalLeaderPersonas.cs) y [LeaderSoulCatalog.cs](src/TWAIHub.Core/LeaderSoulCatalog.cs) (Hierón II, Viriato, Burebista, Teuta, Reyes de Armenia, Kandake Amanirenas de Kush, Nabatea/Saba, Sífax, Señores de la Estepa, Atálidas, Breno/Boyos, Corinto/Beocia, Cayo Poncio y Cniva) con fuentes clásicas verificadas y 5 estrategias por facción.
- **Icono personalizado de aplicación y ejecutable:** diseñado emblema circular águila + yelmo + circuitos neuronales en oro y obsidiana ([twaihub.ico](src/TWAIHub.Studio/Assets/twaihub.ico) multirresolución `16–256 px` con transparencia + [twaihub.png](src/TWAIHub.Studio/Assets/twaihub.png)), incrustado en `TWAIHub.Studio.exe`, barra de título, barra de tareas, monitor de batalla y barra lateral; [Abrir-TWAIHub.cmd](Abrir-TWAIHub.cmd) lanza `TWAIHub.Studio.exe` con `DOTNET_ROOT` automático.
- **Portabilidad para publicación:** eliminadas todas las rutas de unidades locales y nombres de equipo/modelo personal en [Abrir-TWAIHub.cmd](Abrir-TWAIHub.cmd), código, pruebas y documentación ES/EN.

## 1.1.2 — 2026-12-23

- **Saneador de voz TTS (`VoiceSynthesisService.SanitizeForSpeech`) y parser de batalla endurecido:**
  - Elimina automáticamente Markdown (`**`, `*`, `#`, ```` ``` ````, viñetas, enlaces), bloques JSON crudos y emojis (`⚔️`, etc.) antes de hablar por SAPI / TTS local, y recorta por final de frase para que la voz solo lea texto natural.
  - [BattleAdvisorService.cs](src/TWAIHub.Core/BattleAdvisorService.cs): soporta claves ES/EN (`reply`/`respuesta`/`status`), extrae la línea hablada si el modelo responde con `**Respuesta:**`, silencia la voz ante errores HTTP/red y exige JSON plano sin Markdown ni emojis.
- **Pack de Rome II `v0.9.0` (9 archivos Lua — mejoras #1, #4 y Nivel 2 en VM de batalla):**
  - [twai_r2_battle.lua](game-mods/rome2/twai_r2_battle.lua): guarda contra registro duplicado y deduplicación de 3 s por tipo de evento en `twai_rome2_battle.log`; añade `init_battle_vm()` y lectura segura de directivas en lista blanca (`twai_rome2_battle_directives.jsonl` → `twai_rome2_battle_acks.log`).
  - Nuevo [battle_script_header.lua](game-mods/rome2/battle_script_header.lua): passthrough vanilla intacto que ejecuta la **Sonda Nivel 2 dentro de la VM real de batalla** (`__lib_type_battle`) tras `Lib_Header`, donde vive `empire_battle` / `script_ai_planner`.
  - [twai_r2_diplomacy.lua](game-mods/rome2/twai_r2_diplomacy.lua) + [twai_r2_planner.lua](game-mods/rome2/twai_r2_planner.lua): seguimiento seguro de guerras activas (`wars` en `twai_rome2_state.json`) mediante `FactionLeaderDeclaresWar` / `FactionLeaderSignsPeaceTreaty` sin tocar `:model()`.
- **Resiliencia para modelos locales grandes / LM Link y modelos *thinking*:**
  - Timeout de [StudioController.cs](src/TWAIHub.Studio/StudioController.cs) ampliado de 15 s → 180 s (con 8–10 s solo para *health check* y carga de modelos); `MaxOutputTokens` ampliado (`900` diplomacia / `640` batalla), respaldo a `reasoning_content` y reintento automático (3 s / 6 s) ante reconexiones transitorias de LM Link (`No models loaded` / `Channel Error` / `502–504`) en [OpenAiCompatibleProvider.cs](src/TWAIHub.Providers/OpenAiCompatibleProvider.cs).
  - [MainWindow.xaml.cs](src/TWAIHub.Studio/MainWindow.xaml.cs): filtrado de ruido diplomático IA-contra-IA no relacionado, deduplicación de eventos de batalla (< 3 s) y escritura de directivas tácticas en `twai_rome2_battle_directives.jsonl`.

## 1.1.1 — 2026-12-23

- **Causa raíz definitiva de los 5 cierres `0xC0000005` en `Empire.Retail.dll` identificada y corregida** (`twai_rome2.pack` v0.8.0):
  - **Diagnóstico forense sobre los 5 volcado `.mdmp` y `Empire.Retail.dll`:** Creative Assembly sobrescribió en el motor Warscape 32-bit las funciones estándar de Lua `string.find` (`0x12D5BC0`) y `string.sub` (`0x12D5D80`) mediante `CA_LUA_WRAPPER`. Su `string.find` solo admite 2 o 3 argumentos (`str, substr [, start]`); al pasar el 4.º argumento estándar de Lua (`true` booleano) en `twai_r2_extender.lua` (`split_pipe`) y en `twai_rome2_bridge.lua` (`twai_load_feature_config`), `PopString` (`0x12D24B0`) detectaba `"Trying to retrieve type string, found type boolean"` y marcaba **`CA_LUA_WRAPPER->ok = 0` de forma permanente** en toda la VM Lua. Esto hacía que la siguiente llamada nativa de CA (`conditions.SlotIsLocal`, `conditions.FactionIsLocal`, `save_named_value` o `conditions.IsComponentType` al pulsar cualquier botón de campaña en el menú principal) saltase `PopContext`, dejase `context = NULL` y provocase un fallo de acceso `0xC0000005` en `0x0`.
  - **Corrección:** sustituidas **todas** las llamadas a `string.find` y `string.sub` en `game-mods/rome2/*.lua` por `string.match` y `string.gmatch` estándar de Lua 5.1 (no sobrescritas por `Empire.Retail.dll`). Eliminado el hook inexistente `NegativeDiplomaticEvent` en `twai_r2_diplomacy.lua` (6/6 eventos verificados contra `data_rome2.pack\lua_scripts\events.lua`).
  - **Regresión bloqueada:** `Rome2AllVariantsVerificationTests.StaticAuditOfAllEightRome2LuaFilesBlocksKnownCrashAndUnsafePatterns` prohíbe ahora explícitamente `string.find(` y `string.sub(` en todos los scripts Lua de Rome II.

## 1.1.0 — 2026-12-23

- **Estabilidad definitiva en fin de turno y verificación de las 7 variantes de Total War: Rome II** (`twai_rome2.pack` v0.7.0):
  - **Causa raíz corregida:** verificado contra `export_ancillaries.lua` y `export_advice.lua` de `data_rome2.pack` que `FactionLeaderDeclaresWar` y `FactionLeaderSignsPeaceTreaty` NO exponen `context:target()` en Rome II. Se eliminaron todas las llamadas a `context:target()`, `:model()` y `:lines()`; `SettlementOccupied` usa `ch:has_region()` / `ch:region():name()`, y todos los callbacks en `events.*` devuelven `return false;`. Añadido soporte a `NegativeDiplomaticEvent`.
  - **Checkboxes integrados de los 4 mods + Batallas (`ModFeaturesConfig`):** nuevos checkboxes en **Juegos y Staging** de `TWAIHub.Studio` (Mapa espacial y Planificador, Puente bidireccional y ACKs, Diplomacia viva/Buzón/Promesas, Consola sandbox segura, Módulo de Batallas) sincronizados en vivo tanto con `DiplomacyOrchestrator` / `StudioController` como con el juego vía `twai_rome2_config.txt` (sin reinstalar el `.pack`).
  - **Botones filtrados estrictamente por juego:** `Comprobar Attila TWASE` solo se muestra al seleccionar `Attila`; los controles de Rome II solo al seleccionar `Rome2`.
  - **Verificación integral (`Rome2AllVariantsVerificationTests.cs`):** auditoría estática de los 8 archivos Lua + validación de las **7 variantes oficiales de Rome II** (`main_rome`, `main_emperor`, `main_3c`, `main_gaul`, `main_greek`, `main_invasion`, `main_punic`) con **0 colisiones** contra los `.pack` reales instalados. **58/58 pruebas correctas**, 0 errores, 0 advertencias.

## 1.0.0 — 2026-12-23

- **Modo Batallas (Niveles 1–3) + Sonda técnica Nivel 2** (`twai_rome2.pack` v0.6.0, **8 archivos Lua**):
  - Nuevo [twai_r2_battle.lua](game-mods/rome2/twai_r2_battle.lua): captura en tiempo real 13 eventos verificados de `events.lua` (`PreBattle`, `BattleDeploymentPhaseCommenced`, `BattleConflictPhaseCommenced`, `BattleUnitRouts` con cooldown de 15 s, `BattleCommandingUnitRouts`, asedios, navales, `BattleCompleted`...) en `twai_rome2_battle.log` y ejecuta la **Sonda Nivel 2** (`twai_rome2_battle_probe.json`) inspeccionando `empire_battle`, `battle_manager` y `script_ai_planner`.
  - Arreglo de estabilidad en *César en las Galias* (`Escape` en cutscene de intro): [campaign_script_header.lua](game-mods/rome2/campaign_script_header.lua) vuelve a ser un passthrough vanilla limpio sin ejecutar hooks antes de `Setup_Campaign`; el puente se adjunta únicamente desde `all_scripted.lua` y `events.*`.
  - Nuevo [BattleAdvisorService.cs](src/TWAIHub.Core/BattleAdvisorService.cs) + [BattleLogTailer.cs](src/TWAIHub.Adapters/BattleLogTailer.cs) + tabla SQLite `battle_debug_log`: genera arengas, directivas en lista blanca y crónicas post-batalla conectadas a `faction_memories` y `faction_inbox`.
- **Rol Aliada / Enemiga, Sigilo Nivel 3 y Voz seleccionable (Nivel 1):**
  - Selector **Campaña / Batallas** y **Rol IA (`Aliada` vs `Enemiga`)** en `TWAIHub.Studio`.
  - Nuevo [VoiceSynthesisService.cs](src/TWAIHub.Core/VoiceSynthesisService.cs): soporta **Sin voz**, **Síntesis nativa de Windows (SAPI)**, **Modelo IA local** (OpenAI-compatible `/v1/audio/speech`) y **Set de voz local** (`%LOCALAPPDATA%\TWAIHub\voices\`).
  - **Regla de sigilo Nivel 3:** cuando la IA es **Enemiga**, jamás habla en voz alta (para no delatar sus planes), pero registra todas las directivas en `battle_debug_log` para depuración y monitorización.
- **Cambio dinámico en vivo, Multifacción y Ventana de 2.º Monitor:**
  - Nuevo [DynamicFactionRouter.cs](src/TWAIHub.Core/DynamicFactionRouter.cs) + botón **Asignar facción en vivo**: permite cambiar en caliente a qué facción/personaje/rol se aplica la IA sin reiniciar el juego, y asignar múltiples facciones simultáneamente.
  - Nueva ventana compacta [BattleMonitorWindow.xaml](src/TWAIHub.Studio/BattleMonitorWindow.xaml) para segundo monitor (`Siempre visible` opcional y envío rápido de órdenes de Nivel 3).
  - Estudio técnico de viabilidad multifacción y multijugador: [docs/MULTIPLAYER_AND_MULTIFACTION.md](docs/MULTIPLAYER_AND_MULTIFACTION.md) / [docs/en/MULTIPLAYER_AND_MULTIFACTION.md](docs/en/MULTIPLAYER_AND_MULTIFACTION.md).
- **Verificación:** **7/7 proyectos OK en `bin\Release`, 0 errores, 0 advertencias, 54/54 pruebas correctas** (incluye `BattleAndMultiFactionTests.cs`).

## 0.9.0 — 2026-12-22

- **4 clones funcionales dedicados para Total War: Rome II** (pack Lua PFH4 `v0.5.0` + runtime C# [Rome2Clones.cs](src/TWAIHub.Adapters/Rome2Clones.cs)):
  - **Clon #1 (`twai_r2_planner.lua` + `Rome2SpatialAndPlanner`, patrón MIT `JosipTheorem/total-war-attila-llm-ai`):** recolecta `turn`, `treasury`, `regions`, `armyCount` y `wars` reales del motor Lua y los persiste en `twai_rome2_state.json`; construye mapas ASCII espaciales reales y hitos iniciales por campaña de Rome II.
  - **Clon #2 (`twai_r2_extender.lua` + `Rome2ExtenderBridge`, alternativa segura MIT a `rfuzzo/TWASE`):** transporte bidireccional sin DLLs externas con `twai_rome2_processed.txt`, `twai_rome2_acks.log`, `SendPingAsync`, `RequestSnapshotAsync`, `SendNotifyAsync` y chequeo de salud.
  - **Clon #3 (`twai_r2_diplomacy.lua` + `Rome2LivingDiplomacy`, sala limpia sin código cerrado):** hooks para `WorldCreated`, `FactionTurnStart`, `FactionLeaderDeclaresWar`, `FactionLeaderSignsPeaceTreaty`, `PositiveDiplomaticEvent`, `SettlementOccupied`, `BattleCompleted` y `FactionJoinsConfederation`; despachos proactivos usando el líder `soul.md` real de Rome II.
  - **Clon #4 (`twai_r2_console.lua` + `Rome2ConsulConsole`, sala limpia sin GPL-3.0):** consola segura con comandos `ping`, `snapshot`, `notify`, `r2state` (sin `loadstring`/`dofile`), además de los botones rápidos en `TWAIHub.Studio` y soporte CLI en `TWAIHub.Companion`.
- **Empaquetado e instalación verificada:** `twai_rome2.pack` v0.5.0 (**7 archivos Lua**, 25.362 B, SHA-256 `6B9A0EEBE3FCE12AF29E521B89672FF3912496BB28FF5886F86391B23820800C`) instalado en `<STEAM_LIBRARY>\steamapps\common\Total War Rome II\data` con respaldo SHA-256 en `%LOCALAPPDATA%\TWAIHub\backups\rome2`.
- **Verificación:** **7/7 proyectos OK en `bin\Release`, 0 errores, 0 advertencias, 50/50 pruebas correctas** (incluye la nueva suite `Rome2ClonesTests.cs`).

## 0.8.0 — 2026-12-22

- **Integración completa de extremo a extremo de las funcionalidades de los 4 mods** ([docs/INTEGRATION_PLAN_4MODS.md](docs/INTEGRATION_PLAN_4MODS.md)):
  - **Mod #1 (`JosipTheorem/total-war-attila-llm-ai`, MIT):** nuevo [SpatialContextExtractor.cs](src/TWAIHub.Core/SpatialContextExtractor.cs) que sintetiza un mapa ASCII con niebla de guerra inyectado automáticamente por `DiplomacyOrchestrator` en `request.SpatialSummary`. Además, el orquestador crea automáticamente el `StrategicPlan` inicial en SQLite y dispara replanificación urgente en **ES y EN**.
  - **Mod #2 (`rfuzzo/TWASE`, MIT):** nuevo [AttilaTwaseCommandWriter.cs](src/TWAIHub.Adapters/AttilaTwaseCommandWriter.cs) (cola JSONL idempotente de sobres `TwaseActionEnvelope` + lectura de ACKs, sin DLLs externas), flag CLI `--check-twase <dir>` y botón **Comprobar Attila TWASE** en `TWAIHub.Studio`.
  - **Mod #3 (*Living Diplomacy*, sala limpia mejorada):** `DiplomacyOrchestrator` ejecuta ahora `EvaluateExpirations(...)` en cada turno (`Active → Fulfilled`), detecta rupturas tanto en **ES** (`Guerra declarada`) como en **EN** (`War declared`) y cuando la acción aprobada es `declare_war`. Nuevo botón **Marcar todo leído** y vista de **Planes estratégicos** en el panel **Buzón y Promesas**.
  - **Mod #4 (`ConsulScriptum`, sala limpia mejorada):** `SafeCampaignConsole` ampliada con `plan review <faccion> <postura> <objetivo>`, `read <id>`, `soul <leaderId>`, `history [n]`, validación estricta de identificadores y bloqueo explícito de `loadstring`/`dofile`/`eval`/`exec`/`require`. Barra de botones rápidos añadida en `TWAIHub.Studio`.
- **Verificación:** **7/7 proyectos OK en `bin\Release`, 0 errores, 0 advertencias, 48/48 pruebas correctas** (incluye la nueva suite `FourModsIntegrationTests.cs`).

## 0.7.0 — 2026-12-22

- **Perfiles `soul.md` documentados + 5ª opción de rasgo específico por personaje:**
  - Nuevo [LeaderSoulCatalog.cs](src/TWAIHub.Core/LeaderSoulCatalog.cs): los 95 líderes históricos/canónicos de los 6 juegos incorporan campos estilo `soul.md` en ES/EN (`SourceBasis`, `VoiceStyle`, `RedLines`) basados en **fuentes históricas reales** (Polibio, Tito Livio, Plutarco, César *De Bello Gallico*, Tácito, *Res Gestae*, *Historia Augusta*, Procopio, Prisco, Eginardo, *Shinchō Kōki*, *Kōyō Gunkan*, *Sanguozhi*, Homero, tablillas de Hattusa, Medinet Habu...) o **lore oficial** (*Warhammer Fantasy* Army Books / novelas).
  - `FactionPersonaRegistry.GetStrategyOptionsForLeader`: devuelve exactamente **5 opciones** al seleccionar un personaje: **`★ <rasgo propio del personaje>`** (seleccionado por defecto) + las **4 estrategias base** (`pragmatic_diplomat`, `proud_expansionist`, `cautious_guardian`, `mercantile_hegemon`), siempre modificable por el usuario.
  - Nuevo visor modal **Ver soul.md** en `TWAIHub.Studio` con botón de copia al portapapeles.
- **Sincronización bidireccional Líder ↔ Facción y maquetación en 3 columnas:**
  - Cambiar `Facción objetivo` actualiza `Líder / Personaje` y activa su `★` rasgo propio; cambiar `Líder / Personaje` sincroniza automáticamente `Facción objetivo` en la campaña activa.
  - La fila `Facción objetivo | Líder / Personaje | Estrategia general` pasó de `WrapPanel` a `Grid` de 3 columnas iguales (`*`).
- **Lanzamiento directo del juego desde `TWAIHub.Studio`:**
  - Nuevo [GameLauncher.cs](src/TWAIHub.Adapters/GameLauncher.cs) (`steam://rungameid/<AppId>` o `.exe` local) con detección de instancia en ejecución.
  - Botón **▶ Iniciar juego** en el Hero Banner con casilla **Iniciar puente antes** (activada por defecto en Rome II para capturar los eventos desde el inicio de la sesión).
- **Verificación:** **7/7 proyectos OK en `bin\Release`, 0 errores, 0 advertencias, 44/44 pruebas correctas**.

## 0.6.0 — 2026-12-22

- **Catálogo ampliado de DLCs/campañas, facciones, líderes históricos y estrategias combinables (bilingüe ES/EN):**
  - **4 estrategias generales** combinables (`FactionPersonaKind.StrategyArchetype`): `pragmatic_diplomat` (Diplomático pragmático), `proud_expansionist` (Expansionista orgulloso), `cautious_guardian` (Guardián cauteloso) y nueva `mercantile_hegemon` (Hegemón comercial).
  - **Personalidades históricas/canónicas** ([HistoricalLeaderPersonas.cs](src/TWAIHub.Core/HistoricalLeaderPersonas.cs)): **100 entradas totales** en `FactionPersonaRegistry` cubriendo los 6 juegos y sus campañas/DLCs (p. ej. Karl Franz, Elspeth, Malakai, Katarin, Miao Ying, Settra, Skarbrand, Aureliano, Zenobia, Julio César, Vercingétorix, Aníbal, Cleopatra, Oda Nobunaga, Takeda Shingen, Tokugawa Ieyasu, Atila, Belisario, Carlomagno, Abderramán I, Cao Cao, Liu Bei, Lü Bu, Aquiles, Héctor, Odiseo, Ramsés, Suppiluliuma II...).
  - **Composición de prompt** (`FactionPersonaRegistry.ComposePrompt`): combina la personalidad del líder/personaje **+** la estrategia general elegida (o recomendada por defecto) sin duplicados en ES y EN.
  - **Catálogo por juego y DLC** ([GameCampaignCatalog.cs](src/TWAIHub.Adapters/GameCampaignCatalog.cs) + [GameCatalog.cs](src/TWAIHub.Adapters/GameCatalog.cs)): campañas base y DLCs oficiales para los 6 juegos (Warhammer III, Rome II [7 campañas], Shogun 2 [3], Attila [3], Three Kingdoms [7], Troy/Pharaoh [2]), con facciones exactas mapeadas a su líder y estrategia recomendada.
  - **`TWAIHub.Studio` v0.6.0:** selector de **DLC / Campaña** en la barra lateral, badge de campaña en el Hero Banner, selectores en cascada **Facción → Líder / Personaje → Estrategia general** (auto-selección histórica editable por el usuario), vista previa en vivo del perfil combinado y persistencia en `studio-settings.json`.
  - **`TWAIHub.Companion` CLI:** nuevos flags `--list-campaigns`, `--list-factions`, `--list-strategies` y `--strategy <id>`.
  - **Pruebas:** `CatalogAndPersonaTests` (**43/43 correctas**, 0 errores, 0 advertencias).

## 0.5.0 — 2026-12-22

- **Módulos inspirados/atribuidos (MIT) e implementaciones limpias mejoradas (sin GPL ni código cerrado):**
  - `SpatialAsciiMapBuilder` (**MIT**, patrón `JosipTheorem/total-war-attila-llm-ai`): mapa táctico/estratégico ASCII compacto con niebla de guerra (ES/EN).
  - `StrategicPlanner` (**MIT**, patrón `JosipTheorem/total-war-attila-llm-ai`): planes multiturno persistidos en SQLite (`strategic_plans`) con revisión periódica y replanificación automática ante eventos urgentes.
  - `TwaseBridgeContract` (**MIT**, objetivo `rfuzzo/TWASE`): detector y sobres JSON compatibles para *Total War: Attila* (sin DLLs externas incluidas).
  - `DiplomacyNarrativeService` (implementación propia en sala limpia, mejorada): **buzón proactivo** (`faction_inbox`), informes de corte, **seguimiento de promesas** (`diplomatic_promises`) y detección automática de rupturas en guerras.
  - `SafeCampaignConsole` (implementación propia en sala limpia, mejorada): consola sandbox con comandos en lista blanca (`status`, `map`, `events`, `acks`, `inbox`, `promises`, `promise`, `break`, `plan`, `war`, `trade`, `peace`, `alliance`, `gift`), **sin `eval` Lua arbitrario**, historial en SQLite (`console_history`) y flag CLI `--console-cmd`.
  - Nuevas secciones en `TWAIHub.Studio`: **Buzón y Promesas** y **Consola Sandbox** (bilingües ES/EN, tema obsidiana y oro).

## 0.4.1 — 2026-12-22

- **Rediseño visual completo de `TWAIHub.Studio`:**
  - Nuevo diccionario de tema [Theme.xaml](src/TWAIHub.Studio/Theme.xaml) (obsidiana `#0B0E14`, tarjetas `#151C27`, acento bronce/oro antiguo `#D4AF6A`, tipografías `Palatino Linotype` / `Segoe UI Variable Display` / `Cascadia Mono`).
  - Navegación lateral moderna con indicador dorado y selector rápido de juego + indicador **Solo un jugador** y botón **ES / EN**.
  - **6 banners artísticos panorámicos (16:9)** generados y embebidos como recursos en `src/TWAIHub.Studio/Assets/Banners/` (`warhammer3.jpg`, `rome2.jpg`, `shogun2.jpg`, `attila.jpg`, `threekingdoms.jpg`, `troypharaoh.jpg`) que cambian dinámicamente con el juego seleccionado.
  - Botón **Iniciar / Detener puente Rome II** integrado en la interfaz, usando dinámicamente el proveedor, modelo, personalidad e idioma activos del launcher.

## 0.4.0 — 2026-12-22

- **Integración bidireccional real en vivo con Total War: Rome II** (`v0.4.0`):
  - Confirmado en partida real (*Empire Divided*): `twai_rome2.pack` aceptado en `mods.log.txt`, **`io_open=true`**, `BRIDGE_READY listeners=6` y 6/6 eventos JSON v1 válidos en `twai_rome2_events.log`.
  - [twai_rome2_bridge.lua](game-mods/rome2/twai_rome2_bridge.lua): turno real vía `model():turn_number()`, inferencia de campaña, contexto con tesoro y número de regiones, deduplicación por turno y ejecución segura de comandos `ACTION|...` desde `twai_rome2_commands.jsonl` (sin `loadstring`/`dofile`) con `twai_rome2_processed.txt` y `twai_rome2_acks.log`.
  - [Rome2CommandWriter.cs](src/TWAIHub.Adapters/Rome2CommandWriter.cs) + flags CLI `--rome2-game-dir` y `--process-once`.
  - Corrección en `DiplomacyOrchestrator`: `HttpClient.Timeout` ahora devuelve `BridgeStatus.Error` (`TIMEOUT`) y audita en SQLite sin cerrar el proceso. Timeout por defecto ampliado a 60 s.
  - **Prueba en vivo verificada:** evento real `r2-t1-1` (`3c_palmyra`) → LM Studio (modelo local) → SQLite (`twaihub.db`) → `twai_rome2_commands.jsonl` (`Procesados 1 evento(s).`, 48,6 s).
  - `scripts/Verify.ps1`: **7/7 proyectos OK, 0 errores, 0 advertencias, 35/35 pruebas correctas**.

## 0.3.0 — 2026-12-22

- Integración completa para **Total War: Rome II** verificada contra los `.pack` reales de `<STEAM_LIBRARY>\steamapps\common\Total War Rome II\data`:
  - `Pfh4PackFile`: lector y escritor **PFH4** exacto byte a byte (verificado contra `boot.pack`, `invasion.pack` y `data_rome2.pack`).
  - `game-mods/rome2/campaign_script_header.lua` + `twai_rome2_bridge.lua`: gancho `pcall` compatible con todas las campañas, usa **`out.ting(...)`** (API real de Rome II), eventos verificados de `events.lua`, salida dual a `twai_rome2_events.log` y bloqueo multijugador.
  - `Rome2ModInstaller`: generación, verificación PFH4, instalación en `data/` + `user.script.txt` (UTF-16 LE BOM) y restauración exacta con respaldo SHA-256 (impide instalar si `Rome2.exe` está abierto).
  - Nuevos comandos CLI (`--pack-rome2`, `--install-rome2`, `--uninstall-rome2`) y botones en `TWAIHub.Studio` (pestaña **Juegos y Staging**).
  - Suite `Rome2IntegrationTests` (lectura de packs reales en solo lectura, instalación/restauración aislada byte a byte y flujo E2E `twai_rome2_events.log` → `ScriptLogTailer` → `FileMailboxBridge` → `DiplomacyOrchestrator` → SQLite).

## 0.2.1 — 2026-12-22

- **`TWAIHub.Studio`:**
  - URLs editables y persistidas (`%LOCALAPPDATA%\TWAIHub\studio-settings.json`) para `Ollama` y `LM Studio` con validación `http://`/`https://`.
  - Selector de modelos desplegable (`ComboBox` editable + botón `↻`) con **carga automática** al iniciar, al cambiar de proveedor y al guardar URLs.
  - Filtrado estricto por juego (`GameCatalog`): al elegir un juego solo aparecen sus **personalidades** (más las universales), sus **facciones** (reset automático al cambiar de juego) y el resumen de sus **acciones/modo soportados**.
  - Mejora de contraste visual en pestañas y desplegables.
- Nuevas pruebas unitarias para `GameCatalog` y validación de URLs locales en `ProviderFactory`.

## 0.2.0 — 2026-12-22

- Persistencia real **SQLite** sin dependencias externas vía `winsqlite3.dll` (`SqliteMemoryStore`: memoria de facciones, auditoría redactada y consumo de tokens por campaña).
- Almacén real **Windows Credential Manager** vía `advapi32.dll` (`WindowsCredentialStore` + `CompositeApiKeyStore`, sin secretos en disco).
- `TokenBudgetTracker` (límite por turno y por campaña) y `FactionPersonaRegistry` (6 arquetipos bilingües ES/EN persistibles en JSON).
- `ScriptLogTailer` (lectura incremental, líneas parciales y rotación de `script_log_*.txt`), `GameInstallationDetector` (`libraryfolders.vdf` solo lectura + ruta manual), `ModProfileManager` y `ModStagingExporter` (manifiesto SHA-256 listo para RPFM).
- Expansión de adaptadores y plantillas Lua a **6 juegos**: `Warhammer3`, `Rome2`, `Shogun2`, `Attila` (TWASE MIT), `ThreeKingdoms`, `TroyPharaoh`.
- Aplicación de escritorio **`TWAIHub.Studio`** (WPF `net10.0-windows`, selector ES/EN en vivo) y lanzador `Abrir-TWAIHub.cmd`.
- CLI `TWAIHub.Companion` ampliado (`--detect-games`, `--list-personas`, `--set-key`/`--delete-key`, `--export-staging`, `--db`, `--tail-log`, `--persona`, `--budget-tokens`).
- Documentación de pruebas [docs/TESTING.md](docs/TESTING.md) / [docs/en/TESTING.md](docs/en/TESTING.md).

## 0.1.0 — 2026-12-22

- Soporte bilingüe completo **ES / EN** en código (`ContentLanguage`, prompts de sistema/usuario, errores de orquestación, CLI `--lang es|en`) y documentación (`*.en.md` y `docs/en/`).

- Creación del repositorio independiente `TW-AI-Hub` (Proyecto B).
- Auditoría de licencias documentada en `THIRD_PARTY_NOTICES.md` (reutilización de contratos NTWR propios; atribución MIT a `JosipTheorem/total-war-attila-llm-ai` y `rfuzzo/TWASE`; exclusión de código GPL-3.0 y cerrado).
- Implementación de `TWAIHub.Contracts` (contratos de IA, protocolo de puente JSON v1 y contratos de adaptadores de juego).
- Implementación de `TWAIHub.Core` (`ModelRouter` con consentimiento cloud explícito, `ProposalIntegrity`, `SecretRedactor`, `CampaignMemoryStore`, `CampaignContextFormatter` y `DiplomacyOrchestrator` con bloqueo multijugador).
- Implementación de `TWAIHub.Providers` (`Ollama`, `LM Studio` / compatible OpenAI, `OpenAI API`, `Google Gemini API`, `Anthropic API`) con soporte de streaming, cancelación y manejo de errores HTTP.
- Implementación de `TWAIHub.Adapters` (`FileMailboxBridge`, `Warhammer3Adapter`, `Rome2Adapter`, `Shogun2Adapter`).
- Implementación de `TWAIHub.Companion` (CLI con `--selftest`, `--list-models`, `--health` y procesamiento de buzón).
- Plantillas iniciales de integración en `game-mods/` para Warhammer III, Rome II y Shogun 2.
- Suite de pruebas `TWAIHub.Tests` ejecutada offline con servidores HTTP simulados.
