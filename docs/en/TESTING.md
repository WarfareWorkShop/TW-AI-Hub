**English** | [Español](../TESTING.md)

# Testing & Verification — TW-AI-Hub (v1.2.0-beta)

## Reproducible Offline Run

```powershell
# Optional when building offline with a local NuGet cache:
$env:NUGET_PACKAGES = '<NUGET_CACHE_DIR>'
$env:NuGetAudit = 'false'
$env:RestoreIgnoreFailedSources = 'true'
./scripts/Verify.ps1 # or -Dotnet '<DOTNET_10_SDK>\dotnet.exe'
```

## Automated Coverage (61 Tests + 5 Optional Live Pack Tests)

- `CoreTests`: local/cloud isolation, explicit cloud consent, SHA-256 proposal integrity, secret redaction, and JSON memory persistence.
- `ProviderContractTests`: mock HTTP contracts for `Ollama`, `LM Studio` (including transient LM Link retry and `reasoning_content`), `OpenAI`, `Google Gemini`, and `Anthropic`.
- `OrchestratorAndAdapterTests`: multiplayer guard, cloud consent guard, protocol v1, per-game action filtering, Shogun 2 narrative-only mode, plain-text fallback, ES/EN bilingualism, token budget + SQLite audit, and `FileMailboxBridge`.
- `PersistenceAndSecurityTests`: real SQLite (`winsqlite3.dll`) with accented UTF-8 paths/text, `TokenBudgetTracker`, ES/EN `FactionPersonaRegistry`, `CompositeApiKeyStore`, temporary `WindowsCredentialStore`, and `ModStagingExporter` + SHA-256 tamper detection.
- `LogTailerAndDetectionTests`: incremental/partial/rotated `script_log_*.txt` tailing, Steam `libraryfolders.vdf` parsing, `ModProfileManager`, and all 6 registered game adapters.
- `CatalogAndPersonaTests`: integrity of all **114 `soul.md` leader profiles**, 5 strategy choices per leader, and full audit of all **78/78 playable Total War: Rome II factions** across all 7 campaigns and DLCs/FLCs.
- `FourModsIntegrationTests` & `Rome2ClonesTests`: ASCII spatial map, multi-turn planner, `Attila` TWASE bridge, inbox/promises, eval-free sandbox console, and native Rome II clones.
- `BattleAndMultiFactionTests`: Battle Levels 1–3, Level 2 (`twai_rome2_battle_state.json`, tactical directives `WITHDRAW_REFORM`/`SKIRMISH`/`RELEASE_AI`, and 10-file PFH4 pack), covert Enemy AI stealth rule, dynamic multi-faction router, `BattleLogTailer`, and `SanitizeForSpeech` TTS cleaner (no Markdown, JSON, or emojis).
- `Rome2PackAndIntegrationTests` & `Rome2AllVariantsVerificationTests`: native PFH4 pack builder, SHA-256 install/restore, static audit of all **10 Lua scripts** forbidding `string.find(`/`string.sub(`, and live validation (`TWAIHUB_ROME2_DATA`) with **0 collisions** against all 7 official Rome II campaigns.
- Release build of **`TWAIHub.Studio`** (WPF `net10.0-windows`) and CLI self-test in ES & EN.

## Still Pending (Requires Additional Game Installations)

- **Live in-game testing** for `Warhammer III`, `Shogun 2`, `Attila + TWASE`, `Three Kingdoms`, and `Troy/Pharaoh` (`Total War: Rome II` is verified live in both campaign and battle).
- Optional live calls against billable cloud APIs (`OpenAI`, `Gemini`, `Anthropic`).
