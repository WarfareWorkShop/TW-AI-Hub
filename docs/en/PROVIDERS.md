**English** | [Español](../PROVIDERS.md)

# AI Providers

| Id | Environment | Default Endpoint | Authentication | v0.1 Status |
|---|---|---|---|---|
| `ollama` | `Local` | `http://127.0.0.1:11434/v1` | Not required | Implemented + mock HTTP tested |
| `lmstudio` | `Local` | `http://127.0.0.1:1234/v1` | Not required | Implemented + mock HTTP tested |
| `openai` | `Cloud` | `https://api.openai.com/v1` | `OPENAI_API_KEY` | Implemented + mock HTTP tested |
| `gemini` | `Cloud` | `https://generativelanguage.googleapis.com/v1beta` | `GEMINI_API_KEY` | Implemented + mock HTTP tested |
| `anthropic` | `Cloud` | `https://api.anthropic.com/v1` | `ANTHROPIC_API_KEY` | Implemented + mock HTTP tested |

## Important Notes

- **BYOK only:** consumer subscription OAuth tokens and cookies (ChatGPT Plus/Pro, Claude Pro/Max, Google AI) are **not** supported.
- **Streaming & cancellation:** every adapter implements `GenerateAsync` and `StreamAsync` honoring `CancellationToken`.
- **Typed errors:** `401/403` map to `UNAUTHORIZED`, `429` maps to `RATE_LIMITED`, timeouts to `TIMEOUT`, and local connection failures to `UNREACHABLE`.
- **Actual usage:** unknown token counts or costs remain `null` (never fabricated).
- **Billable cloud calls:** never run automatically from `Verify.ps1`; require explicit operator configuration.
