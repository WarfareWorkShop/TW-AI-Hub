[English](en/MULTIPLAYER_AND_MULTIFACTION.md) | **Español**

# Viabilidad de Multifacción y Multijugador en TW-AI-Hub

Este estudio técnico analiza qué escenarios multi-facción y multijugador son seguros en *Total War* (empezando por *Rome II*) y cuáles producen desincronización (*desync*) en el motor.

## 1. Multifacción en un jugador (Single-Player) — **100% VIABLE (implementado en v1.0.0)**

En una campaña o batalla de un jugador, el motor ejecuta una única simulación determinista local. Por tanto, **sí es totalmente seguro**:

- Asignar perfiles `soul.md`, estrategias, proveedores/modelos y **rol (`Aliada` vs `Enemiga`)** distintos a **múltiples facciones a la vez** (`DynamicFactionRouter`).
- Cambiar en caliente a qué facción/personaje se aplica la IA **mientras ya estás dentro de la partida**, sin cerrar el juego ni reiniciar el puente.
- En batallas, mantener una IA **aliada** (Estado Mayor con voz opcional) y/o una IA **enemiga** (órdenes tácticas sigilosas sin voz para no delatar su estrategia, pero registradas en el log de depuración).

## 2. Multijugador (Co-op / Cara a cara) — Análisis por modo

| Modo en Multijugador | Riesgo de desync | Viabilidad real | Estado en TW-AI-Hub |
|---|---|---|---|
| **Solo lectura: Consejero / Cronista / Voz local** (lee eventos del PC local y aconseja sin mutar el estado del juego) | **Nulo (0%)** — no llama a `force_diplomacy`, `treasury_mod` ni `script_ai_planner` | **Viable** como asistente personal del jugador local | Diseño preparado; requiere opt-in explícito para desactivar la guardia global en modo solo-lectura. |
| **Acciones de campaña / batalla ejecutadas por cada PC por separado** | **Crítico (~100% desync)** — dos llamadas a LLM generan respuestas o tiempos distintos | **Inviable** | **Bloqueado por diseño** (`MULTIPLAYER_DISABLED`). |
| **Multijugador autoritativo (Host-Only LLM + Relay determinista)** | **Bajo si el juego soporta sincronización** | **Complejo en Rome II** (Lua de Rome II no expone red P2P nativa segura para mods). Más viable en motores 64-bit modernos (WH3) mediante companion compartido donde solo el Host invoca al LLM y replica la acción exacta antes del paso de turno. | Investigación futura (Fase 6). |

## 3. Conclusión operativa

1. **Hoy (v1.0.0):** activar **Multifacción dinámica en Single-Player** (múltiples facciones con sus `soul.md`, rol Aliado/Enemigo y cambio en caliente).
2. **Multijugador seguro:** mantener **bloqueada toda mutación del motor** en campañas/batallas multijugador para impedir desyncs, dejando el **modo Consejero solo-lectura** como vía segura para futuros ensayos en MP.
