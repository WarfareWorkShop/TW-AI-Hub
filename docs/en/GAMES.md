**English** | [Español](../GAMES.md)

# Game Feasibility Matrix & Adapters

| Game | `GameId` | Architecture / Lua | Feasibility | Planned Integration Channel | MVP Scope |
|---|---|---|---|---|---|
| **Total War: Warhammer III** | `Warhammer3` | Warscape 64-bit, rich Lua 5.1 | **High** | Lua `.pack` + `out()` / external mailbox (pending in-game test) | Natural-language diplomacy, memory, events, and treaty proposals. |
| **Total War: Rome II** | `Rome2` | Warscape 32-bit, `episodicscripting` | **Medium-High** | Lua `.pack` listeners + log/external extender | Narrative diplomacy, events, and basic proposals. |
| **Total War: Shogun 2** | `Shogun2` | Warscape 32-bit (transitional) | **Medium-Low** | Companion/advisor mode via logs or external summaries | Chronicle, strategic advisor, and assisted diplomacy (no deep autonomous actions). |
| *Total War: Attila* | `Attila` | Warscape 32-bit + **TWASE** (MIT) | **High (technical)** | Adapter + starter Lua (`TWASE` MIT) — pending in-game | Diplomacy, memory, and events (no external code copied). |
| *Three Kingdoms* | `ThreeKingdoms` | Warscape 64-bit | **High** | Adapter + starter Lua — pending in-game | Warlord diplomacy and personas. |
| *Troy / Pharaoh* | `TroyPharaoh` | Warscape 64-bit | **High** | Adapter + starter Lua — pending in-game | Multi-turn diplomacy and narrative. |
| *Napoleon / Empire* *(out of scope)* | — | Early Warscape 32-bit | **Low** | External advisor only | Separate project (NTWR). |

*Honest status:* All **6 adapters** (`Warhammer3`, `Rome2`, `Shogun2`, `Attila`, `ThreeKingdoms`, `TroyPharaoh`) are implemented and verified at the **contract, protocol, and staging level**. `Total War: Rome II` is verified live (campaign + battle); remaining titles are pending live testing on real installations.
