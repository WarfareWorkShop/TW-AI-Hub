[English](en/PROTOCOL.md) | **Español**

# Protocolo local v1 (`BridgeRequest` / `BridgeResponse`)

Intercambio de mensajes en UTF-8 JSON sin BOM entre el adaptador de un juego (o puente externo) y `TWAIHub.Companion`.

## Petición (`BridgeRequest`)

```json
{
  "protocolVersion": "1.0",
  "messageId": "9f1c2e40-...",
  "game": "warhammer3",
  "campaignId": "ie-empire-01",
  "turn": 14,
  "isMultiplayer": false,
  "kind": "diplomacy",
  "playerFaction": "wh_main_emp_empire",
  "targetFaction": "wh_main_dwf_dwarfs",
  "playerMessage": "Solicitamos renovar el pacto comercial frente a los pieles verdes.",
  "contextSummary": "Relación: +45. En guerra común contra wh_main_grn_greenskins.",
  "spatialSummary": "Mapa compacto ASCII (opcional, niebla de guerra)",
  "allowedActions": ["none", "propose_trade", "propose_peace", "propose_alliance", "send_gift"],
  "maxOutputTokens": 400
}
```

## Respuesta (`BridgeResponse`)

```json
{
  "protocolVersion": "1.0",
  "inReplyTo": "9f1c2e40-...",
  "game": "warhammer3",
  "status": "ok",
  "errorCode": null,
  "replyText": "Los clanes de Karaz-a-Karak valoran vuestra oferta...",
  "proposedAction": "propose_trade",
  "proposedActionArgumentsJson": "{}",
  "proposedActionDigest": "A1B2...",
  "providerId": "ollama",
  "modelId": "llama3.1",
  "inputTokens": 210,
  "outputTokens": 95
}
```

## Reglas de validación

- `protocolVersion` debe ser `"1.0"`.
- `isMultiplayer: true` → `status: "rejected"`, `errorCode: "MULTIPLAYER_DISABLED"`.
- `proposedAction` solo se acepta si está incluida en la intersección de `request.allowedActions` y las acciones soportadas por el `IGameAdapter`.
- Tamaño máximo de mensaje: `262144` bytes (256 KiB).
- Convención de buzón `FileMailboxBridge`:
  - `inbox/*.request.json` → consumido y movido a `processed/` (o `failed/` si es inválido).
  - `outbox/<messageId>.response.json` → escrito mediante archivo `.tmp` + reemplazo atómico.
