**English** | [Español](../INTEGRATION_PLAN_4MODS.md)

# 4-Mods Integration Plan (v0.8.0)

This document defines the technical plan, verified licenses, and acceptance criteria to integrate end-to-end capabilities inspired by the 4 evaluated mods into `TW-AI-Hub`, strictly honoring every license boundary.

| # | Project | License | Approach | Target State (v0.8.0) |
|---|---|---|---|---|
| 1 | `JosipTheorem/total-war-attila-llm-ai` | **MIT** | Architectural & module reuse with attribution | Live ASCII fog-of-war map injected by the orchestrator + auto-created and replanned SQLite `strategic_plans`. |
| 2 | `rfuzzo/TWASE` | **MIT** | Compatible bridge contract & writer (zero bundled DLLs) | `AttilaTwaseCommandWriter` (idempotent JSONL envelopes + ACKs) + CLI `--check-twase` + visibility in `TWAIHub.Studio`. |
| 3 | *Living Diplomacy* (Player2) | **Closed-source** | Clean-room improved implementation | Full promise lifecycle (`Active → Fulfilled/Broken` in ES/EN and on `declare_war`), proactive inbox, mark-as-read in UI and console. |
| 4 | `bukowa/ConsulScriptum` | **GPL-3.0** | Clean-room improved implementation | Extended `SafeCampaignConsole` (`plan review`, `read`, `soul`, `history`, `promises`), quick buttons + SQLite history in Studio, strict Lua `eval` block. |

## Execution Phases

1. **Mod #1 (MIT — `total-war-attila-llm-ai`):**
   - `SpatialContextExtractor`: builds a fog-of-war `SpatialSnapshot` from `BridgeRequest` context/regions and injects the ASCII grid into `request.SpatialSummary`.
   - `DiplomacyOrchestrator`: auto-creates an initial SQLite `StrategicPlan` when absent, flags urgent replans (ES & EN), and completes reviews cleanly.
2. **Mod #2 (MIT — `TWASE`):**
   - `AttilaTwaseCommandWriter`: idempotent JSONL writer for `TwaseActionEnvelope`, processed-ID tracking, and ACK reader.
   - CLI `--check-twase <attilaDir>` and live check from `TWAIHub.Studio` (**Games & Staging**).
3. **Mod #3 (Clean-room — *Living Diplomacy*):**
   - `DiplomacyOrchestrator`: invokes `EvaluateExpirations(...)` every turn and `EvaluateBreachesOnWar(...)` on both **ES** (`Guerra declarada`) and **EN** (`War declared`) contexts as well as when the approved action is `declare_war`.
   - `TWAIHub.Studio`: actions to **mark inbox messages read**, **create promises**, and inspect **active strategic plans**.
4. **Mod #4 (Clean-room — `ConsulScriptum`):**
   - `SafeCampaignConsole`: adds `plan review <faction> <stance> <objective>`, `read <inboxId>`, `soul [leaderId]`, and `history [n]`; strict faction-token sanitization and explicit rejection of `loadstring`/`dofile`/`os.execute`.
   - `TWAIHub.Studio`: quick-action buttons and **SQLite History** button inside **Sandbox Console**.
5. **End-to-End Verification:**
   - New `FourModsIntegrationTests.cs` covering all 4 integrated workflows.
   - Release build across **7/7 projects** into `bin\Release` (**0 errors, 0 warnings**).
   - CLI smoke tests: `--self-test`, `--check-twase`, and `--console-cmd`.
