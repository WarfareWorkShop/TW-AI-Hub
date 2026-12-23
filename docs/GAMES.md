[English](en/GAMES.md) | **Español**

# Matriz de viabilidad y adaptadores por juego

| Juego | `GameId` | Arquitectura / Lua | Viabilidad | Canal de integración previsto | Alcance MVP |
|---|---|---|---|---|---|
| **Total War: Warhammer III** | `warhammer3` | Warscape 64-bit, Lua 5.1 amplio | **Alta** | `.pack` Lua + `out()` / buzón externo (pendiente de prueba en juego) | Diplomacia natural, memoria, eventos y propuestas de tratado. |
| **Total War: Rome II** | `rome2` | Warscape 32-bit, `episodicscripting` | **Media-Alta** | `.pack` Lua con listeners + log/extender externo | Diplomacia narrativa, eventos y propuestas básicas. |
| **Total War: Shogun 2** | `shogun2` | Warscape 32-bit (transición) | **Media-Baja** | Modo compañero/consejero vía logs/resumen externo | Crónica, asesor estratégico y diplomacia narrativa (sin acciones autónomas profundas). |
| *Total War: Attila* | `Attila` | Warscape 32-bit + **TWASE** (MIT) | **Alta técnica** | Adaptador + plantilla Lua (`TWASE` MIT) — pendiente en juego | Diplomacia, memoria y eventos (sin copiar código externo). |
| *Three Kingdoms* | `ThreeKingdoms` | Warscape 64-bit | **Alta** | Adaptador + plantilla Lua — pendiente en juego | Diplomacia y personalidad de señores de la guerra. |
| *Troy / Pharaoh* | `TroyPharaoh` | Warscape 64-bit | **Alta** | Adaptador + plantilla Lua — pendiente en juego | Diplomacia y narrativa multiturno. |
| *Napoleon / Empire* *(fuera de alcance)* | — | Warscape 32-bit temprano | **Baja** | Solo asesor externo | Proyecto aparte (NTWR). |

*Estado honesto:* Los **6 adaptadores** (`Warhammer3`, `Rome2`, `Shogun2`, `Attila`, `ThreeKingdoms`, `TroyPharaoh`) están implementados y probados a nivel de **contrato, protocolo y staging**. `Total War: Rome II` está verificado en vivo (campaña + batalla); el resto de títulos queda pendiente de prueba en instalaciones reales.
