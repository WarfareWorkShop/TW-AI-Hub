**English** | [Español](../PROTOCOL.md)

# Local Protocol v1 (`BridgeRequest` / `BridgeResponse`)

UTF-8 JSON (no BOM) message exchange between a game adapter (or external bridge) and `TWAIHub.Companion`.

## Request (`BridgeRequest`)

```json
{
  "protocolVersion": "1.0",
  "messageId": "9f1c2e40-...",
  "game": "Warhammer3",
  "campaignId": "ie-empire-01",
  "turn": 14,
  "isMultiplayer": false,
  "kind": "Diplomacy",
  "playerFaction": "wh_main_emp_empire",
  "targetFaction": "wh_main_dwf_dwarfs",
  "playerMessage": "We request renewing our trade pact against the greenskins.",
  "contextSummary": "Relation: +45. Common war against wh_main_grn_greenskins.",
  "spatialSummary": "Compact ASCII map (optional, fog of war)",
  "allowedActions": ["none", "propose_trade", "propose_peace", "propose_alliance", "send_gift"],
  "maxOutputTokens": 400,
  "language": "En"
}
```

## Response (`BridgeResponse`)

```json
{
  "protocolVersion": "1.0",
  "inReplyTo": "9f1c2e40-...",
  "game": "Warhammer3",
  "status": "Ok",
  "errorCode": null,
  "replyText": "The holds of Karaz-a-Karak value your offer...",
  "proposedAction": "propose_trade",
  "proposedActionArgumentsJson": "{}",
  "proposedActionDigest": "A1B2...",
  "providerId": "ollama",
  "modelId": "llama3.1",
  "inputTokens": 210,
  "outputTokens": 95
}
```

## Validation Rules

- `protocolVersion` must equal `"1.0"`.
- `language` accepts `"Es"` (default) or `"En"`.
- `isMultiplayer: true` → `status: "Rejected"`, `errorCode: "MULTIPLAYER_DISABLED"`.
- `proposedAction` is accepted only if present in both `request.allowedActions` and the `IGameAdapter`'s supported actions.
- Maximum message size: `262144` bytes (256 KiB).
- `FileMailboxBridge` layout:
  - `inbox/*.request.json` → consumed and moved to `processed/` (or `failed/` if invalid).
  - `outbox/<messageId>.response.json` → written via `.tmp` file + atomic move.
