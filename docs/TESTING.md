[English](en/TESTING.md) | **Español**

# Pruebas y verificación — TW-AI-Hub (v1.2.0-beta)

## Ejecución reproducible (sin red)

```powershell
# Opcional si compilas offline con caché local de NuGet:
$env:NUGET_PACKAGES = '<RUTA_CACHE_NUGET>'
$env:NuGetAudit = 'false'
$env:RestoreIgnoreFailedSources = 'true'
./scripts/Verify.ps1 # o -Dotnet '<RUTA_SDK_DOTNET_10>\dotnet.exe'
```

## Qué se verifica automáticamente (61 pruebas + 5 en vivo opcionales)

- `CoreTests`: aislamiento local/cloud, consentimiento cloud explícito, SHA-256 de propuestas, redacción de secretos y memoria JSON persistible.
- `ProviderContractTests`: contratos HTTP simulados para `Ollama`, `LM Studio` (incluyendo reintento LM Link y `reasoning_content`), `OpenAI`, `Google Gemini` y `Anthropic`.
- `OrchestratorAndAdapterTests`: bloqueo multijugador, bloqueo cloud, protocolo v1, acciones por juego, modo narrativo en Shogun 2, fallback de texto libre, bilingüismo ES/EN, presupuesto de tokens + auditoría SQLite y `FileMailboxBridge`.
- `PersistenceAndSecurityTests`: SQLite real (`winsqlite3.dll`) con rutas/textos acentuados UTF-8, `TokenBudgetTracker`, `FactionPersonaRegistry` ES/EN, `CompositeApiKeyStore`, `WindowsCredentialStore` temporal y `ModStagingExporter` + detección de alteración SHA-256.
- `LogTailerAndDetectionTests`: lectura incremental/parcial/rotada de `script_log_*.txt`, parser de `libraryfolders.vdf` de Steam, `ModProfileManager` y los 6 adaptadores registrados.
- `CatalogAndPersonaTests`: integridad de los **114 perfiles `soul.md`**, 5 estrategias por líder, y auditoría de las **78/78 facciones jugables de Total War: Rome II** en las 7 campañas y todos los DLCs/FLCs.
- `FourModsIntegrationTests` y `Rome2ClonesTests`: mapa espacial ASCII, planificador multiturno, puente `Attila` TWASE, buzón/promesas, consola sandbox sin `eval` y clones nativos de Rome II.
- `BattleAndMultiFactionTests`: Niveles 1–3 de batalla, Nivel 2 (`twai_rome2_battle_state.json`, directivas tácticas `WITHDRAW_REFORM`/`SKIRMISH`/`RELEASE_AI` y paquete PFH4 de 10 scripts), sigilo de IA Enemiga, router dinámico multifacción, `BattleLogTailer` y saneador TTS `SanitizeForSpeech` (sin Markdown, JSON ni emojis).
- `Rome2PackAndIntegrationTests` y `Rome2AllVariantsVerificationTests`: empaquetador nativo PFH4, instalación/restauración SHA-256, auditoría estática de los **10 scripts Lua** prohibiendo `string.find(`/`string.sub(` y validación en vivo (`TWAIHUB_ROME2_DATA`) con **0 colisiones** contra las 7 variantes oficiales de Rome II.
- Compilación Release de **`TWAIHub.Studio`** (WPF `net10.0-windows`) y autocomprobación CLI en ES y EN.

## Qué sigue pendiente (requiere instalaciones reales adicionales)

- Pruebas **en vivo dentro del juego** para `Warhammer III`, `Shogun 2`, `Attila + TWASE`, `Three Kingdoms` y `Troy/Pharaoh` (Total War: Rome II ya está verificado en vivo en campaña y batalla).
- Pruebas opcionales con claves de API cloud de pago (`OpenAI`, `Gemini`, `Anthropic`).
