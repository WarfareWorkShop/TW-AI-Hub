[English](README.en.md) | **Español**

# TW-AI-Hub — Framework universal de IA generativa para Total War

<p align="center"><a href="https://ko-fi.com/X8E02CYVBM"><img src="https://ko-fi.com/img/githubbutton_sm.svg" alt="Support Warfare WorkShop on Ko-fi"></a></p>

Proyecto abierto e independiente para conectar campañas y batallas de un jugador de la saga **Total War** con modelos de IA generativa **locales** (`Ollama`, `LM Studio`) y **en la nube mediante API key propia (BYOK)** (`OpenAI`, `Google Gemini`, `Anthropic`).

> **Estado actual (v1.2.0-beta):** Arquitectura completa de **TW-AI-Hub**: núcleo, **SQLite** real (`winsqlite3.dll`), **Windows Credential Manager** (`advapi32.dll`), presupuesto de tokens, **114 perfiles** históricos/canónicos `soul.md` + 4 estrategias base bilingües (**78/78 facciones jugables de Rome II** en las 7 campañas y todos los DLCs/FLCs), **Modo Batallas de 3 Niveles** (Nivel 1 asesoría/voz TTS limpia + ventana de 2.º monitor, **Nivel 2 controlador nativo en VM de batalla `twai_r2_battle_vm.lua`** con telemetría real `twai_rome2_battle_state.json` y ejecución táctica `unitcontroller`/`ai_unit_planner` [patrón MIT `twaitwai/TWAI-Rome2_Battle-AI`], Nivel 3 rol Aliada/Enemiga con sigilo y órdenes de estado mayor), 6 checkboxes en vivo (`twai_rome2_config.txt`), `ScriptLogTailer`, `BattleLogTailer`, detector Steam solo lectura, empaquetador PFH4 + `ModStagingExporter` (SHA-256), 5 proveedores HTTP con reintento ante reconexiones LM Link, **6 adaptadores de juego** (`Warhammer3`, `Rome2`, `Shogun2`, `Attila`, `ThreeKingdoms`, `TroyPharaoh`), CLI `TWAIHub.Companion` y app de escritorio WPF **`TWAIHub.Studio`** (`Abrir-TWAIHub.cmd`) con icono propio. **Integración en vivo verificada en Total War: Rome II**; resto de juegos verificados a nivel de contrato y staging.

## Orden de prioridad de juegos

1. **Total War: Rome II** *(verificado en vivo — campaña + batallas Niveles 1 y 3 + 78/78 facciones)*
2. **Total War: Warhammer III** *(viabilidad alta — adaptador, catálogo y plantilla Lua listos)*
3. **Total War: Shogun 2** *(viabilidad media-baja — modo narrador/consejero)*
4. *Expansiones preparadas:* Attila (vía TWASE, MIT), Three Kingdoms, Troy/Pharaoh.

## Inicio rápido (Total War: Rome II)

1. Abre `Abrir-TWAIHub.cmd` (o `TWAIHub.Studio.exe`).
2. En **Proveedores y Claves**, apunta a tu servidor local (`LM Studio` / `Ollama`, p. ej. `http://127.0.0.1:1234/v1`) o introduce tu API key (BYOK) si vas a usar la nube.
3. En **Juegos y Staging**, pulsa **Detectar juegos instalados** → **Generar .pack Rome II** → **Instalar mod Rome II** (crea respaldo SHA-256 reversible en `%LOCALAPPDATA%\TWAIHub\backups\rome2\`).
4. En **Diplomacia / Chat**, elige campaña/DLC, facción, líder `soul.md`, estrategia, modo **Campaña / Batallas**, rol **Aliada / Enemiga** y voz (Nivel 1), y pulsa **▶ Iniciar juego** (con **Iniciar puente antes** activado).

## Aviso legal y de licencias

- **Licencia del proyecto:** [MIT](LICENSE).
- **Sin reutilización de suscripciones de consumo:** por términos de servicio de OpenAI, Anthropic y Google, solo se soportan **API keys oficiales (BYOK)** y **modelos locales**. No se incluye *scraping*, OAuth de consumo ni extracción de cookies.
- **Sin archivos de juego ni claves en el repositorio.**
- **Solo un jugador:** el orquestador bloquea automáticamente sesiones marcadas como multijugador para evitar *desyncs*.
- Ver [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) para el detalle completo de licencias verificadas y créditos (MIT: `JosipTheorem/total-war-attila-llm-ai`, `rfuzzo/TWASE`; cero código GPL-3.0 o cerrado).

## Estructura del proyecto

- `src/TWAIHub.Contracts`: contratos compartidos de IA, protocolo de puente JSON v1, configuración de módulos (`ModFeaturesConfig`) y abstracciones de adaptadores de juego.
- `src/TWAIHub.Core`: router de modelos con consentimiento cloud separado, integridad SHA-256, redacción de secretos, memoria SQLite, **114 perfiles `soul.md`**, `BattleAdvisorService`, `VoiceSynthesisService` (con saneador anti-Markdown/JSON/emojis), `DynamicFactionRouter`, `StrategicPlanner`, `DiplomacyNarrativeService` y `SafeCampaignConsole`.
- `src/TWAIHub.Providers`: clientes HTTP sin dependencias externas para `Ollama`, `LM Studio` (con reintento automático y soporte `reasoning_content`), `OpenAI API`, `Google Gemini API` y `Anthropic API`, además del almacén seguro en Windows Credential Manager.
- `src/TWAIHub.Adapters`: `FileMailboxBridge`, `ScriptLogTailer`, `BattleLogTailer`, empaquetador nativo PFH4 (`Rome2PackBuilder` + `Rome2ModInstaller`), `Rome2Clones`, `GameCampaignCatalog` y los **6 adaptadores de juego**.
- `src/TWAIHub.Companion`: host CLI para diagnóstico (`--self-test`), listado de campañas/facciones/personas, consola sandbox y empaquetado/instalación de Rome II.
- `src/TWAIHub.Studio`: aplicación WPF moderna (tema obsidiana y oro, icono propio, 6 banners panorámicos, **Buzón y Promesas**, **Consola Sandbox** y **Monitor de Batalla para 2.º monitor**).
- `game-mods/`: scripts Lua (10 archivos para Rome II incluyendo Nivel 2 `twai_r2_battle_vm.lua` + plantillas para los demás juegos), sin binarios ni archivos del juego.
- `tests/TWAIHub.Tests`: **61 pruebas automatizadas** (unitarias, contrato HTTP, seguridad/aislamiento, auditoría estática de los 10 scripts Lua, telemetría Nivel 2 y validación de las 78 facciones de Rome II) + **5 pruebas en vivo** contra `.pack` instalados.

## Verificación rápida (sin red)

```powershell
# Opcional si compilas offline con caché local de NuGet:
$env:NUGET_PACKAGES = '<RUTA_CACHE_NUGET>'
# Usa el dotnet 10 del sistema o indica un SDK portátil con -Dotnet:
./scripts/Verify.ps1
```

## Documentación

- [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) — arquitectura híbrida de 2 capas, seguridad y límites del sandbox Lua.
- [docs/PROTOCOL.md](docs/PROTOCOL.md) — protocolo local `v1` entre juego y compañero.
- [docs/PROVIDERS.md](docs/PROVIDERS.md) — configuración de proveedores locales y BYOK.
- [docs/GAMES.md](docs/GAMES.md) — matriz de viabilidad y alcance realista por juego.
- [docs/OVERHAUL_COMPATIBILITY.md](docs/OVERHAUL_COMPATIBILITY.md) — compatibilidad con overhauls (DeI, Para Bellum, Radious, Wars of the Gods, 1100 AD, TWAI).
- [docs/INTEGRATION_PLAN_4MODS.md](docs/INTEGRATION_PLAN_4MODS.md) — plan verificado de los 4 módulos integrados (Mapa espacial, Puente/ACks, Diplomacia viva, Consola sandbox).
- [docs/MULTIPLAYER_AND_MULTIFACTION.md](docs/MULTIPLAYER_AND_MULTIFACTION.md) — estudio técnico de multifacción y límites del multijugador.
- [docs/TESTING.md](docs/TESTING.md) — cobertura automatizada y pruebas en vivo.
- [game-mods/rome2/README.md](game-mods/rome2/README.md) — guía técnica del paquete `twai_rome2.pack` (9 archivos Lua).
- [CHANGELOG.md](CHANGELOG.md) — historial completo de versiones.
- [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) — auditoría de licencias y créditos.
- [LICENSE](LICENSE) — licencia MIT.

## Apoyar el proyecto (100 % gratuito y Open Source)

TW-AI-Hub es y será siempre **100 % gratuito y de código abierto (MIT)**, sin *paywalls*. Si disfrutas del mod y quieres apoyar voluntariamente el desarrollo y las pruebas en vivo del resto de entregas de Total War (*Warhammer III*, *Attila*, *Three Kingdoms*, *Shogun 2*, *Troy/Pharaoh*):

- **Steam Workshop (Total War: Rome II `.pack`):** https://steamcommunity.com/sharedfiles/filedetails/?id=3861646032
- **ModDB:** https://www.moddb.com/mods/tw-ai-hub-generative-ai-mod-for-total-war
- **Ko-fi (W4rfare Workshop):** https://ko-fi.com/warfareworkshop

## Apoya a Warfare WorkShop

Si este proyecto te resulta útil, puedes invitarme a un café en Ko-fi. Tu apoyo me ayuda a dedicar más tiempo al desarrollo y las pruebas.

<p align="center"><a href="https://ko-fi.com/X8E02CYVBM"><img src="https://ko-fi.com/img/githubbutton_sm.svg" alt="Support Warfare WorkShop on Ko-fi"></a></p>
