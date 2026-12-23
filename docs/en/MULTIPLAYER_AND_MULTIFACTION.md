**English** | [Español](../MULTIPLAYER_AND_MULTIFACTION.md)

# Multi-Faction & Multiplayer Feasibility in TW-AI-Hub

This technical study evaluates which multi-faction and multiplayer workflows are safe in *Total War* (starting with *Rome II*) and which cause simulation desyncs.

## 1. Multi-Faction in Single-Player — **100% VIABLE (implemented in v1.0.0)**

In single-player campaigns and battles, the engine runs one local deterministic simulation. Therefore it is **completely safe** to:

- Assign distinct `soul.md` personas, strategies, providers/models, and **roles (`Ally` vs `Enemy`)** to **multiple factions simultaneously** (`DynamicFactionRouter`).
- Hot-swap which faction/character receives AI guidance **while already inside the game**, without restarting the bridge or the game.
- In battles, run an **Ally** advisor (optional speech enabled) and/or an **Enemy** commander (stealth directives without voice so the human player does not overhear enemy plans, while logging every decision to the debug monitor).

## 2. Multiplayer (Co-op / Head-to-Head) — Mode Breakdown

| Multiplayer Mode | Desync Risk | Practical Feasibility | Status in TW-AI-Hub |
|---|---|---|---|
| **Read-only: Local Advisor / Chronicler / Voice** (reads local events and advises without mutating game state) | **None (0%)** — never invokes `force_diplomacy`, `treasury_mod`, or `script_ai_planner` | **Viable** as a personal tactical/diplomatic advisor | Architecture ready; requires explicit read-only opt-in. |
| **Independent AI engine actions on each peer** | **Critical (~100% desync)** — independent LLM calls diverge in output and timing | **Not viable** | **Blocked by design** (`MULTIPLAYER_DISABLED`). |
| **Authoritative Host-Only LLM + Deterministic Relay** | **Low only if synchronized before turn/tick** | **Hard in Rome II** (Rome II Lua exposes no safe P2P mod transport). More feasible on modern 64-bit engines (WH3) via a shared companion relay where only the Host queries the LLM and broadcasts exact actions. | Future research (Phase 6). |

## 3. Operational Conclusion

1. **Today (v1.0.0):** ship **Dynamic Multi-Faction in Single-Player** (multiple factions with independent `soul.md`, Ally/Enemy roles, and hot-switching).
2. **Safe Multiplayer:** keep **all engine mutations blocked** in multiplayer to prevent desyncs, reserving read-only Advisor mode as the safe path for future MP testing.
