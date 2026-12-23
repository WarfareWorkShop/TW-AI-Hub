[English](STATUS.en.md) | **Español**

# Estado de Proyecto B — TW-AI-Hub (v1.1.3-beta)

- **Fecha:** 23 de diciembre de 2026
- **Directorio:** `<REPO_ROOT>` (repositorio independiente, 100 % portable sin rutas locales fijas, licencia [MIT](LICENSE)).
- **Compilación Release (SDK .NET 10.0.405 offline):** **7/7 proyectos OK en `bin\Release`, 0 errores, 0 advertencias**.
  - **Estabilidad Rome II 100 % resuelta:** verificado en vivo en campaña (*César en las Galias* turno 3+, 3/3 `PONG` ACKs) y en batallas sin cierres ni duplicados.
  - **Cobertura completa de facciones de Rome II:** **78/78 facciones jugables** verificadas contra los `.pack` oficiales en las 7 campañas + todos los DLCs/FLCs, respaldadas por **114 perfiles `soul.md`** bilingües.
  - **Modo Batallas 3 Niveles + Sonda Nivel 2 verificada (`twai_rome2_battle_probe.json` v0.9.0):** `ioOpen=true`, `hasConditions=true`, `hasEffect=true`, `hasEmpireBattle=false`, `hasScriptAiPlanner=false`. Nivel 1 (asesor en vivo + voz TTS limpia + ventana 2.º monitor) y Nivel 3 (rol Aliada/Enemiga + sigilo Enemiga + órdenes rápidas con `Enter` + escritura a `twai_rome2_battle_directives.jsonl` + `battle_debug_log`) están **100 % activos y verificados**; Nivel 2 de control táctico directo de `script_ai_planner` queda reservado a batallas históricas con script y títulos modernos (Warhammer III / Three Kingdoms).
  - **Voz TTS limpia + pureza de idioma + contexto real (`v1.1.3-beta`):** icono circular propio en `TWAIHub.Studio.exe`, `SanitizeForSpeech` sin Markdown/JSON/emojis, eventos de batalla/campaña localizados al idioma elegido para evitar mezcla ES/EN, inyección automática de `twai_rome2_state.json`, reintentos automáticos ante reconexión LM Link y acciones completas (`propose_non_aggression`, `defensive alliance`).
- **Pack instalado en Total War: Rome II:**
  - `twai_rome2.pack` **v0.9.0+** (**9 archivos Lua**, SHA-256 `E665608E7A6AB2E70A42C3DC8DAC7BA7BB600F6E556BD92920037B34407CA69B`) instalado en `<STEAM_LIBRARY>\steamapps\common\Total War Rome II\data` con respaldo SHA-256 en `%LOCALAPPDATA%\TWAIHub\backups\rome2`.
- **Pruebas automatizadas:** **60/60 correctas** + **2/2 en vivo** contra los packs reales de Rome II (auditoría estática de los 9 scripts Lua prohibiendo `string.find(`/`string.sub(`, 78/78 facciones jugables y 0 colisiones contra las 7 variantes oficiales).
- **Licencias y créditos:** licencia [MIT](LICENSE) y atribuciones **MIT** registradas en [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) para `JosipTheorem/total-war-attila-llm-ai` y `rfuzzo/TWASE`. Implementaciones propias en sala limpia y mejoradas para **Buzón y Promesas** (`DiplomacyNarrativeService`) y **Consola Sandbox** (`SafeCampaignConsole`), sin copiar código GPL-3.0 (`ConsulScriptum`) ni cerrado (*Living Diplomacy*).
- **Siguiente paso:**
  - Empaquetado público autocontenido (`TW-AI-Hub-v1.1.3-beta-win-x64.zip` + `.sha256` + `twai_rome2.pack`) para publicación.
  - Pruebas en vivo para `Warhammer III`, `Shogun 2`, `Attila + TWASE`, `Three Kingdoms` y `Troy/Pharaoh` cuando estén instalados.
