**English** | [Español](ESTADO.md)

# Project B Status — TW-AI-Hub (v1.1.3-beta)

- **Date:** December 23, 2026
- **Directory:** `<REPO_ROOT>` (standalone portable repository with zero hardcoded local drive paths, [MIT](LICENSE) license).
- **Release Build (offline .NET 10.0.405 SDK):** **7/7 projects OK in `bin\Release`, 0 errors, 0 warnings**.
  - **Rome II stability 100% resolved:** verified live in campaign (*Caesar in Gaul* turn 3+, 3/3 `PONG` ACKs) and battles with zero crashes and zero duplicate events.
  - **Full Rome II faction coverage:** **78/78 playable factions** verified against official `.pack` files across all 7 campaigns + all DLCs/FLCs, backed by **114 bilingual `soul.md` leader profiles**.
  - **3-Level Battle Mode + Live Level 2 Probe verdict (`twai_rome2_battle_probe.json` v0.9.0):** `ioOpen=true`, `hasConditions=true`, `hasEffect=true`, `hasEmpireBattle=false`, `hasScriptAiPlanner=false`. Level 1 (live advisor + sanitized TTS voice + 2nd-monitor window) and Level 3 (Ally/Enemy roles + covert Enemy stealth + `Enter`-submit staff orders + `twai_rome2_battle_directives.jsonl` + `battle_debug_log`) are **100% live and verified**; direct `script_ai_planner` Level 2 unit control applies to scripted historical battles and modern titles (Warhammer III / Three Kingdoms).
  - **Clean TTS + language purity + live state (`v1.1.3-beta`):** custom circular app icon on `TWAIHub.Studio.exe`, `SanitizeForSpeech` stripping Markdown/JSON/emojis, localized battle/campaign prompts eliminating ES/EN mixing, automatic `twai_rome2_state.json` prompt injection, transient LM Link retry, and full diplomacy actions (`propose_non_aggression`, `defensive alliance`).
- **Installed Total War: Rome II pack:**
  - `twai_rome2.pack` **v0.9.0+** (**9 Lua files**, SHA-256 `E665608E7A6AB2E70A42C3DC8DAC7BA7BB600F6E556BD92920037B34407CA69B`) installed to `<STEAM_LIBRARY>\steamapps\common\Total War Rome II\data` with SHA-256 backup in `%LOCALAPPDATA%\TWAIHub\backups\rome2`.
- **Automated Tests:** **60/60 passed** + **2/2 live** against real Rome II packs (static audit across all 9 Lua scripts forbidding `string.find(`/`string.sub(`, 78/78 playable factions, and 0 collisions against all 7 official variants).
- **Licenses & Credits:** [MIT](LICENSE) license and **MIT** attributions recorded in [THIRD_PARTY_NOTICES.en.md](THIRD_PARTY_NOTICES.en.md) for `JosipTheorem/total-war-attila-llm-ai` and `rfuzzo/TWASE`. Clean-room improved implementations for **Inbox & Promises** (`DiplomacyNarrativeService`) and **Sandbox Console** (`SafeCampaignConsole`), with zero GPL-3.0 (`ConsulScriptum`) or closed-source (*Living Diplomacy*) code copied.
- **Next Steps:**
  - Build public self-contained release package (`TW-AI-Hub-v1.1.3-beta-win-x64.zip` + `.sha256` + `twai_rome2.pack`).
  - Live in-game tests for `Warhammer III`, `Shogun 2`, `Attila + TWASE`, `Three Kingdoms`, and `Troy/Pharaoh` once installed.
