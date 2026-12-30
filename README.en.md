**English** | [Español](README.md)

# TW-AI-Hub — Universal Generative AI Framework for Total War

<p align="center"><a href="https://ko-fi.com/X8E02CYVBM"><img src="https://ko-fi.com/img/githubbutton_sm.svg" alt="Support Warfare WorkShop on Ko-fi"></a></p>

Open, independent project connecting single-player **Total War** campaigns and battles to **local** generative AI models (`Ollama`, `LM Studio`) and **cloud BYOK (Bring Your Own Key)** APIs (`OpenAI`, `Google Gemini`, `Anthropic`).

> **Current status (v1.2.0-beta):** Full **TW-AI-Hub** architecture: core engine, real **SQLite** (`winsqlite3.dll`), **Windows Credential Manager** (`advapi32.dll`), token budget tracker, **114 bilingual historical/canon `soul.md` leader profiles** + 4 base strategies (**78/78 playable Rome II factions** across all 7 campaigns and all DLCs/FLCs), **3-Level Battle Mode** (Level 1 live advisor + sanitized TTS voice + 2nd-monitor window, **Level 2 native Battle VM controller `twai_r2_battle_vm.lua`** with live `twai_rome2_battle_state.json` telemetry and `unitcontroller`/`ai_unit_planner` tactical orders [MIT pattern `twaitwai/TWAI-Rome2_Battle-AI`], Level 3 Ally/Enemy roles with covert Enemy stealth & staff orders), 6 live feature toggles (`twai_rome2_config.txt`), `ScriptLogTailer`, `BattleLogTailer`, read-only Steam detector, native PFH4 packager + `ModStagingExporter` (SHA-256), 5 HTTP providers with automatic LM Link reconnect retry, **6 game adapters** (`Warhammer3`, `Rome2`, `Shogun2`, `Attila`, `ThreeKingdoms`, `TroyPharaoh`), `TWAIHub.Companion` CLI, and WPF desktop app **`TWAIHub.Studio`** (`Abrir-TWAIHub.cmd`) with custom app icon. **Live in-game verification completed for Total War: Rome II**; remaining titles verified at contract and staging level.

## Game Priority Order

1. **Total War: Rome II** *(verified live — campaign + Level 1 & 3 battles + 78/78 factions)*
2. **Total War: Warhammer III** *(high feasibility — adapter, catalog, and starter Lua ready)*
3. **Total War: Shogun 2** *(medium-low feasibility — advisor/narrative mode)*
4. *Prepared expansions:* Attila (via TWASE, MIT), Three Kingdoms, Troy/Pharaoh.

## Quick Start (Total War: Rome II)

1. Launch `Abrir-TWAIHub.cmd` (or `TWAIHub.Studio.exe`).
2. Under **Providers & Keys**, point to your local server (`LM Studio` / `Ollama`, e.g. `http://127.0.0.1:1234/v1`) or enter your own cloud API key (BYOK).
3. Under **Games & Staging**, click **Detect installed games** → **Build Rome II .pack** → **Install Rome II mod** (creates a reversible SHA-256 backup in `%LOCALAPPDATA%\TWAIHub\backups\rome2\`).
4. Under **Diplomacy / Chat**, choose campaign/DLC, faction, `soul.md` leader, strategy, **Campaign / Battles** mode, **Ally / Enemy** role, and voice (Level 1), then click **▶ Launch game** (with **Start bridge first** checked).

## Legal & License Notice

- **Project license:** [MIT](LICENSE).
- **No consumer subscription reuse:** per OpenAI, Anthropic, and Google Terms of Service, only **official API keys (BYOK)** and **local models** are supported. No scraping, consumer OAuth, or session-cookie extraction is included.
- **No game files or API keys in the repository.**
- **Single-player only:** the orchestrator automatically blocks sessions flagged as multiplayer to prevent desyncs.
- See [THIRD_PARTY_NOTICES.en.md](THIRD_PARTY_NOTICES.en.md) for the verified license audit and credits (MIT: `JosipTheorem/total-war-attila-llm-ai`, `rfuzzo/TWASE`; zero GPL-3.0 or closed-source code).

## Project Layout

- `src/TWAIHub.Contracts`: shared AI contracts, JSON bridge protocol v1, feature toggles (`ModFeaturesConfig`), and game adapter interfaces.
- `src/TWAIHub.Core`: model router with separate cloud consent, SHA-256 integrity, secret redaction, SQLite memory, **114 `soul.md` profiles**, `BattleAdvisorService`, `VoiceSynthesisService` (with Markdown/JSON/emoji speech sanitizer), `DynamicFactionRouter`, `StrategicPlanner`, `DiplomacyNarrativeService`, and `SafeCampaignConsole`.
- `src/TWAIHub.Providers`: zero-dependency HTTP clients for `Ollama`, `LM Studio` (with automatic retry & `reasoning_content` fallback), `OpenAI API`, `Google Gemini API`, and `Anthropic API`, plus Windows Credential Manager storage.
- `src/TWAIHub.Adapters`: `FileMailboxBridge`, `ScriptLogTailer`, `BattleLogTailer`, native PFH4 packager (`Rome2PackBuilder` + `Rome2ModInstaller`), `Rome2Clones`, `GameCampaignCatalog`, and all **6 game adapters**.
- `src/TWAIHub.Companion`: CLI host supporting `--lang es|en`, `--self-test`, `--list-campaigns`, `--list-factions`, `--list-personas`, `--console-cmd`, and Rome II pack/install commands.
- `src/TWAIHub.Studio`: modern WPF app (obsidian & gold theme, custom icon, 6 panoramic banners, **Inbox & Promises**, **Sandbox Console**, and **2nd-monitor Battle Monitor**).
- `game-mods/`: Lua scripts (10 production files for Rome II including Level 2 `twai_r2_battle_vm.lua` + starter templates for other titles), zero game binaries or assets.
- `tests/TWAIHub.Tests`: **61 automated tests** (unit, mock HTTP contract, security/isolation, static audit of all 10 Lua scripts, Level 2 battle telemetry, and all 78 Rome II factions) + **5 live tests** against installed `.pack` files.

## Quick Verification (Offline)

```powershell
# Optional when building offline with a local NuGet cache:
$env:NUGET_PACKAGES = '<NUGET_CACHE_DIR>'
# Uses system dotnet 10, or pass a portable SDK via -Dotnet <path\to\dotnet.exe>:
./scripts/Verify.ps1
```

## Documentation

- [docs/en/ARCHITECTURE.md](docs/en/ARCHITECTURE.md) — 2-layer hybrid architecture, security, and Lua sandbox limits.
- [docs/en/PROTOCOL.md](docs/en/PROTOCOL.md) — local `v1` protocol between game and companion.
- [docs/en/PROVIDERS.md](docs/en/PROVIDERS.md) — local & BYOK provider configuration.
- [docs/en/GAMES.md](docs/en/GAMES.md) — feasibility matrix and realistic scope per game.
- [docs/en/OVERHAUL_COMPATIBILITY.md](docs/en/OVERHAUL_COMPATIBILITY.md) — overhaul compatibility matrix (DeI, Para Bellum, Radious, Wars of the Gods, 1100 AD, TWAI).
- [docs/en/INTEGRATION_PLAN_4MODS.md](docs/en/INTEGRATION_PLAN_4MODS.md) — verified integration plan for the 4 core modules (Spatial Map, Bridge/ACKs, Living Diplomacy, Sandbox Console).
- [docs/en/MULTIPLAYER_AND_MULTIFACTION.md](docs/en/MULTIPLAYER_AND_MULTIFACTION.md) — technical study on multi-faction routing and multiplayer limits.
- [docs/en/TESTING.md](docs/en/TESTING.md) — automated coverage and live testing.
- [game-mods/rome2/README.en.md](game-mods/rome2/README.en.md) — technical guide for `twai_rome2.pack` (9 Lua files).
- [CHANGELOG.en.md](CHANGELOG.en.md) — full version history.
- [THIRD_PARTY_NOTICES.en.md](THIRD_PARTY_NOTICES.en.md) — license audit and credits.
- [LICENSE](LICENSE) — MIT license.

## Support the Project (100% Free & Open Source)

TW-AI-Hub is and will always remain **100% free and open-source (MIT)** with zero paywalls. If you enjoy the mod and want to voluntarily support ongoing development and live testing for upcoming Total War titles (*Warhammer III*, *Attila*, *Three Kingdoms*, *Shogun 2*, *Troy/Pharaoh*):

- **Steam Workshop (Total War: Rome II `.pack`):** https://steamcommunity.com/sharedfiles/filedetails/?id=3861646032
- **ModDB:** https://www.moddb.com/mods/tw-ai-hub-generative-ai-mod-for-total-war
- **Ko-fi (W4rfare Workshop):** https://ko-fi.com/warfareworkshop

## Support Warfare WorkShop

If you find this project useful, consider buying me a coffee on Ko-fi. Your support helps me spend more time on development and testing.

<p align="center"><a href="https://ko-fi.com/X8E02CYVBM"><img src="https://ko-fi.com/img/githubbutton_sm.svg" alt="Support Warfare WorkShop on Ko-fi"></a></p>
