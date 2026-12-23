-- TW-AI-Hub bridge template for Total War: Troy / Pharaoh (Lua 5.1)
-- STATUS: TEMPLATE ONLY — pending in-game verification with Troy or Pharaoh.

local twai_pharaoh = {
    protocol_version = "1.0",
    tag = "[TWAI_PHARAOH]",
    enabled = true
}

function twai_pharaoh_emit_turn(faction_key, turn_number, is_multiplayer)
    if is_multiplayer then
        twai_pharaoh.enabled = false
        out(twai_pharaoh.tag .. " MULTIPLAYER_DISABLED")
        return
    end
    out(string.format(
        "%s {\"protocolVersion\":\"%s\",\"game\":\"TroyPharaoh\",\"turn\":%d,\"kind\":\"CampaignBriefing\",\"playerFaction\":\"%s\"}",
        twai_pharaoh.tag, twai_pharaoh.protocol_version, turn_number, faction_key
    ))
end
