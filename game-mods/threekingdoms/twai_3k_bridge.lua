-- TW-AI-Hub bridge template for Total War: Three Kingdoms (Lua 5.1)
-- STATUS: TEMPLATE ONLY — pending in-game verification with Three Kingdoms.

local twai_3k = {
    protocol_version = "1.0",
    tag = "[TWAI_3K]",
    enabled = true
}

function twai_3k_emit_turn(faction_key, turn_number, is_multiplayer)
    if is_multiplayer then
        twai_3k.enabled = false
        out(twai_3k.tag .. " MULTIPLAYER_DISABLED")
        return
    end
    out(string.format(
        "%s {\"protocolVersion\":\"%s\",\"game\":\"ThreeKingdoms\",\"turn\":%d,\"kind\":\"CampaignBriefing\",\"playerFaction\":\"%s\"}",
        twai_3k.tag, twai_3k.protocol_version, turn_number, faction_key
    ))
end
