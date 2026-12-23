-- TW-AI-Hub Rome II Clone #4: Safe Campaign Console Dispatcher (clean-room, zero GPL-3.0, zero loadstring/dofile)
-- Executes strictly whitelisted pipe-delimited commands only.

twai_r2_console = twai_r2_console or {};

function twai_r2_console.execute(line, state, helpers)
    local parts = twai_r2_extender.split_pipe(line);
    if parts[1] ~= "ACTION" or #parts < 6 then
        return;
    end;

    local msg_id = parts[2];
    local action = parts[3];
    local fac_a = parts[4];
    local fac_b = parts[5];
    local amount = tonumber(parts[6]) or 0;
    local preview = parts[7] or "";

    if msg_id == "" or state.processed_ids[msg_id] then
        return;
    end;

    if action == "none" then
        twai_r2_extender.mark_processed(state, msg_id);
        twai_r2_extender.write_ack(state, msg_id, "OK", "Reply logged: " .. preview);
        return;
    end;

    if action == "ping" or action == "notify" or action == "snapshot" then
        if state.features and not state.features.console and not state.features.extender then
            return;
        end;
    end;

    if action == "ping" then
        local turn = helpers.get_turn(nil);
        local camp = helpers.infer_campaign(fac_a);
        twai_r2_extender.mark_processed(state, msg_id);
        twai_r2_extender.write_ack(state, msg_id, "OK", "PONG turn=" .. tostring(turn) .. " campaign=" .. tostring(camp));
        return;
    end;

    if action == "notify" then
        helpers.write_event(state.tag .. " NOTIFY " .. preview);
        twai_r2_extender.mark_processed(state, msg_id);
        twai_r2_extender.write_ack(state, msg_id, "OK", "NOTIFIED " .. preview);
        return;
    end;

    if action == "snapshot" then
        if twai_r2_planner and twai_r2_planner.write_state_snapshot then
            local snap = twai_r2_planner.write_state_snapshot(nil, helpers.planner_info, state.state_file);
            twai_r2_extender.mark_processed(state, msg_id);
            twai_r2_extender.write_ack(state, msg_id, "OK", "SNAPSHOT turn=" .. tostring(snap.turn) .. " regions=" .. tostring(snap.regionCount));
            return;
        end;
    end;

    local gi = helpers.get_game_interface();
    if not gi then
        -- Defer until game_interface is ready instead of dropping the command.
        return;
    end;

    local ok, err = pcall(function()
        if action == "declare_war" then
            gi:force_declare_war(fac_a, fac_b);
        elseif action == "propose_trade" then
            gi:force_diplomacy(fac_a, fac_b, "trade agreement", true, true);
        elseif action == "propose_non_aggression" then
            gi:force_diplomacy(fac_a, fac_b, "non aggression pact", true, true);
        elseif action == "propose_peace" then
            gi:force_diplomacy(fac_a, fac_b, "peace", true, true);
        elseif action == "propose_alliance" then
            gi:force_diplomacy(fac_a, fac_b, "defensive alliance", true, true);
        elseif action == "send_gift" then
            if amount <= 0 or amount > 50000 then
                error("Gift amount out of safe range (1..50000).");
            end;
            gi:treasury_mod(fac_a, -amount);
            gi:treasury_mod(fac_b, amount);
        else
            error("Disallowed action: " .. tostring(action));
        end;
    end);

    twai_r2_extender.mark_processed(state, msg_id);
    if ok then
        twai_r2_extender.write_ack(state, msg_id, "EXECUTED", action .. " " .. fac_a .. "->" .. fac_b);
    else
        twai_r2_extender.write_ack(state, msg_id, "FAILED", tostring(err));
    end;
end;
