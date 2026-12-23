**English** | [Español](../OVERHAUL_COMPATIBILITY.md)

# Overhaul Compatibility Guide — Total War: Rome II (`twai_rome2.pack`)

`twai_rome2.pack` is engineered from the ground up to be **non-destructive** and compatible with major *Total War: Rome II* overhauls:

- **0 `db\` tables modified** (never touches units, buildings, population, supply systems, diplomacy DB, or economy).
- **0 `campaigns\*\scripting.lua` overrides** (keeps custom campaign scripts from *Divide et Impera*, *Para Bellum*, *1100 AD*, etc. 100% intact).
- **0 vanilla header overrides** (`campaign_script_header.lua` and `battle_script_header.lua` are not packed).
- Contains only `lua_scripts\all_scripted.lua` + 7 isolated `twai_*` modules (`twaihub\twai_r2_battle_vm.lua` using its own unique `"twaihub"` key).

## Compatibility Matrix & Load Order

| Overhaul | Campaign & Diplomacy | Battle L1/L3 (Voice/Advisor) | Battle L2 (Live VM) | Recommended Load Order |
|---|---|---|---|---|
| **Divide et Impera (DeI)** | 100% compatible | 100% compatible | Compatible | Place `twai_rome2.pack` **above** DeI parts |
| **Para Bellum** | 100% compatible | 100% compatible | Compatible | Place `twai_rome2.pack` **above** Para Bellum |
| **Radious Total War** | 100% compatible | 100% compatible | Compatible | Place `twai_rome2.pack` near the top of Mod Manager |
| **Wars of the Gods (Ancient Wars)** | 100% compatible | 100% compatible | Compatible | Place `twai_rome2.pack` **above** Wars of the Gods |
| **1100 AD / Medieval Overhaul** | Compatible *(custom factions automatically use your general strategy)* | 100% compatible | Compatible | Place `twai_rome2.pack` near the top of Mod Manager |
| **TWAI — Battle AI Engine Overhaul** (`szecutor`) | 100% compatible | 100% compatible | **Disable L2 in TW-AI-Hub** | Uncheck **`Battle Tactical Control L2 (Live VM)`** in `TWAIHub.Studio` so TWAI handles unit micro without order conflicts |

## Automatic Detection in `TWAIHub.Studio`

Clicking **Detect installed games** under **Games & Staging** runs `Rome2OverhaulDetector` across `Total War Rome II\data` and `steamapps\workshop\content\214950`, listing detected overhauls along with exact load-order and Level 2 recommendations.
