[English](en/INTEGRATION_PLAN_4MODS.md) | **Español**

# Plan de integración de los 4 mods (v0.8.0)

Este documento define el plan técnico, las licencias verificadas y los criterios de aceptación para integrar de extremo a extremo las funcionalidades de los 4 mods evaluados en `TW-AI-Hub`, respetando estrictamente cada licencia.

| # | Proyecto | Licencia | Estrategia | Estado objetivo (v0.8.0) |
|---|---|---|---|---|
| 1 | `JosipTheorem/total-war-attila-llm-ai` | **MIT** | Reutilización arquitectónica y de módulos con atribución | Mapa ASCII espacial real inyectado en el orquestador + auto-creación y replanificación multiturno de `strategic_plans` en SQLite. |
| 2 | `rfuzzo/TWASE` | **MIT** | Contrato y adaptador compatible (sin DLLs externas) | `AttilaTwaseCommandWriter` (JSONL idempotente + ACKs) + detección CLI `--check-twase` + estado visible en `TWAIHub.Studio`. |
| 3 | *Living Diplomacy* (Player2) | **Cerrada** | Implementación propia en sala limpia, mejorada | Ciclo completo de promesas (`Active → Fulfilled/Broken` en ES y EN y al proponer `declare_war`), buzón proactivo, marcado `Read` en UI y consola. |
| 4 | `bukowa/ConsulScriptum` | **GPL-3.0** | Implementación propia en sala limpia, mejorada | `SafeCampaignConsole` ampliada (`plan review`, `read`, `soul`, `history`, `promises`), botones rápidos + historial SQLite en Studio, bloqueo estricto de `eval` Lua. |

## Fases de ejecución

1. **Mod #1 (MIT — `total-war-attila-llm-ai`):**
   - `SpatialContextExtractor`: transforma metadatos del turno/regiones/tesoro de `BridgeRequest` en un `SpatialSnapshot` con niebla de guerra e inyecta el mapa ASCII en `request.SpatialSummary`.
   - `DiplomacyOrchestrator`: crea automáticamente el plan estratégico inicial en SQLite si no existe, marca replanificación ante eventos urgentes (ES y EN) y permite cerrarla con `CompleteReview`.
2. **Mod #2 (MIT — `TWASE`):**
   - `AttilaTwaseCommandWriter`: cola JSONL idempotente de sobres `TwaseActionEnvelope`, registro de IDs procesados y lectura de ACKs.
   - CLI `--check-twase <attilaDir>` y comprobación automática desde `TWAIHub.Studio` (**Juegos y Staging**).
3. **Mod #3 (Sala limpia — *Living Diplomacy*):**
   - `DiplomacyOrchestrator`: invoca `EvaluateExpirations(...)` al avanzar el turno y `EvaluateBreachesOnWar(...)` tanto en **ES** (`Guerra declarada`) como en **EN** (`War declared`) y cuando la acción aprobada sea `declare_war`.
   - `TWAIHub.Studio`: acciones para **marcar mensajes como leídos**, **crear promesa**, y ver **planes estratégicos activos** en el panel **Buzón y Promesas**.
4. **Mod #4 (Sala limpia — `ConsulScriptum`):**
   - `SafeCampaignConsole`: nuevos comandos `plan review <faccion> <postura> <objetivo>`, `read <inboxId>`, `soul [leaderId]` e `history [n]`; validación estricta de nombres de facción (sin inyección) y bloqueo explícito de `loadstring`/`dofile`/`os.execute`.
   - `TWAIHub.Studio`: barra de comandos rápidos y botón **Historial SQLite** en **Consola Sandbox**.
5. **Verificación integral:**
   - Nueva suite `FourModsIntegrationTests.cs` probando los 4 flujos E2E.
   - Compilación Release **7/7 proyectos** en `bin\Release` (**0 errores, 0 advertencias**).
   - Pruebas CLI `--self-test`, `--check-twase` y `--console-cmd`.
