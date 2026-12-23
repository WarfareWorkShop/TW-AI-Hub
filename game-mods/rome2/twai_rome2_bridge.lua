-- TW-AI-Hub coordinator bridge for Total War: Rome II (Lua 5.1, v0.8.0)
-- Stability verified against Empire.Retail.dll disassembly & all 7 official Rome II campaign packs:
--   - ZERO string.find / string.sub calls! (Empire.Retail.dll overrides string.find/sub via CA_LUA_WRAPPER;
--     passing standard Lua 4th arg `true` sets wrapper->ok=0 permanently and crashes subsequent CA calls!)
--   - Uses ONLY untouched standard Lua 5.1 string.match / string.gmatch / string.gsub / string.format.
--   - ZERO context:target() calls; ZERO userdata :model() calls; ZERO f:lines() calls.
--   - Reads live feature toggles from twai_rome2_config.txt (planner/extender/diplomacy/console/battle).

twai_r2 = twai_r2 or {
    protocol_version = "1.0",
    tag = "[TWAI_ROME2]",
    enabled = true,
    initialized = false,
    events_log_file = "twai_rome2_events.log",
    commands_file = "twai_rome2_commands.jsonl",
    acks_file = "twai_rome2_acks.log",
    processed_file = "twai_rome2_processed.txt",
    state_file = "twai_rome2_state.json",
    config_file = "twai_rome2_config.txt",
    msg_counter = 0,
    last_turn = 0,
    human_faction = nil,
    seen_events = {},
    processed_ids = {},
    active_wars = {},
    features = {
        planner = true,
        extender = true,
        diplomacy = true,
        console = true,
        battle = true
    }
};

local function twai_require_mod(mod_name)
    local ok = pcall(function()
        package.loaded["data.lua_scripts." .. mod_name] = nil;
        require("data.lua_scripts." .. mod_name);
    end);
    if not ok then
        ok = pcall(function()
            package.loaded["lua_scripts." .. mod_name] = nil;
            require("lua_scripts." .. mod_name);
        end);
    end;
    return ok;
end;

local function twai_load_feature_config()
    if not (twai_r2_extender and twai_r2_extender.read_all_lines) then
        return;
    end;
    local lines = twai_r2_extender.read_all_lines(twai_r2.config_file);
    for i = 1, #lines do
        local line = lines[i];
        local k, v = string.match(line, "^%s*([^=%s]+)%s*=%s*([^%s]+)%s*$");
        if k and v then
            local flag = (v == "1" or v == "true");
            if twai_r2.features[k] ~= nil then
                twai_r2.features[k] = flag;
            end;
        end;
    end;
end;

local function twai_sanitize(str)
    local s = tostring(str or "");
    s = string.gsub(s, "\\", "\\\\");
    s = string.gsub(s, "\"", "\\\"");
    s = string.gsub(s, "\r", " ");
    s = string.gsub(s, "\n", " ");
    return s;
end;

local function twai_write_event(line)
    if out and out.ting then
        pcall(function() out.ting(line); end);
    end;
    if twai_r2_extender and twai_r2_extender.append_file then
        twai_r2_extender.append_file(twai_r2.events_log_file, line);
    else
        pcall(function()
            if io and io.open then
                local f = io.open(twai_r2.events_log_file, "a");
                if f then
                    f:write(line .. "\n");
                    f:flush();
                    f:close();
                end;
            end;
        end);
    end;
end;

local function twai_get_game_interface()
    if scripting and scripting.game_interface then
        return scripting.game_interface;
    end;
    if cm and cm.game_interface then
        return cm.game_interface;
    end;
    return nil;
end;

local function twai_get_turn(_)
    local ok, turn = pcall(function()
        if cm and type(cm.turn_number) == "function" then
            return cm:turn_number();
        end;
        return nil;
    end);
    if ok and type(turn) == "number" and turn > 0 then
        twai_r2.last_turn = turn;
        return turn;
    end;
    if twai_r2.last_turn > 0 then
        return twai_r2.last_turn;
    end;
    return 1;
end;

local function twai_advance_human_turn(faction_name)
    twai_r2.human_faction = faction_name;
    local ok, cm_turn = pcall(function()
        if cm and type(cm.turn_number) == "function" then
            return cm:turn_number();
        end;
        return nil;
    end);
    if ok and type(cm_turn) == "number" and cm_turn > 0 then
        twai_r2.last_turn = cm_turn;
    else
        twai_r2.last_turn = twai_r2.last_turn + 1;
    end;
    return twai_r2.last_turn;
end;

local function twai_infer_campaign_id(faction_key)
    if campaign_name and type(campaign_name) == "string" and campaign_name ~= "" then
        return "rome2-" .. campaign_name;
    end;
    local fk = tostring(faction_key or "");
    if string.match(fk, "^3c_") then return "rome2-empire_divided"; end;
    if string.match(fk, "^inv_") or string.match(fk, "^ita_") then return "rome2-rise_of_the_republic"; end;
    if string.match(fk, "^pun_") then return "rome2-hannibal_at_the_gates"; end;
    if string.match(fk, "^gau_") or string.match(fk, "^gaul_") then return "rome2-caesar_in_gaul"; end;
    if string.match(fk, "^gre_") or string.match(fk, "^pel_") then return "rome2-wrath_of_sparta"; end;
    if string.match(fk, "^emp_") then return "rome2-imperator_augustus"; end;
    if string.match(fk, "^rom_") then return "rome2-grand_campaign"; end;
    return "rome2-campaign";
end;

local function twai_is_multiplayer(_)
    local ok, mp = pcall(function()
        if cm and type(cm.is_multiplayer) == "function" then
            return cm:is_multiplayer();
        end;
        return false;
    end);
    return ok and mp == true;
end;

local function twai_build_faction_context(context, base_msg)
    local extra = "";
    pcall(function()
        if context and context.faction then
            local fac = context:faction();
            if fac and fac.treasury and fac.region_list then
                local treasury = fac:treasury();
                local regions = fac:region_list():num_items();
                extra = string.format(" Treasury=%d Regions=%d", treasury, regions);
            end;
        end;
    end);
    return tostring(base_msg) .. extra;
end;

local function twai_emit_event(context, kind, player_faction, target_faction, context_summary)
    if not twai_r2.enabled then
        return;
    end;

    if twai_is_multiplayer(context) then
        twai_r2.enabled = false;
        twai_write_event(twai_r2.tag .. " MULTIPLAYER_DISABLED");
        return;
    end;

    local turn = twai_get_turn(context);
    local dedup_key = tostring(turn) .. "|" .. tostring(kind) .. "|" .. tostring(player_faction) .. "|" .. tostring(target_faction);
    if twai_r2.seen_events[dedup_key] then
        return;
    end;
    twai_r2.seen_events[dedup_key] = true;

    twai_r2.msg_counter = twai_r2.msg_counter + 1;
    local camp = twai_sanitize(twai_infer_campaign_id(player_faction));
    local msg_id = string.format("r2-t%d-%d", turn, twai_r2.msg_counter);
    local json = string.format(
        "{\"protocolVersion\":\"%s\",\"messageId\":\"%s\",\"game\":\"Rome2\",\"campaignId\":\"%s\",\"turn\":%d,\"isMultiplayer\":false,\"kind\":\"%s\",\"playerFaction\":\"%s\",\"targetFaction\":\"%s\",\"contextSummary\":\"%s\",\"allowedActions\":[\"none\",\"propose_trade\",\"propose_peace\",\"propose_non_aggression\",\"propose_alliance\",\"declare_war\",\"send_gift\"]}",
        twai_r2.protocol_version,
        msg_id,
        camp,
        turn,
        twai_sanitize(kind),
        twai_sanitize(player_faction),
        twai_sanitize(target_faction),
        twai_sanitize(context_summary)
    );
    twai_write_event(twai_r2.tag .. " " .. json);
end;

function twai_rome2_init()
    if twai_r2.initialized then
        return;
    end;
    twai_r2.initialized = true;

    local m1 = twai_require_mod("twai_r2_planner");
    local m2 = twai_require_mod("twai_r2_extender");
    local m3 = twai_require_mod("twai_r2_diplomacy");
    local m4 = twai_require_mod("twai_r2_console");
    local m5 = twai_require_mod("twai_r2_battle");

    twai_load_feature_config();
    if twai_r2_extender and twai_r2_extender.load_processed_ids then
        twai_r2_extender.load_processed_ids(twai_r2);
    end;

    local io_available = (io ~= nil and io.open ~= nil);
    local f = twai_r2.features;
    twai_write_event(
        twai_r2.tag .. " BRIDGE_LOADED v0.9.0 io_open=" .. tostring(io_available) ..
        " clones=" .. tostring(m1) .. "/" .. tostring(m2) .. "/" .. tostring(m3) .. "/" .. tostring(m4) ..
        " battle=" .. tostring(m5) ..
        " cfg=" .. tostring(f.planner) .. "/" .. tostring(f.extender) .. "/" .. tostring(f.diplomacy) .. "/" .. tostring(f.console) .. "/" .. tostring(f.battle)
    );

    local helpers;
    helpers = {
        write_event = twai_write_event,
        reload_config = twai_load_feature_config,
        get_turn = twai_get_turn,
        advance_human_turn = twai_advance_human_turn,
        infer_campaign = twai_infer_campaign_id,
        get_game_interface = twai_get_game_interface,
        build_faction_context = twai_build_faction_context,
        emit_event = twai_emit_event,
        planner_info = {
            protocol_version = twai_r2.protocol_version,
            get_turn = twai_get_turn,
            infer_campaign = twai_infer_campaign_id,
            get_active_wars = function()
                local list = {};
                for fac, active in pairs(twai_r2.active_wars) do
                    if active then
                        table.insert(list, fac);
                    end;
                end;
                table.sort(list);
                return list;
            end
        },
        poll_commands = function()
            if not (twai_r2.features.extender or twai_r2.features.console) then
                return;
            end;
            if twai_r2_extender and twai_r2_extender.poll_commands and twai_r2_console and twai_r2_console.execute then
                twai_r2_extender.poll_commands(twai_r2, function(line)
                    twai_r2_console.execute(line, twai_r2, helpers);
                end);
            end;
        end
    };

    local attached = 0;
    if twai_r2_diplomacy and twai_r2_diplomacy.register_listeners then
        attached = twai_r2_diplomacy.register_listeners(twai_r2, helpers);
    end;

    local battle_attached = 0;
    if twai_r2_battle and twai_r2_battle.register_listeners then
        battle_attached = twai_r2_battle.register_listeners(twai_r2);
    end;

    twai_write_event(twai_r2.tag .. " BRIDGE_READY listeners=" .. tostring(attached) .. " battle_listeners=" .. tostring(battle_attached));
end;
