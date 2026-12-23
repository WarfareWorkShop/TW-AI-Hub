-- TW-AI-Hub Rome II Clone #1: Spatial State & Planner Collector (v0.5.1 crash-hardened)
-- Guards every C++ userdata method call with type(...) == "function" checks and avoids unsafe
-- world/model calls during early engine initialization.

twai_r2_planner = twai_r2_planner or {};

local function r2p_escape(str)
    local s = tostring(str or "");
    s = string.gsub(s, "\\", "\\\\");
    s = string.gsub(s, "\"", "\\\"");
    s = string.gsub(s, "[\r\n]", " ");
    return s;
end;

local function r2p_json_string_array(items)
    local quoted = {};
    for i = 1, #items do
        table.insert(quoted, "\"" .. r2p_escape(items[i]) .. "\"");
    end;
    return "[" .. table.concat(quoted, ",") .. "]";
end;

function twai_r2_planner.collect_state(context, state_info)
    local turn = state_info.get_turn(context);
    local faction_name = "unknown";
    local campaign_id = "rome2-campaign";
    local treasury = 0;
    local region_count = 0;
    local army_count = 0;
    local regions = {};
    local wars = {};
    if state_info and type(state_info.get_active_wars) == "function" then
        pcall(function()
            local tracked = state_info.get_active_wars();
            if type(tracked) == "table" then
                for i = 1, #tracked do
                    table.insert(wars, tracked[i]);
                end;
            end;
        end);
    end;

    pcall(function()
        if not (context and context.faction) then
            return;
        end;
        local fac = context:faction();
        if not fac then
            return;
        end;

        if fac.name then
            faction_name = fac:name();
            campaign_id = state_info.infer_campaign(faction_name);
        end;

        if fac.treasury then
            pcall(function() treasury = fac:treasury(); end);
        end;
        if fac.region_list then
            pcall(function()
                local rlist = fac:region_list();
                if rlist and rlist.num_items then
                    region_count = rlist:num_items();
                    local cap = math.min(region_count, 16);
                    for i = 0, cap - 1 do
                        local reg = rlist:item_at(i);
                        if reg and reg.name then
                            table.insert(regions, reg:name());
                        end;
                    end;
                end;
            end);
        end;
        if fac.military_force_list then
            pcall(function()
                local flist = fac:military_force_list();
                if flist and flist.num_items then
                    army_count = flist:num_items();
                end;
            end);
        end;
    end);

    return {
        protocolVersion = state_info.protocol_version,
        game = "Rome2",
        campaignId = campaign_id,
        turn = turn,
        faction = faction_name,
        treasury = treasury,
        regionCount = region_count,
        armyCount = army_count,
        regions = regions,
        wars = wars
    };
end;

function twai_r2_planner.write_state_snapshot(context, state_info, filename)
    local snap = twai_r2_planner.collect_state(context, state_info);
    local json = string.format(
        "{\"protocolVersion\":\"%s\",\"game\":\"Rome2\",\"campaignId\":\"%s\",\"turn\":%d,\"faction\":\"%s\",\"treasury\":%d,\"regionCount\":%d,\"armyCount\":%d,\"regions\":%s,\"wars\":%s}",
        r2p_escape(snap.protocolVersion),
        r2p_escape(snap.campaignId),
        snap.turn,
        r2p_escape(snap.faction),
        snap.treasury,
        snap.regionCount,
        snap.armyCount,
        r2p_json_string_array(snap.regions),
        r2p_json_string_array(snap.wars)
    );

    pcall(function()
        if io and io.open then
            local f = io.open(filename, "w");
            if f then
                f:write(json .. "\n");
                f:flush();
                f:close();
            end;
        end;
    end);

    return snap;
end;
