-- TW-AI-Hub Level 2 Battle VM Controller for Total War: Rome II (Lua 5.1, v1.2.0-beta)
-- Runs inside the real Rome II Battle Script VM via:
--   1. Campaign battles: game:add_custom_battlefield("twaihub", ..., "twaihub/twai_r2_battle_vm.lua", ...)
--   2. Custom battles:   UICreated("Battle UI") after FrontEnd UI -> require("twaihub.twai_r2_battle_vm")
-- Battle VM hook pattern inspired by twaitwai/TWAI-Rome2_Battle-AI (MIT License).
--
-- Hard stability guarantees:
--   - ZERO string.find() or string.sub() calls (Empire.Retail.dll CA_LUA_WRAPPER safety).
--   - Every engine/unitcontroller/planner call wrapped in pcall().
--   - Emergency kill-switch: create "twai_r2_l2_off.txt" in the Rome II folder to disable Level 2 execution.
--   - Never takes control away from a human player's own manually-commanded army.

if rawget(_G, "twai_r2_bvm_active") then
    return {};
end;

-- CRITICAL SAFETY GUARD:
-- NEVER load Battle_Script_Header / Lib_Header unless we are inside the real Battle Script VM
-- where empire_battle exists! Loading Battle_Script_Header inside the UI/Trigger VM (e.g. Custom Battles)
-- corrupts __game_mode and breaks general ability buttons & battle-end triggers.
if empire_battle == nil or type(empire_battle.new) ~= "function" then
    return {};
end;

rawset(_G, "twai_r2_bvm_active", true);

local bvm = {
    version = "1.2.0-beta",
    state_file = "twai_rome2_battle_state.json",
    probe_file = "twai_rome2_battle_probe.json",
    directives_file = "twai_rome2_battle_directives.jsonl",
    acks_file = "twai_rome2_battle_acks.log",
    log_file = "twai_rome2_battle.log",
    config_file = "twai_rome2_config.txt",
    kill_switch_file = "twai_r2_l2_off.txt",
    phase = "deploy",
    tick_count = 0,
    start_time = 0,
    processed_directives = {},
    active_controllers = {},
    active_planners = {},
    enabled = true
};

local function bvm_escape(str)
    local s = tostring(str or "");
    s = string.gsub(s, "\\", "\\\\");
    s = string.gsub(s, "\"", "\\\"");
    s = string.gsub(s, "[\r\n]", " ");
    return s;
end;

local function bvm_append(filename, line)
    pcall(function()
        if io and io.open then
            local f = io.open(filename, "a");
            if f then
                f:write(line .. "\n");
                f:flush();
                f:close();
            end;
        end;
    end);
end;

local function bvm_write_all(filename, text)
    pcall(function()
        if io and io.open then
            local f = io.open(filename, "w");
            if f then
                f:write(text);
                f:flush();
                f:close();
            end;
        end;
    end);
end;

local function bvm_file_exists(filename)
    local ok, exists = pcall(function()
        if not (io and io.open) then return false; end;
        local f = io.open(filename, "r");
        if f then f:close(); return true; end;
        return false;
    end);
    return ok and exists == true;
end;

local function bvm_check_enabled()
    if bvm_file_exists(bvm.kill_switch_file) then
        bvm.enabled = false;
        return false;
    end;
    pcall(function()
        if not (io and io.open) then return; end;
        local f = io.open(bvm.config_file, "r");
        if not f then return; end;
        local content = f:read("*a");
        f:close();
        if type(content) == "string" then
            local b_on = true;
            local l2_on = true;
            for line in string.gmatch(content, "[^\r\n]+") do
                local k, v = string.match(line, "^%s*([^=%s]+)%s*=%s*([^%s]+)%s*$");
                if k == "battle" then
                    b_on = (v == "1" or v == "true");
                elseif k == "battle_l2" then
                    l2_on = (v == "1" or v == "true");
                end;
            end;
            bvm.enabled = (b_on and l2_on);
        end;
    end);
    return bvm.enabled;
end;

local function bvm_now()
    local ok, t = pcall(function() return os and os.time and os.time() or 0; end);
    if ok and type(t) == "number" then return t; end;
    return 0;
end;

-- Safely initialize Battle_Script_Header and battle_manager in the real Battle Script VM.
pcall(function() require("lua_scripts.Battle_Script_Header"); end);

local bm = nil;
pcall(function()
    if rawget(_G, "bm") ~= nil then
        bm = rawget(_G, "bm");
    elseif battle_manager and empire_battle and type(battle_manager.new) == "function" and type(empire_battle.new) == "function" then
        bm = battle_manager:new(empire_battle:new());
    end;
end);

local function bvm_write_probe()
    local has_eb = (empire_battle ~= nil);
    local has_bm = (bm ~= nil or battle_manager ~= nil);
    local has_sai = (script_ai_planner ~= nil);
    local has_cond = (conditions ~= nil);
    local has_eff = (effect ~= nil);
    local io_open = (io ~= nil and io.open ~= nil);
    local json = string.format(
        "{\"version\":\"%s\",\"gameMode\":\"battle_vm\",\"ioOpen\":%s,\"hasEmpireBattle\":%s,\"hasBattleManager\":%s,\"hasScriptAiPlanner\":%s,\"hasConditions\":%s,\"hasEffect\":%s,\"canLoadBattleHeader\":true,\"rawNotes\":\"level2_vm_active\"}",
        bvm_escape(bvm.version),
        tostring(io_open),
        tostring(has_eb),
        tostring(has_bm),
        tostring(has_sai),
        tostring(has_cond),
        tostring(has_eff)
    );
    bvm_write_all(bvm.probe_file, json .. "\n");
    bvm_append(bvm.log_file, "[TWAI_R2_BATTLE] LEVEL2_VM_PROBE " .. json);
end;

local function bvm_classify_unit(unit)
    local is_cav = false;
    local is_mis = false;
    pcall(function()
        if type(unit.is_cavalry) == "function" and unit:is_cavalry() then is_cav = true; end;
    end);
    pcall(function()
        if not is_cav and type(unit.ammo_left) == "function" and unit:ammo_left() > 0 then is_mis = true; end;
    end);
    return is_cav, is_mis;
end;

local function bvm_collect_side(alliance, is_player_alliance)
    local info = {
        alliance = alliance,
        is_player = is_player_alliance,
        total = 0,
        active = 0,
        routing = 0,
        infantry = 0,
        missile = 0,
        cavalry = 0,
        hp_sum = 0,
        x_sum = 0,
        z_sum = 0,
        pos_count = 0,
        gen_alive = false,
        gen_hp = 0,
        gen_x = 0,
        gen_z = 0,
        ai_armies = {},
        active_units = {},
        cavalry_units = {},
        missile_units = {},
        infantry_units = {}
    };

    pcall(function()
        local armies = alliance:armies();
        if not armies then return; end;
        local acount = armies:count();
        for a = 1, acount do
            local army = armies:item(a);
            if army then
                local is_human_army = false;
                pcall(function()
                    if type(army.is_player_controlled) == "function" then
                        is_human_army = army:is_player_controlled();
                    elseif is_player_alliance and a == 1 then
                        is_human_army = true;
                    end;
                end);
                if not is_human_army then
                    table.insert(info.ai_armies, army);
                end;

                local units = army:units();
                if units then
                    local ucount = units:count();
                    for u = 1, ucount do
                        local unit = units:item(u);
                        if unit then
                            info.total = info.total + 1;
                            local routing = false;
                            local hp = 1.0;
                            pcall(function()
                                if type(unit.is_routing) == "function" and unit:is_routing() then routing = true; end;
                                if type(unit.is_shattered) == "function" and unit:is_shattered() then routing = true; end;
                            end);
                            pcall(function()
                                if type(unit.unary_hitpoints) == "function" then
                                    hp = unit:unary_hitpoints();
                                elseif type(unit.number_of_men_alive) == "function" and type(unit.initial_number_of_men) == "function" then
                                    local init_m = unit:initial_number_of_men();
                                    if init_m > 0 then hp = unit:number_of_men_alive() / init_m; end;
                                end;
                            end);
                            info.hp_sum = info.hp_sum + (hp * 100.0);

                            local ux, uz = nil, nil;
                            pcall(function()
                                local pos = unit:position();
                                if pos then
                                    ux = pos:get_x();
                                    uz = pos:get_z();
                                end;
                            end);

                            if routing or hp <= 0.01 then
                                info.routing = info.routing + 1;
                            else
                                info.active = info.active + 1;
                                if ux and uz then
                                    info.x_sum = info.x_sum + ux;
                                    info.z_sum = info.z_sum + uz;
                                    info.pos_count = info.pos_count + 1;
                                end;
                                local is_cav, is_mis = bvm_classify_unit(unit);
                                if is_cav then
                                    info.cavalry = info.cavalry + 1;
                                    if not is_human_army then table.insert(info.cavalry_units, { army = army, unit = unit }); end;
                                elseif is_mis then
                                    info.missile = info.missile + 1;
                                    if not is_human_army then table.insert(info.missile_units, { army = army, unit = unit }); end;
                                else
                                    info.infantry = info.infantry + 1;
                                    if not is_human_army then table.insert(info.infantry_units, { army = army, unit = unit }); end;
                                end;
                                if not is_human_army then
                                    table.insert(info.active_units, { army = army, unit = unit });
                                end;
                            end;

                            if u == 1 and a == 1 then
                                info.gen_alive = (not routing and hp > 0.01);
                                info.gen_hp = math.floor(hp * 100.0 + 0.5);
                                if ux and uz then
                                    info.gen_x = ux;
                                    info.gen_z = uz;
                                end;
                            end;
                        end;
                    end;
                end;
            end;
        end;
    end);

    return info;
end;

local function bvm_snapshot()
    if not bm then return nil, nil; end;
    local player_side, enemy_side = nil, nil;
    pcall(function()
        local alliances = bm:alliances();
        if not alliances or alliances:count() < 2 then return; end;
        local p_idx = 1;
        pcall(function()
            if type(bm.get_player_alliance_num) == "function" then
                p_idx = bm:get_player_alliance_num();
            end;
        end);
        local e_idx = (p_idx == 1) and 2 or 1;
        local p_all = alliances:item(p_idx);
        local e_all = alliances:item(e_idx);
        if p_all then player_side = bvm_collect_side(p_all, true); end;
        if e_all then enemy_side = bvm_collect_side(e_all, false); end;
    end);
    return player_side, enemy_side;
end;

local function bvm_export_state(player_side, enemy_side)
    if not (player_side and enemy_side) then return; end;
    local p_avg = player_side.total > 0 and math.floor(player_side.hp_sum / player_side.total + 0.5) or 0;
    local e_avg = enemy_side.total > 0 and math.floor(enemy_side.hp_sum / enemy_side.total + 0.5) or 0;
    local px = player_side.pos_count > 0 and math.floor(player_side.x_sum / player_side.pos_count) or 0;
    local pz = player_side.pos_count > 0 and math.floor(player_side.z_sum / player_side.pos_count) or 0;
    local ex = enemy_side.pos_count > 0 and math.floor(enemy_side.x_sum / enemy_side.pos_count) or 0;
    local ez = enemy_side.pos_count > 0 and math.floor(enemy_side.z_sum / enemy_side.pos_count) or 0;
    local elapsed = bvm_now() - bvm.start_time;
    if elapsed < 0 then elapsed = 0; end;

    local json = string.format(
        "{\"version\":\"%s\",\"phase\":\"%s\",\"elapsedSeconds\":%d,\"level2Active\":true,\"player\":{\"total\":%d,\"active\":%d,\"routing\":%d,\"infantry\":%d,\"missile\":%d,\"cavalry\":%d,\"avgHealthPct\":%d,\"centerX\":%d,\"centerZ\":%d,\"generalAlive\":%s,\"generalHealthPct\":%d},\"enemy\":{\"total\":%d,\"active\":%d,\"routing\":%d,\"infantry\":%d,\"missile\":%d,\"cavalry\":%d,\"avgHealthPct\":%d,\"centerX\":%d,\"centerZ\":%d,\"generalAlive\":%s,\"generalHealthPct\":%d}}",
        bvm_escape(bvm.version),
        bvm_escape(bvm.phase),
        elapsed,
        player_side.total, player_side.active, player_side.routing, player_side.infantry, player_side.missile, player_side.cavalry, p_avg, px, pz, tostring(player_side.gen_alive), player_side.gen_hp,
        enemy_side.total, enemy_side.active, enemy_side.routing, enemy_side.infantry, enemy_side.missile, enemy_side.cavalry, e_avg, ex, ez, tostring(enemy_side.gen_alive), enemy_side.gen_hp
    );
    bvm_write_all(bvm.state_file, json .. "\n");
end;

local function bvm_release_all()
    for i = 1, #bvm.active_controllers do
        local uc = bvm.active_controllers[i];
        pcall(function()
            if uc and type(uc.release_control) == "function" then
                uc:release_control();
            end;
        end);
    end;
    bvm.active_controllers = {};
    for i = 1, #bvm.active_planners do
        local pl = bvm.active_planners[i];
        pcall(function()
            if pl and type(pl.clear) == "function" then
                pl:clear();
            end;
        end);
    end;
    bvm.active_planners = {};
end;

local function bvm_make_controller(army, unit)
    local uc = nil;
    pcall(function()
        uc = army:create_unit_controller();
        if uc then
            uc:add_units(unit);
            uc:take_control();
            table.insert(bvm.active_controllers, uc);
        end;
    end);
    return uc;
end;

local function bvm_execute_directive(code, role, player_side, enemy_side)
    if code == "ADVISE_ONLY" then
        return "ADVISE_ONLY", 0;
    end;
    if code == "RELEASE_AI" then
        bvm_release_all();
        return "RELEASED_TO_VANILLA_AI", 0;
    end;

    -- Choose the AI-controlled side: Enemy role commands enemy AI army; Ally role only commands AI allied armies (never human units).
    local own_side = (role == "Ally") and player_side or enemy_side;
    local opp_side = (role == "Ally") and enemy_side or player_side;
    if not (own_side and opp_side) or #own_side.active_units == 0 then
        return "NO_AI_UNITS_AVAILABLE", 0;
    end;

    local ox = own_side.pos_count > 0 and (own_side.x_sum / own_side.pos_count) or 0;
    local oz = own_side.pos_count > 0 and (own_side.z_sum / own_side.pos_count) or 0;
    local tx = opp_side.pos_count > 0 and (opp_side.x_sum / opp_side.pos_count) or ox;
    local tz = opp_side.pos_count > 0 and (opp_side.z_sum / opp_side.pos_count) or oz;
    local commanded = 0;

    if code == "HOLD_LINE" or code == "PROTECT_GENERAL" then
        local px = (code == "PROTECT_GENERAL" and own_side.gen_alive) and own_side.gen_x or ox;
        local pz = (code == "PROTECT_GENERAL" and own_side.gen_alive) and own_side.gen_z or oz;
        local radius = (code == "PROTECT_GENERAL") and 70 or 160;
        pcall(function()
            local planner = own_side.alliance:create_ai_unit_planner();
            if planner then
                for i = 1, #own_side.active_units do
                    local entry = own_side.active_units[i];
                    pcall(function() planner:add_units(entry.unit); commanded = commanded + 1; end);
                end;
                if commanded > 0 and v then
                    planner:defend_position(v(px, pz), radius);
                    table.insert(bvm.active_planners, planner);
                end;
            end;
        end);
        return (commanded > 0) and "EXECUTED_LEVEL2" or "PLANNER_SKIPPED", commanded;
    end;

    if code == "FLANK_RIGHT" or code == "FLANK_LEFT" then
        local offset_x = (code == "FLANK_RIGHT") and 150 or -150;
        local target_group = (#own_side.cavalry_units > 0) and own_side.cavalry_units or own_side.infantry_units;
        for i = 1, #target_group do
            local entry = target_group[i];
            local uc = bvm_make_controller(entry.army, entry.unit);
            if uc and v then
                pcall(function()
                    uc:goto_location(v(tx + offset_x, tz), true);
                    commanded = commanded + 1;
                end);
            end;
        end;
        return (commanded > 0) and "EXECUTED_LEVEL2" or "NO_FLANK_UNITS", commanded;
    end;

    if code == "PRESS_CENTER" then
        local target_unit = nil;
        pcall(function()
            local opp_armies = opp_side.alliance:armies();
            if opp_armies and opp_armies:count() >= 1 then
                local oa = opp_armies:item(1);
                local ou = oa and oa:units();
                if ou and ou:count() >= 1 then
                    for j = 1, ou:count() do
                        local cand = ou:item(j);
                        local ok_r, is_r = pcall(function() return cand:is_routing(); end);
                        if cand and not (ok_r and is_r) then
                            target_unit = cand;
                            break;
                        end;
                    end;
                end;
            end;
        end);
        for i = 1, #own_side.infantry_units do
            local entry = own_side.infantry_units[i];
            local uc = bvm_make_controller(entry.army, entry.unit);
            if uc then
                pcall(function()
                    if target_unit then
                        uc:attack_unit(target_unit, true, true);
                    elseif v then
                        uc:goto_location(v(tx, tz), true);
                    end;
                    commanded = commanded + 1;
                end);
            end;
        end;
        for i = 1, #own_side.missile_units do
            local entry = own_side.missile_units[i];
            local uc = bvm_make_controller(entry.army, entry.unit);
            if uc then
                pcall(function() uc:fire_at_will(true); commanded = commanded + 1; end);
            end;
        end;
        return (commanded > 0) and "EXECUTED_LEVEL2" or "NO_ASSAULT_UNITS", commanded;
    end;

    if code == "SKIRMISH" then
        for i = 1, #own_side.missile_units do
            local entry = own_side.missile_units[i];
            local uc = bvm_make_controller(entry.army, entry.unit);
            if uc then
                pcall(function()
                    uc:fire_at_will(true);
                    uc:change_behaviour_active("skirmish", true);
                    commanded = commanded + 1;
                end);
            end;
        end;
        return (commanded > 0) and "EXECUTED_LEVEL2" or "NO_MISSILE_UNITS", commanded;
    end;

    if code == "WITHDRAW_REFORM" then
        local dz = (oz >= tz) and 150 or -150;
        for i = 1, #own_side.active_units do
            local entry = own_side.active_units[i];
            local uc = bvm_make_controller(entry.army, entry.unit);
            if uc and v then
                pcall(function()
                    uc:goto_location(v(ox, oz + dz), true);
                    commanded = commanded + 1;
                end);
            end;
        end;
        return (commanded > 0) and "EXECUTED_LEVEL2" or "NO_WITHDRAW_UNITS", commanded;
    end;

    return "UNKNOWN_DIRECTIVE", 0;
end;

local function bvm_poll_directives(player_side, enemy_side)
    pcall(function()
        if not (io and io.open) then return; end;
        local f = io.open(bvm.directives_file, "r");
        if not f then return; end;
        local content = f:read("*a");
        f:close();
        if type(content) ~= "string" or content == "" then return; end;

        for raw_line in string.gmatch(content, "[^\r\n]+") do
            local parts = {};
            for field in string.gmatch(raw_line .. "|", "([^|]*)|") do
                table.insert(parts, field);
            end;
            if parts[1] == "DIRECTIVE" and #parts >= 4 then
                local did = parts[2];
                local code = parts[3];
                local role = parts[4];
                if did ~= "" and not bvm.processed_directives[did] then
                    bvm.processed_directives[did] = true;
                    local status, count = bvm_execute_directive(code, role, player_side, enemy_side);
                    bvm_append(bvm.acks_file, "BACK|" .. did .. "|" .. status .. "|" .. code .. "|" .. role .. "|units=" .. tostring(count));
                end;
            end;
        end;
    end);
end;

-- Main initialization inside the Battle Script VM.
bvm.start_time = bvm_now();
bvm_check_enabled();
bvm_write_probe();

if bm and bvm.enabled then
    pcall(function()
        if type(bm.register_phase_change_callback) == "function" then
            bm:register_phase_change_callback("Deployment", function() bvm.phase = "deploy"; end);
            bm:register_phase_change_callback("Deployed", function() bvm.phase = "battle"; end);
            bm:register_phase_change_callback("VictoryCountdown", function()
                bvm.phase = "victory";
                bvm_release_all();
            end);
            bm:register_phase_change_callback("Complete", function()
                bvm.phase = "complete";
                bvm_release_all();
            end);
        end;
    end);

    pcall(function()
        if type(bm.repeat_callback) == "function" then
            bm:repeat_callback(function()
                if not bvm_check_enabled() then return; end;
                bvm.tick_count = bvm.tick_count + 1;
                local p_side, e_side = bvm_snapshot();
                if p_side and e_side then
                    bvm_export_state(p_side, e_side);
                    bvm_poll_directives(p_side, e_side);
                end;
            end, 2500);
        end;
    end);
end;

return bvm;
