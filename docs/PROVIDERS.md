[English](en/PROVIDERS.md) | **Español**

# Proveedores de IA

| Id | Entorno | Endpoint por defecto | Autenticación | Estado v0.1 |
|---|---|---|---|---|
| `ollama` | `Local` | `http://127.0.0.1:11434/v1` | No requerida | Implementado + probado con mock HTTP |
| `lmstudio` | `Local` | `http://127.0.0.1:1234/v1` | No requerida | Implementado + probado con mock HTTP |
| `openai` | `Cloud` | `https://api.openai.com/v1` | `OPENAI_API_KEY` | Implementado + probado con mock HTTP |
| `gemini` | `Cloud` | `https://generativelanguage.googleapis.com/v1beta` | `GEMINI_API_KEY` | Implementado + probado con mock HTTP |
| `anthropic` | `Cloud` | `https://api.anthropic.com/v1` | `ANTHROPIC_API_KEY` | Implementado + probado con mock HTTP |

## Notas importantes

- **BYOK únicamente:** no se usan tokens OAuth ni cookies de suscripciones de consumo (ChatGPT Plus/Pro, Claude Pro/Max, Google AI).
- **Streaming y cancelación:** todos los adaptadores implementan `GenerateAsync` y `StreamAsync` respetando `CancellationToken`.
- **Errores tipados:** respuestas `401/403` devuelven `UNAUTHORIZED`, `429` devuelve `RATE_LIMITED`, tiempos de espera devuelven `TIMEOUT` y fallos de red en local devuelven `UNREACHABLE`.
- **Consumo real:** si el proveedor no informa tokens o coste, se conserva como `null` (nunca se inventa).
- **Pruebas reales facturables:** no se ejecutan llamadas cloud desde `Verify.ps1`; requieren configuración explícita del operador.
