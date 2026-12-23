-- TW-AI-Hub Rome II Clone #3: Living Diplomacy Event Hooks (v0.8.0 stability-verified)
-- Verified against CA's data_rome2.pack (events.lua, export_ancillaries.lua, export_advice.lua):
--   - Hooks ONLY the 6 verified Rome II campaign events present in events.lua.
--   - NEVER calls context:target(), string.find(), or string.sub().
--   - Uses ONLY verified methods: context:faction(), context:character():faction(), context:proposer()/recipient().
--   - Respects live feature toggles from twai_rome2_config.txt (planner, extender, diplomacy, console).

twai_r2_diplomacy = twai_r2_diplomacy or {};

local function r2d_attach(event_name, callback_fn)
    if events and type(events[event_name]) == "table" then
        table.insert(events[event_name], callback_fn);
        return true;
    end;
    return false;
end;

function twai_r2_diplomacy.register_listeners(state, helpers)
    local attached = 0;

    if r2d_attach("WorldCreated", function(_)
        helpers.write_event(state.tag .. " WORLD_CREATED");
        return false;
    end) then attached = attached + 1; end;

    if r2d_attach("FactionTurnStart", function(context)
        local ok, is_human, name = pcall(function()
            local fac = context:faction();
            return fac:is_human(), fac:name();
        end);
        if ok and is_human then
            helpers.reload_config();
            local turn = helpers.advance_human_turn(name);
            helpers.write_event(state.tag .. " TRACE turn_start t=" .. tostring(turn) .. " fac=" .. tostring(name));

            if state.features.diplomacy then
                local summary = helpers.build_faction_context(context, "Human faction turn started.");
                helpers.emit_event(context, "CampaignBriefing", name, name, summary);
            end;

            if state.features.planner and twai_r2_planner and twai_r2_planner.write_state_snapshot then
                helpers.write_event(state.tag .. " TRACE write_state");
                twai_r2_planner.write_state_snapshot(context, helpers.planner_info, state.state_file);
            end;

            if state.features.extender or state.features.console then
                helpers.write_event(state.tag .. " TRACE poll_commands");
                helpers.poll_commands();
            end;

            helpers.write_event(state.tag .. " TRACE turn_start_done");
        end;
        return false;
    end) then attached = attached + 1; end;

    if r2d_attach("FactionLeaderDeclaresWar", function(context)
        if not state.features.diplomacy then return false; end;
        local ok, f1 = pcall(function()
            return context:character():faction():name();
        end);
        if ok and f1 then
            if state.active_wars and f1 ~= state.human_faction then
                state.active_wars[f1] = true;
            end;
            helpers.emit_event(context, "EventDialogue", f1, state.human_faction or f1, "War declared by faction leader of " .. f1 .. ".");
        end;
        return false;
    end) then attached = attached + 1; end;

    if r2d_attach("FactionLeaderSignsPeaceTreaty", function(context)
        if not state.features.diplomacy then return false; end;
        local ok, f1 = pcall(function()
            return context:character():faction():name();
        end);
        if ok and f1 then
            if state.active_wars then
                state.active_wars[f1] = nil;
            end;
            helpers.emit_event(context, "EventDialogue", f1, state.human_faction or f1, "Peace treaty signed by faction leader of " .. f1 .. ".");
        end;
        return false;
    end) then attached = attached + 1; end;

    if r2d_attach("PositiveDiplomaticEvent", function(context)
        if not state.features.diplomacy then return false; end;
        local ok, f1, f2 = pcall(function()
            return context:proposer():name(), context:recipient():name();
        end);
        if ok and f1 and f2 then
            helpers.emit_event(context, "Diplomacy", f1, f2, "Positive diplomatic event between " .. f1 .. " and " .. f2 .. ".");
        end;
        return false;
    end) then attached = attached + 1; end;

    if r2d_attach("SettlementOccupied", function(context)
        if not state.features.diplomacy then return false; end;
        local ok, fac, region = pcall(function()
            local ch = context:character();
            local fn = ch:faction():name();
            local rn = ch:has_region() and ch:region():name() or "unknown_region";
            return fn, rn;
        end);
        if ok and fac then
            helpers.emit_event(context, "EventDialogue", fac, state.human_faction or fac, "Settlement occupied in region " .. tostring(region) .. " by " .. fac .. ".");
        end;
        return false;
    end) then attached = attached + 1; end;

    return attached;
end;
