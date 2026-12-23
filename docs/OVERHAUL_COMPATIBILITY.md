[English](en/OVERHAUL_COMPATIBILITY.md) | **Español**

# Compatibilidad con Overhauls — Total War: Rome II (`twai_rome2.pack`)

`twai_rome2.pack` está diseñado desde la base para ser **no destructivo** y convivir sin conflictos con los grandes overhauls de *Total War: Rome II*:

- **0 tablas `db\` modificadas** (no toca unidades, edificios, población, suministros, diplomacia DB ni economía).
- **0 archivos `campaigns\*\scripting.lua` sobrescritos** (respeta intactos los scripts propios de *Divide et Impera*, *Para Bellum*, *1100 AD*, etc.).
- **0 cabeceras vanilla sobrescritas** (`campaign_script_header.lua` y `battle_script_header.lua` no se empaquetan).
- Solo incluye `lua_scripts\all_scripted.lua` + 7 módulos aislados `twai_*` (`twaihub\twai_r2_battle_vm.lua` con identificador único `"twaihub"`).

## Matriz de compatibilidad y orden de carga

| Overhaul | Campaña + Diplomacia | Batalla N1/N3 (Voz/Asesor) | Batalla N2 (VM Real) | Orden de carga recomendado |
|---|---|---|---|---|
| **Divide et Impera (DeI)** | 100 % compatible | 100 % compatible | Compatible | `twai_rome2.pack` **encima** de las partes de DeI |
| **Para Bellum** | 100 % compatible | 100 % compatible | Compatible | `twai_rome2.pack` **encima** de Para Bellum |
| **Radious Total War** | 100 % compatible | 100 % compatible | Compatible | `twai_rome2.pack` arriba en el Gestor de Mods |
| **Wars of the Gods (Ancient Wars)** | 100 % compatible | 100 % compatible | Compatible | `twai_rome2.pack` **encima** de Wars of the Gods |
| **1100 AD / Medieval Overhaul** | Compatible *(facciones propias usan tu estrategia general)* | 100 % compatible | Compatible | `twai_rome2.pack` arriba en el Gestor de Mods |
| **TWAI — Battle AI Engine Overhaul** (`szecutor`) | 100 % compatible | 100 % compatible | **Desactivar N2 en TW-AI-Hub** | Desmarca **`Control Táctico Batalla N2 (VM Real)`** en `TWAIHub.Studio` para que TWAI gestione la micro sin solaparse |

## Detección automática en `TWAIHub.Studio`

Al pulsar **Detectar juegos instalados** en la pestaña **Juegos y Staging**, `Rome2OverhaulDetector` inspecciona automáticamente `Total War Rome II\data` y `steamapps\workshop\content\214950` y te muestra los overhauls instalados junto con su recomendación exacta de orden de carga y Nivel 2.
