[English](THIRD_PARTY_NOTICES.en.md) | **Español**

# Avisos de terceros y auditoría de licencias

Este documento registra con precisión qué componentes y patrones de diseño se han reutilizado, bajo qué licencia y qué proyectos se han **excluido deliberadamente** por restricciones de licencia o cierre de código.

## 1. Componentes propios reutilizados

| Origen | Licencia / estado | Qué se reutiliza |
|---|---|---|
| **NTWR (`proyecto/NTWR/ai-hub`)** — proyecto privado del operador | Propiedad del operador (sin publicar) | Contratos base de IA (`Capability`, `EnvironmentKind`, `Model`, `ProviderHealth`, `Generation`, `Usage`, `Response`, `Chunk`, `IAIProvider`, `Proposal`, `Approval`, `FileDigest`), lógica de filtrado de `ModelRouter` (separación de entorno local/cloud) y `ProposalIntegrity.Fingerprint` (SHA-256). |

*Nota:* No se ha copiado ni modificado ningún archivo dentro de `proyecto/NTWR`. La reutilización se ha hecho como adaptación desacoplada bajo el espacio de nombres `TWAIHub.*`.

## 2. Proyectos externos de código abierto — Licencias compatibles (MIT)

### `JosipTheorem/total-war-attila-llm-ai`
- **Repositorio:** `https://github.com/JosipTheorem/total-war-attila-llm-ai`
- **Licencia verificada:** **MIT License**
- **Qué se reutiliza (arquitectura y módulos integrados en v0.5.0, con atribución):**
  - Separación de responsabilidades en campaña: la IA generativa gestiona narrativa/diplomacia/decisiones de alto nivel mientras la IA nativa conserva mecánicas rutinarias (impuestos, habilidades, batallas en tiempo real).
  - Mapa espacial **ASCII con niebla de guerra** (`SpatialAsciiMapBuilder.cs`).
  - **Planificador estratégico multiturno** con revisiones periódicas y replanificación ante eventos urgentes (`StrategicPlanner.cs`, tabla SQLite `strategic_plans`).
  - Estructura de personalidad configurable por facción (`FactionPersonaRegistry.cs`) y memoria multiturno.
- **Nota:** no se incluyen DLLs binarias externas ni código de juegos.

### `rfuzzo/TWASE` (Total War: Attila Script Extender)
- **Repositorio:** `https://github.com/rfuzzo/TWASE`
- **Licencia verificada:** **MIT License**
- **Uso en v0.5.0:** contrato de integración y detección `TwaseBridgeContract.cs` para *Total War: Attila* (sin incluir binarios DLL de terceros; el usuario instala TWASE si utiliza Attila).

### `twaitwai/TWAI-Rome2_Battle-AI` (TWAI — Battle AI Engine Overhaul)
- **Repositorio:** `https://github.com/twaitwai/TWAI-Rome2_Battle-AI`
- **Licencia verificada:** **MIT License**
- **Uso en v1.2.0-beta (patrón de arquitectura adaptado en C# + Lua con atribución):**
  - Patrón de arranque del puente en la VM real de batalla de *Total War: Rome II* desde `all_scripted.lua` (`UICreated("Campaign UI")` → `game:add_custom_battlefield(...)` para batallas de campaña, y `UICreated("Battle UI")` tras `FrontEnd UI` para batallas personalizadas) e inicialización de `battle_manager:new(empire_battle:new())` + `unitcontroller` / `alliance:create_ai_unit_planner()` en `game-mods/rome2/twai_r2_battle_vm.lua`.
- **Nota:** implementación nativa propia en C# (`TWAIHub.Studio`) y Lua sin dependencia de Python, sin `Claude Code CLI` y sin archivos ni mapas precalculados externos.

```text
Nota de atribución MIT:
Se reconocen los derechos de autor de los autores originales de
JosipTheorem/total-war-attila-llm-ai, rfuzzo/TWASE y
twaitwai/TWAI-Rome2_Battle-AI conforme a sus respectivas licencias MIT.
```

## 3. Proyectos evaluados y EXCLUIDOS (no se copia código ni recursos)

| Proyecto | Motivo de exclusión |
|---|---|
| **`bukowa/ConsulScriptum`** (`https://github.com/bukowa/ConsulScriptum`) | Licencia **GPL-3.0** (copyleft fuerte). **No** se ha copiado, enlazado ni derivado ningún código. En v0.5.0 implementamos nuestra propia consola sandbox limpia y más segura (`SafeCampaignConsole.cs`, comandos en lista blanca sin `eval` arbitrario, historial SQLite y bilingüe ES/EN). |
| **`Living Diplomacy` / `Smart Factions: Living Diplomacy`** (AshleyAI / TimHammer / Player2) | **Código cerrado / propietario**. **No** se ha descompilado, inspeccionado ni reutilizado ningún código, binario ni recurso. En v0.5.0 implementamos en sala limpia nuestra propia versión mejorada (`DiplomacyNarrativeService.cs`, tablas SQLite `faction_inbox` y `diplomatic_promises`: 100% local/BYOK, multiguego, bilingüe ES/EN y con detección automática de rupturas). |
| **Archivos de juegos de Creative Assembly / SEGA** | Propiedad intelectual de terceros. No se incluye ningún `.pack`, textura, audio, ejecutable ni dato del juego. |

## 4. Dependencias NuGet de compilación y pruebas

- Solo proyectos de prueba (`tests/TWAIHub.Tests`) usan paquetes NuGet estándar: `Microsoft.NET.Test.Sdk` (MIT), `xunit` (Apache-2.0) y `xunit.runner.visualstudio` (Apache-2.0).
- Los ensamblados de producción (`TWAIHub.Contracts`, `TWAIHub.Core`, `TWAIHub.Providers`, `TWAIHub.Adapters`, `TWAIHub.Companion`) usan únicamente la biblioteca estándar de **.NET 10**.
