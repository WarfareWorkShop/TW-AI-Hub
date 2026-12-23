[English](STATUS.en.md) | **Español**

# Estado de Proyecto B — TW-AI-Hub (v1.2.0-beta)

- **Fecha:** 23 de diciembre de 2026
- **Directorio:** `<REPO_ROOT>` (repositorio independiente, 100 % portable sin rutas locales fijas, licencia [MIT](LICENSE)).
- **Compilación Release (SDK .NET 10.0.405 offline):** **7/7 proyectos OK en `bin\Release`, 0 errores, 0 advertencias**.
  - **Estabilidad Rome II 100 % resuelta:** verificado en vivo en campaña (*César en las Galias* turno 3+, 3/3 `PONG` ACKs) y en batallas sin cierres ni duplicados.
  - **Cobertura completa de facciones de Rome II:** **78/78 facciones jugables** verificadas contra los `.pack` oficiales en las 7 campañas + todos los DLCs/FLCs, respaldadas por **114 perfiles `soul.md`** bilingües.
  - **Modo Batallas 3 Niveles + Nivel 2 real en VM de batalla (`v1.2.0-beta`, patrón MIT `twaitwai/TWAI-Rome2_Battle-AI`):** `twai_r2_battle_vm.lua` se registra automáticamente en batallas de campaña (`add_custom_battlefield`) y personalizadas (`UICreated("Battle UI")`), exporta telemetría real (`twai_rome2_battle_state.json`) cada 2,5 s, y ejecuta directivas tácticas (`HOLD_LINE`, `PROTECT_GENERAL`, `FLANK_LEFT`, `FLANK_RIGHT`, `PRESS_CENTER`, `SKIRMISH`, `WITHDRAW_REFORM`, `RELEASE_AI`) en ejércitos de IA, con 6.º checkbox independiente `Control Táctico Batalla N2 (VM Real, MIT)` (`battle_l2=1|0`).
  - **Voz TTS limpia + pureza de idioma + contexto real (`v1.1.3-beta`):** icono circular propio en `TWAIHub.Studio.exe`, `SanitizeForSpeech` sin Markdown/JSON/emojis, eventos de batalla/campaña localizados al idioma elegido para evitar mezcla ES/EN, inyección automática de `twai_rome2_state.json`, reintentos automáticos ante reconexión LM Link y acciones completas (`propose_non_aggression`, `defensive alliance`).
- **Pack instalado en Total War: Rome II:**
  - `twai_rome2.pack` **v1.2.0-beta** (**8 archivos Lua** no destructivos, compatible con overhauls, incluye `twaihub\twai_r2_battle_vm.lua`, SHA-256 `2F38667531D896D861AF3DF3F88A47BB0CD9A1FD3914C86E7E39B1AF9A577B55`) instalado en `<STEAM_LIBRARY>\steamapps\common\Total War Rome II\data` con respaldo SHA-256 en `%LOCALAPPDATA%\TWAIHub\backups\rome2`.
- **Pruebas automatizadas:** **62/62 correctas** + **5/5 en vivo** contra los packs reales de Rome II (auditoría estática Lua prohibiendo `string.find(`/`string.sub(`, 78/78 facciones jugables, detector de overhauls y 0 colisiones contra las 7 variantes oficiales).
- **Publicado en 4 plataformas:** GitHub (`WarfareWorkShop/TW-AI-Hub`), Steam Workshop (`id=3861646032`), ModDB y Ko-fi (`ko-fi.com/warfareworkshop`).
- **Licencias y créditos:** licencia [MIT](LICENSE) y atribuciones **MIT** registradas en [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) para `JosipTheorem/total-war-attila-llm-ai` y `rfuzzo/TWASE`. Implementaciones propias en sala limpia y mejoradas para **Buzón y Promesas** (`DiplomacyNarrativeService`) y **Consola Sandbox** (`SafeCampaignConsole`), sin copiar código GPL-3.0 (`ConsulScriptum`) ni cerrado (*Living Diplomacy*).
- **Siguiente paso:**
  - Empaquetado público autocontenido (`TW-AI-Hub-v1.1.3-beta-win-x64.zip` + `.sha256` + `twai_rome2.pack`) para publicación.
  - Pruebas en vivo para `Warhammer III`, `Shogun 2`, `Attila + TWASE`, `Three Kingdoms` y `Troy/Pharaoh` cuando estén instalados.
