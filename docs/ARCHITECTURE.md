[English](en/ARCHITECTURE.md) | **Español**

# Arquitectura — TW-AI-Hub

## Por qué una arquitectura híbrida de 2 capas

El entorno Lua incrustado en los juegos Total War (Warscape) está aislado:
- No permite `io.open` ni `os.execute` en ejecución normal.
- No incluye sockets ni librerías HTTP (`LuaSocket`, `LuaSec`).
- Las llamadas de red dentro del bucle del juego romperían el determinismo multijugador (*desync*).

Por eso **TW-AI-Hub** separa el problema en dos capas:

```text
[ Juego Total War: WH3 / Rome II / Shogun 2 ]
         │  (script Lua del mod + canal local permitido por el motor)
         ▼
[ Buzón local / puente (FileMailboxBridge, JSON v1) ]
         │  (inbox/ y outbox/ locales, tamaño acotado, escritura atómica)
         ▼
[ TWAIHub.Companion (.NET 10) ]
   ├── IGameAdapter (Warhammer3 / Rome2 / Shogun2 / Attila / ThreeKingdoms / TroyPharaoh)
   ├── ScriptLogTailer (lectura incremental/rotada de script_log_*.txt)
   ├── DiplomacyOrchestrator (bloqueo multijugador + TokenBudgetTracker)
   ├── SqliteMemoryStore (winsqlite3.dll: memoria, auditoría redactada, tokens) / CampaignMemoryStore (JSON)
   ├── FactionPersonaRegistry (6 arquetipos bilingües ES/EN)
   ├── ProposalIntegrity (SHA-256 de argumentos antes de aprobar acciones)
   ├── SecretRedactor (oculta claves API en logs y diagnósticos)
   ├── WindowsCredentialStore (advapi32.dll DPAPI) + CompositeApiKeyStore
   └── ModelRouter → IAIProvider
         ├── Local: Ollama, LM Studio (compatible OpenAI)
         └── Cloud BYOK: OpenAI API, Google Gemini API, Anthropic API

[ Interfaces ]
   ├── TWAIHub.Companion (CLI)
   └── TWAIHub.Studio (app de escritorio WPF, ES/EN en vivo)
```

## Límites de seguridad

1. **Aislamiento de entorno:** `ModelRouter` nunca hace *fallback* silencioso de `Local` a `Cloud`. Enviar datos a un proveedor cloud requiere `allowCloudTransmission = true`.
2. **Solo un jugador:** si `BridgeRequest.IsMultiplayer == true`, el orquestador rechaza la petición con `MULTIPLAYER_DISABLED`.
3. **Integridad de rutas en buzón local:** `FileMailboxBridge` rechaza rutas absolutas, `..` y mensajes que excedan `MaxMessageBytes` (256 KiB por defecto). Las respuestas se escriben a archivo temporal y se mueven de forma atómica.
4. **Secretos:** las API keys se leen desde `IApiKeyStore` (variables de entorno por defecto en v0.1; almacén seguro de Windows Credential Manager pendiente de integración P/Invoke verificada). Nunca se escriben en disco ni en logs; `SecretRedactor` enmascara patrones conocidos en mensajes de error.
5. **Solo lectura / propuestas validadas:** cualquier acción ejecutada dentro del juego debe ser validada contra la lista de capacidades declaradas por el `IGameAdapter` de ese juego.
