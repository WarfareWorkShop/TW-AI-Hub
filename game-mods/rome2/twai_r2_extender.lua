-- TW-AI-Hub Rome II Clone #2: Safe Script Extender Bridge (v0.8.0 crash-hardened)
-- Uses f:read("*a") + explicit f:close() before any writes (never calls f:lines() or re-entrant I/O).
-- Uses ONLY standard Lua string.gmatch (NEVER CA-overridden string.find / string.sub).

twai_r2_extender = twai_r2_extender or {};

function twai_r2_extender.append_file(filename, line)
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

function twai_r2_extender.read_all_lines(filename)
    local lines = {};
    pcall(function()
        if not (io and io.open) then
            return;
        end;
        local f = io.open(filename, "r");
        if not f then
            return;
        end;
        local content = f:read("*a");
        f:close();
        if type(content) ~= "string" or content == "" then
            return;
        end;
        for raw_line in string.gmatch(content, "[^\r\n]+") do
            if raw_line ~= "" then
                table.insert(lines, raw_line);
            end;
        end;
    end);
    return lines;
end;

function twai_r2_extender.write_ack(state, msg_id, status, detail)
    local safe_detail = string.gsub(tostring(detail or ""), "[\r\n|]", " ");
    local line = "ACK|" .. tostring(msg_id) .. "|" .. tostring(status) .. "|" .. safe_detail;
    twai_r2_extender.append_file(state.acks_file, line);
    if out and out.ting then
        pcall(function() out.ting(state.tag .. " " .. line); end);
    end;
end;

function twai_r2_extender.load_processed_ids(state)
    local lines = twai_r2_extender.read_all_lines(state.processed_file);
    for i = 1, #lines do
        state.processed_ids[lines[i]] = true;
    end;
end;

function twai_r2_extender.mark_processed(state, msg_id)
    state.processed_ids[msg_id] = true;
    twai_r2_extender.append_file(state.processed_file, msg_id);
end;

function twai_r2_extender.split_pipe(line)
    local parts = {};
    local src = tostring(line or "") .. "|";
    for field in string.gmatch(src, "([^|]*)|") do
        table.insert(parts, field);
    end;
    return parts;
end;

function twai_r2_extender.poll_commands(state, dispatch_fn)
    if not state.enabled then
        return;
    end;
    -- Read all lines & close handle completely BEFORE executing or writing processed/ack files.
    local lines = twai_r2_extender.read_all_lines(state.commands_file);
    for i = 1, #lines do
        dispatch_fn(lines[i]);
    end;
end;
