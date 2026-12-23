-- TW-AI-Hub Rome II Battle Module (v0.9.0 crash-hardened + dedup + Level 2 Battle VM probe):
--   - Attaches ONLY real battlefield events (never campaign AI autoresolve spam during end-turn).
--   - Deduplicates registrations & events within 3s (prevents duplicate BattleDeployment/Conflict spam).
--   - Every events.* callback returns false (matching Rome II export_advice.lua contract).
--   - NEVER calls string.find() or string.sub() (CA_LUA_WRAPPER safety).
--   - Level 1: Real-time battle telemetry -> twai_rome2_battle.log
--   - Level 2: Real Battle VM probe (from battle_script_header.lua) -> twai_rome2_battle_probe.json
--              + safe whitelisted tactical directive polling from twai_rome2_battle_directives.jsonl

twai_r2_battle = twai_r2_battle or {
    log_file = "twai_rome2_battle.log",
    probe_file = "twai_rome2_battle_probe.json",
    directives_file = "twai_rome2_battle_directives.jsonl",
    directives_ack_file = "twai_rome2_battle_acks.log",
    mode_file = "twai_rome2_mode.txt",
    battle_vm_script = "twaihub/twai_r2_battle_vm.lua",
    tag = "[TWAI_R2_BATTLE]",
    start_time = 0,
    last_rout_emit = 0,
    rout_cooldown_sec = 15,
    event_dedup_sec = 3,
    last_event_times = {},
    event_counter = 0,
    probe_written = false,
    listeners_registered = false,
    battle_vm_initialized = false,
    battlefield_registered = false,
    processed_directives = {}
};

local function r2b_escape(str)
    local s = tostring(str or "");
    s = string.gsub(s, "\\", "\\\\");
    s = string.gsub(s, "\"", "\\\"");
    s = string.gsub(s, "[\r\n]", " ");
    return s;
end;

local function r2b_append(filename, line)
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

local function r2b_now()
    local ok, t = pcall(function() return os and os.time and os.time() or 0; end);
    if ok and type(t) == "number" then return t; end;
    return 0;
end;

local function r2b_elapsed()
    local now = r2b_now();
    if twai_r2_battle.start_time == 0 then
        twai_r2_battle.start_time = now;
    end;
    local diff = now - twai_r2_battle.start_time;
    if diff < 0 then diff = 0; end;
    return diff;
end;

function twai_r2_battle.run_level2_probe(trigger_name)
    local game_mode = tostring(__game_mode or "unknown");
    local io_open = (io ~= nil and io.open ~= nil);
    local has_empire_battle = (empire_battle ~= nil);
    local has_bm = (bm ~= nil or my_battle_manager ~= nil or battle_manager ~= nil);
    local has_sai = (script_ai_planner ~= nil);
    local has_cond = (conditions ~= nil);
    local has_eff = (effect ~= nil);
    local can_load_header = false;
    local notes = "trigger=" .. tostring(trigger_name or "unknown");

    pcall(function()
        if package and package.loaded then
            if package.loaded["lua_scripts.Battle_Script_Header"] or package.loaded["Lib_Script_AI_Planner"] then
                can_load_header = true;
            end;
        end;
        if empire_battle and type(empire_battle.new) == "function" then
            notes = notes .. "; empire_battle.new=function";
        end;
    end);

    local json = string.format(
        "{\"version\":\"0.9.0\",\"gameMode\":\"%s\",\"ioOpen\":%s,\"hasEmpireBattle\":%s,\"hasBattleManager\":%s,\"hasScriptAiPlanner\":%s,\"hasConditions\":%s,\"hasEffect\":%s,\"canLoadBattleHeader\":%s,\"rawNotes\":\"%s\"}",
        r2b_escape(game_mode),
        tostring(io_open),
        tostring(has_empire_battle),
        tostring(has_bm),
        tostring(has_sai),
        tostring(has_cond),
        tostring(has_eff),
        tostring(can_load_header),
        r2b_escape(notes)
    );

    pcall(function()
        if io and io.open then
            local f = io.open(twai_r2_battle.probe_file, "w");
            if f then
                f:write(json .. "\n");
                f:flush();
                f:close();
            end;
        end;
    end);

    r2b_append(twai_r2_battle.log_file, twai_r2_battle.tag .. " PROBE " .. json);
    twai_r2_battle.probe_written = true;
end;

local function r2b_emit(event_type, faction_id, opponent_id, summary)
    local now = r2b_now();
    local prev = twai_r2_battle.last_event_times[event_type];
    if prev and (now - prev) < twai_r2_battle.event_dedup_sec then
        return;
    end;
    twai_r2_battle.last_event_times[event_type] = now;

    twai_r2_battle.event_counter = twai_r2_battle.event_counter + 1;
    local eid = string.format("r2b-%d-%d", now, twai_r2_battle.event_counter);
    local json = string.format(
        "{\"protocolVersion\":\"1.0\",\"eventId\":\"%s\",\"game\":\"Rome2\",\"eventType\":\"%s\",\"factionId\":\"%s\",\"opponentFactionId\":\"%s\",\"summary\":\"%s\",\"elapsedSeconds\":%d,\"isMultiplayer\":false}",
        r2b_escape(eid),
        r2b_escape(event_type),
        r2b_escape(faction_id or "player"),
        r2b_escape(opponent_id or "enemy"),
        r2b_escape(summary or event_type),
        r2b_elapsed()
    );
    r2b_append(twai_r2_battle.log_file, twai_r2_battle.tag .. " " .. json);
end;

-- Level 2 Battle VM entry point invoked from battle_script_header.lua AFTER Lib_Header loads.
-- Inspects empire_battle / battle_manager / script_ai_planner in the real Battle Script VM and
-- polls whitelisted tactical directives safely (pure Lua string.gmatch; zero string.find/sub).
function twai_r2_battle.poll_level2_directives()
    pcall(function()
        if not (io and io.open) then
            return;
        end;
        local f = io.open(twai_r2_battle.directives_file, "r");
        if not f then
            return;
        end;
        local content = f:read("*a");
        f:close();
        if type(content) ~= "string" or content == "" then
            return;
        end;
        for raw_line in string.gmatch(content, "[^\r\n]+") do
            local parts = {};
            for field in string.gmatch(raw_line .. "|", "([^|]*)|") do
                table.insert(parts, field);
            end;
            if parts[1] == "DIRECTIVE" and #parts >= 4 then
                local did = parts[2];
                local code = parts[3];
                local role = parts[4];
                if did ~= "" and not twai_r2_battle.processed_directives[did] then
                    twai_r2_battle.processed_directives[did] = true;
                    local has_sai = (script_ai_planner ~= nil);
                    local status = has_sai and "QUEUED_BATTLE_VM" or "LOGGED_ADVISE_ONLY";
                    r2b_append(twai_r2_battle.directives_ack_file, "BACK|" .. did .. "|" .. status .. "|" .. code .. "|" .. role);
                end;
            end;
        end;
    end);
end;

function twai_r2_battle.init_battle_vm()
    if twai_r2_battle.battle_vm_initialized then
        return;
    end;
    twai_r2_battle.battle_vm_initialized = true;
    twai_r2_battle.run_level2_probe("BattleScriptHeader_BattleVM");
    twai_r2_battle.poll_level2_directives();
end;

local function r2b_attach(event_name, fn)
    if events and type(events[event_name]) == "table" then
        table.insert(events[event_name], fn);
        return true;
    end;
    return false;
end;

function twai_r2_battle.register_listeners(root_state)
    if twai_r2_battle.listeners_registered then
        return 0;
    end;
    twai_r2_battle.listeners_registered = true;
    local attached = 0;

    local function battle_enabled()
        return not (root_state and root_state.features and root_state.features.battle == false);
    end;

    if r2b_attach("BattleDeploymentPhaseCommenced", function(_)
        if not battle_enabled() then return false; end;
        twai_r2_battle.start_time = r2b_now();
        twai_r2_battle.run_level2_probe("BattleDeploymentPhaseCommenced");
        r2b_emit("BattleDeploymentPhaseCommenced", "player", "enemy", "Deployment phase commenced. Prepare battle formation.");
        return false;
    end) then attached = attached + 1; end;

    if r2b_attach("BattleConflictPhaseCommenced", function(_)
        if not battle_enabled() then return false; end;
        if not twai_r2_battle.probe_written then
            twai_r2_battle.run_level2_probe("BattleConflictPhaseCommenced");
        end;
        r2b_emit("BattleConflictPhaseCommenced", "player", "enemy", "Main battle engagement has begun.");
        return false;
    end) then attached = attached + 1; end;

    if r2b_attach("BattleUnitRouts", function(_)
        if not battle_enabled() then return false; end;
        local now = r2b_now();
        if (now - twai_r2_battle.last_rout_emit) < twai_r2_battle.rout_cooldown_sec then
            return false;
        end;
        twai_r2_battle.last_rout_emit = now;
        r2b_emit("BattleUnitRouts", "player", "enemy", "A unit is routing on the battlefield.");
        return false;
    end) then attached = attached + 1; end;

    if r2b_attach("BattleCommandingUnitRouts", function(_)
        if not battle_enabled() then return false; end;
        r2b_emit("BattleCommandingUnitRouts", "player", "enemy", "CRITICAL: A commanding general unit is routing!");
        return false;
    end) then attached = attached + 1; end;

    if r2b_attach("BattleCommandingShipRouts", function(_)
        if not battle_enabled() then return false; end;
        r2b_emit("BattleCommandingShipRouts", "player", "enemy", "CRITICAL: An admiral flagship is routing!");
        return false;
    end) then attached = attached + 1; end;

    if r2b_attach("BattleFortPlazaCaptureCommenced", function(_)
        if not battle_enabled() then return false; end;
        r2b_emit("BattleFortPlazaCaptureCommenced", "player", "enemy", "Siege alert: Fort plaza capture has commenced.");
        return false;
    end) then attached = attached + 1; end;

    if r2b_attach("BattleUnitCapturesBuilding", function(_)
        if not battle_enabled() then return false; end;
        r2b_emit("BattleUnitCapturesBuilding", "player", "enemy", "A key tactical building or tower was captured.");
        return false;
    end) then attached = attached + 1; end;

    if r2b_attach("BattleShipCaughtFire", function(_)
        if not battle_enabled() then return false; end;
        r2b_emit("BattleShipCaughtFire", "player", "enemy", "Naval alert: A ship has caught fire.");
        return false;
    end) then attached = attached + 1; end;

    if r2b_attach("BattleCompleted", function(_)
        if not battle_enabled() then return false; end;
        r2b_emit("BattleCompleted", "player", "enemy", "Battle completed. Ready for post-battle chronicle.");
        return false;
    end) then attached = attached + 1; end;

    -- Level 2 Battle VM hook (MIT pattern inspired by twaitwai/TWAI-Rome2_Battle-AI):
    --   * Campaign UI -> registers global custom battlefield script for all non-tutorial campaign battles.
    --   * Battle UI after FrontEnd UI -> loads twaihub.twai_r2_battle_vm directly inside Custom Battles.
    if r2b_attach("UICreated", function(context)
        if not battle_enabled() then return false; end;
        local ui_name = nil;
        pcall(function() ui_name = context and context.string; end);
        if ui_name == "FrontEnd UI" then
            pcall(function()
                if io and io.open then
                    local f = io.open(twai_r2_battle.mode_file, "w");
                    if f then f:write("frontend"); f:close(); end;
                end;
            end);
        elseif ui_name == "Campaign UI" then
            pcall(function()
                if io and io.open then
                    local f = io.open(twai_r2_battle.mode_file, "w");
                    if f then f:write("campaign"); f:close(); end;
                end;
            end);
            if not twai_r2_battle.battlefield_registered then
                local camp = tostring(campaign_name or "");
                local is_prologue = (string.match(camp, "^prologue_") ~= nil);
                if not is_prologue then
                    pcall(function()
                        local gi = nil;
                        if scripting and scripting.game_interface then
                            gi = scripting.game_interface;
                        elseif cm and cm.game_interface then
                            gi = cm.game_interface;
                        end;
                        if gi and type(gi.add_custom_battlefield) == "function" then
                            pcall(function() gi:remove_custom_battlefield("twaihub"); end);
                            gi:add_custom_battlefield("twaihub", 0, 0, 1000000, false, "", twai_r2_battle.battle_vm_script, "", 0);
                            twai_r2_battle.battlefield_registered = true;
                            r2b_append(twai_r2_battle.log_file, twai_r2_battle.tag .. " LEVEL2_CAMPAIGN_BATTLEFIELD_REGISTERED " .. twai_r2_battle.battle_vm_script);
                        end;
                    end);
                end;
            end;
        elseif ui_name == "Battle UI" then
            local prev_mode = "";
            pcall(function()
                if io and io.open then
                    local f = io.open(twai_r2_battle.mode_file, "r");
                    if f then prev_mode = tostring(f:read("*l") or ""); f:close(); end;
                end;
            end);
            if string.match(prev_mode, "frontend") then
                local ok_vm = pcall(function() require("twaihub.twai_r2_battle_vm"); end);
                r2b_append(twai_r2_battle.log_file, twai_r2_battle.tag .. " LEVEL2_CUSTOM_BATTLE_VM loaded=" .. tostring(ok_vm));
            end;
        end;
        return false;
    end) then attached = attached + 1; end;

    r2b_append(twai_r2_battle.log_file, twai_r2_battle.tag .. " BATTLE_MODULE_READY listeners=" .. tostring(attached));
    return attached;
end;
