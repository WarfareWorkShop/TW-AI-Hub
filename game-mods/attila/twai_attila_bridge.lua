-- TW-AI-Hub bridge template for Total War: Attila (TWASE MIT target)
-- STATUS: TEMPLATE ONLY — pending in-game verification with Attila + TWASE.
-- Credits: architectural pattern inspired by JosipTheorem/total-war-attila-llm-ai (MIT)
-- and rfuzzo/TWASE (MIT). No code copied from either repository.

local twai_attila = {
    protocol_version = "1.0",
    tag = "[TWAI_ATTILA]",
    enabled = true
}

function twai_attila_emit_turn(faction_key, turn_number, is_multiplayer)
    if is_multiplayer then
        twai_attila.enabled = false
        out(twai_attila.tag .. " MULTIPLAYER_DISABLED")
        return
    end
    out(string.format(
        "%s {\"protocolVersion\":\"%s\",\"game\":\"Attila\",\"turn\":%d,\"kind\":\"CampaignBriefing\",\"playerFaction\":\"%s\"}",
        twai_attila.tag, twai_attila.protocol_version, turn_number, faction_key
    ))
end
