-- TW-AI-Hub bridge template for Total War: Warhammer III (Lua 5.1)
-- STATUS: TEMPLATE ONLY — pending in-game verification with Warhammer III.
-- NOTE: Native WH3 Lua sandboxes io.open, os.execute and sockets.
-- Use this listener to emit structured state markers via out() for the external
-- TWAIHub.Companion bridge while automatically disabling itself in multiplayer.

local twai_wh3 = {
    protocol_version = "1.0",
    tag = "[TWAI_WH3]",
    enabled = true
}

local function twai_is_multiplayer()
    if cm and cm.is_multiplayer and cm:is_multiplayer() then
        return true
    end
    return false
end

function twai_wh3_init()
    if twai_is_multiplayer() then
        twai_wh3.enabled = false
        out(twai_wh3.tag .. " MULTIPLAYER_DISABLED")
        return
    end

    core:add_listener(
        "TWAI_WH3_TurnStart",
        "FactionTurnStart",
        function(context)
            return twai_wh3.enabled and context:faction():is_human()
        end,
        function(context)
            local faction = context:faction()
            local turn = cm:turn_number()
            out(string.format(
                "%s {\"protocolVersion\":\"%s\",\"game\":\"Warhammer3\",\"turn\":%d,\"kind\":\"CampaignBriefing\",\"playerFaction\":\"%s\"}",
                twai_wh3.tag, twai_wh3.protocol_version, turn, faction:name()
            ))
        end,
        true
    )
end
