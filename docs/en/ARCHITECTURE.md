**English** | [Español](../ARCHITECTURE.md)

# Architecture — TW-AI-Hub

## Why a 2-Layer Hybrid Architecture

The embedded Lua environment in Total War games (Warscape) is strictly sandboxed:
- `io.open` and `os.execute` are blocked during normal gameplay.
- Network sockets and HTTP libraries (`LuaSocket`, `LuaSec`) are not bundled.
- Network calls inside the game loop would break multiplayer determinism (desyncs).

For these reasons **TW-AI-Hub** splits responsibilities across two layers:

```text
[ Total War Game: WH3 / Rome II / Shogun 2 ]
         │  (mod Lua script + engine-permitted local channel)
         ▼
[ Local Mailbox / Bridge (FileMailboxBridge, JSON v1) ]
         │  (local inbox/ and outbox/, bounded size, atomic writes)
         ▼
[ TWAIHub.Companion (.NET 10) ]
   ├── IGameAdapter (Warhammer3 / Rome2 / Shogun2 / Attila / ThreeKingdoms / TroyPharaoh)
   ├── ScriptLogTailer (incremental/rotated script_log_*.txt reader)
   ├── DiplomacyOrchestrator (multiplayer guard + TokenBudgetTracker)
   ├── SqliteMemoryStore (winsqlite3.dll: memory, redacted audit, tokens) / CampaignMemoryStore (JSON)
   ├── FactionPersonaRegistry (6 bilingual ES/EN archetypes)
   ├── ProposalIntegrity (SHA-256 argument digest before approving actions)
   ├── SecretRedactor (masks API keys in logs and diagnostics)
   ├── WindowsCredentialStore (advapi32.dll DPAPI) + CompositeApiKeyStore
   └── ModelRouter → IAIProvider
         ├── Local: Ollama, LM Studio (OpenAI-compatible)
         └── Cloud BYOK: OpenAI API, Google Gemini API, Anthropic API

[ Frontends ]
   ├── TWAIHub.Companion (CLI)
   └── TWAIHub.Studio (WPF desktop app, live ES/EN switcher)
```

## Security Boundaries

1. **Environment isolation:** `ModelRouter` never silently falls back from `Local` to `Cloud`. Sending data to a cloud provider requires `allowCloudTransmission = true`.
2. **Single-player only:** if `BridgeRequest.IsMultiplayer == true`, the orchestrator rejects the request with `MULTIPLAYER_DISABLED`.
3. **Local mailbox path safety:** `FileMailboxBridge` rejects rooted paths, `..`, and messages exceeding `MaxMessageBytes` (256 KiB default). Responses are written to a temp file and atomically moved.
4. **Secrets:** API keys come from `IApiKeyStore` (environment variables in v0.1; Windows Credential Manager P/Invoke pending verification). Keys are never written to disk or logs; `SecretRedactor` masks known patterns in error messages.
5. **Validated proposals:** any in-game action must be validated against the intersection of the request's `allowedActions` and the capabilities declared by that game's `IGameAdapter`.
6. **Bilingual ES/EN output:** prompts, validation/rejection messages, and CLI help are generated in Spanish (`es`) or English (`en`) according to `BridgeRequest.Language` / `--lang`.
