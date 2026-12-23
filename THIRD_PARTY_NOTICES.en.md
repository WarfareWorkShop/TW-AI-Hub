**English** | [Español](THIRD_PARTY_NOTICES.md)

# Third-Party Notices & License Audit

This document accurately records which components and design patterns are reused, under which license, and which projects were **deliberately excluded** due to license incompatibility or closed source.

## 1. Reused First-Party Components

| Source | License / Status | What is reused |
|---|---|---|
| **NTWR (`proyecto/NTWR/ai-hub`)** — operator's private project | Operator-owned (unpublished) | Base AI contracts (`Capability`, `EnvironmentKind`, `Model`, `ProviderHealth`, `Generation`, `Usage`, `Response`, `Chunk`, `IAIProvider`, `Proposal`, `Approval`, `FileDigest`), `ModelRouter` filtering logic (local/cloud separation), and `ProposalIntegrity.Fingerprint` (SHA-256). |

*Note:* No file inside `proyecto/NTWR` was copied or modified. Reuse is implemented as a decoupled adaptation under the `TWAIHub.*` namespace.

## 2. External Open-Source Projects — Compatible Licenses (MIT)

### `JosipTheorem/total-war-attila-llm-ai`
- **Repository:** `https://github.com/JosipTheorem/total-war-attila-llm-ai`
- **Verified license:** **MIT License**
- **What is reused (architecture & v0.5.0 modules, with attribution):**
  - Campaign division of labor: generative AI handles high-level diplomacy/narrative decisions while native AI retains routine mechanics (taxes, skills, real-time battles).
  - **Fog-of-war ASCII spatial map** (`SpatialAsciiMapBuilder.cs`).
  - **Multi-turn strategic planner** with periodic reviews and urgent event-driven replanning (`StrategicPlanner.cs`, SQLite table `strategic_plans`).
  - Configurable per-faction personas (`FactionPersonaRegistry.cs`) and multi-turn memory.
- **Note:** no external binary DLLs or game assets are bundled.

### `rfuzzo/TWASE` (Total War: Attila Script Extender)
- **Repository:** `https://github.com/rfuzzo/TWASE`
- **Verified license:** **MIT License**
- **Use in v0.5.0:** integration contract and detector `TwaseBridgeContract.cs` for *Total War: Attila* (no third-party DLL binaries bundled; users install TWASE separately if playing Attila).

### `twaitwai/TWAI-Rome2_Battle-AI` (TWAI — Battle AI Engine Overhaul)
- **Repository:** `https://github.com/twaitwai/TWAI-Rome2_Battle-AI`
- **Verified license:** **MIT License**
- **Use in v1.2.0-beta (architecture pattern adapted in C# + Lua with attribution):**
  - Rome II real Battle Script VM entry-point pattern via `all_scripted.lua` (`UICreated("Campaign UI")` → `game:add_custom_battlefield(...)` for campaign battles, and `UICreated("Battle UI")` after `FrontEnd UI` for custom battles) plus `battle_manager:new(empire_battle:new())`, `unitcontroller`, and `alliance:create_ai_unit_planner()` usage in `game-mods/rome2/twai_r2_battle_vm.lua`.
- **Note:** native C# (`TWAIHub.Studio`) + Lua implementation with zero Python dependency, no `Claude Code CLI`, and no external precomputed map assets.

```text
MIT Attribution Notice:
Copyright belongs to the original authors of
JosipTheorem/total-war-attila-llm-ai, rfuzzo/TWASE, and
twaitwai/TWAI-Rome2_Battle-AI under their respective MIT Licenses.
```

## 3. Evaluated & EXCLUDED Projects (No Code or Assets Copied)

| Project | Reason for exclusion |
|---|---|
| **`bukowa/ConsulScriptum`** (`https://github.com/bukowa/ConsulScriptum`) | **GPL-3.0** license (strong copyleft). **No** code copied, linked, or derived. In v0.5.0 we provide our own clean-room, safer sandbox console (`SafeCampaignConsole.cs`: strictly whitelisted commands, zero arbitrary `eval`, SQLite history, bilingual ES/EN). |
| **`Living Diplomacy` / `Smart Factions: Living Diplomacy`** (AshleyAI / TimHammer / Player2) | **Closed source / proprietary**. **Not** decompiled, inspected, or reused in any way. In v0.5.0 we provide our own clean-room improved version (`DiplomacyNarrativeService.cs`, SQLite `faction_inbox` and `diplomatic_promises`: 100% local/BYOK, multi-game, bilingual ES/EN, with automatic oath-breach detection). |
| **Creative Assembly / SEGA game files** | Third-party intellectual property. No `.pack`, texture, audio, executable, or game data files are included. |

## 4. NuGet Build & Test Dependencies

- Only the test project (`tests/TWAIHub.Tests`) uses standard NuGet packages: `Microsoft.NET.Test.Sdk` (MIT), `xunit` (Apache-2.0), and `xunit.runner.visualstudio` (Apache-2.0).
- Production assemblies (`TWAIHub.Contracts`, `TWAIHub.Core`, `TWAIHub.Providers`, `TWAIHub.Adapters`, `TWAIHub.Companion`) depend exclusively on the **.NET 10** standard library.
