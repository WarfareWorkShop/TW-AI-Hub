**English** | [Español](ESTADO.md)

# Project B Status — TW-AI-Hub (v1.2.0-beta)

- **Date:** December 23, 2026
- **Directory:** `<REPO_ROOT>` (standalone portable repository with zero hardcoded local drive paths, [MIT](LICENSE) license).
- **Release Build (offline .NET 10.0.405 SDK):** **7/7 projects OK in `bin\Release`, 0 errors, 0 warnings**.
  - **Rome II stability 100% resolved:** verified live in campaign (*Caesar in Gaul* turn 3+, 3/3 `PONG` ACKs) and battles with zero crashes and zero duplicate events.
  - **Full Rome II faction coverage:** **78/78 playable factions** verified against official `.pack` files across all 7 campaigns + all DLCs/FLCs, backed by **114 bilingual `soul.md` leader profiles**.
  - **3-Level Battle Mode + Live Level 2 Battle VM Controller (`v1.2.0-beta`, MIT pattern `twaitwai/TWAI-Rome2_Battle-AI`):** `twai_r2_battle_vm.lua` auto-registers for campaign battles (`add_custom_battlefield`) and custom battles (`UICreated("Battle UI")`), exports live telemetry (`twai_rome2_battle_state.json`) every 2.5s, and executes tactical directives (`HOLD_LINE`, `PROTECT_GENERAL`, `FLANK_LEFT`, `FLANK_RIGHT`, `PRESS_CENTER`, `SKIRMISH`, `WITHDRAW_REFORM`, `RELEASE_AI`) on AI armies, with independent 6th toggle `Battle Tactical Control L2 (Live VM, MIT)` (`battle_l2=1|0`).
  - **Clean TTS + language purity + live state (`v1.1.3-beta`):** custom circular app icon on `TWAIHub.Studio.exe`, `SanitizeForSpeech` stripping Markdown/JSON/emojis, localized battle/campaign prompts eliminating ES/EN mixing, automatic `twai_rome2_state.json` prompt injection, transient LM Link retry, and full diplomacy actions (`propose_non_aggression`, `defensive alliance`).
- **Installed Total War: Rome II pack:**
  - `twai_rome2.pack` **v1.2.0-beta** (**8 overhaul-safe Lua files**, including `twaihub\twai_r2_battle_vm.lua`, SHA-256 `2F38667531D896D861AF3DF3F88A47BB0CD9A1FD3914C86E7E39B1AF9A577B55`) installed to `<STEAM_LIBRARY>\steamapps\common\Total War Rome II\data` with SHA-256 backup in `%LOCALAPPDATA%\TWAIHub\backups\rome2`.
- **Automated Tests:** **62/62 passed** + **5/5 live** against real Rome II packs (static Lua audit forbidding `string.find(`/`string.sub(`, 78/78 playable factions, overhaul detector, and 0 collisions against all 7 official variants).
- **Published across 4 platforms:** GitHub (`WarfareWorkShop/TW-AI-Hub`), Steam Workshop (`id=3861646032`), ModDB, and Ko-fi (`ko-fi.com/warfareworkshop`).
- **Licenses & Credits:** [MIT](LICENSE) license and **MIT** attributions recorded in [THIRD_PARTY_NOTICES.en.md](THIRD_PARTY_NOTICES.en.md) for `JosipTheorem/total-war-attila-llm-ai` and `rfuzzo/TWASE`. Clean-room improved implementations for **Inbox & Promises** (`DiplomacyNarrativeService`) and **Sandbox Console** (`SafeCampaignConsole`), with zero GPL-3.0 (`ConsulScriptum`) or closed-source (*Living Diplomacy*) code copied.
- **Next Steps:**
  - Build public self-contained release package (`TW-AI-Hub-v1.1.3-beta-win-x64.zip` + `.sha256` + `twai_rome2.pack`).
  - Live in-game tests for `Warhammer III`, `Shogun 2`, `Attila + TWASE`, `Three Kingdoms`, and `Troy/Pharaoh` once installed.
