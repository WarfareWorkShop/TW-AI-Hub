--[[
Import all the lua scripts (TW-AI-Hub universal hook)
--]]

local triggers = require "data.lua_scripts.export_triggers"
local ancillaries  = require "data.lua_scripts.export_ancillaries"
local historic_characters = require "data.lua_scripts.export_historic_characters"
local missions = require "data.lua_scripts.export_missions"
local encyclopedia = require "data.lua_scripts.export_encyclopedia"
local experience = require "data.lua_scripts.export_experience"
local political = require "data.lua_scripts.export_political_triggers"

events = triggers.events

-- Attach TW-AI-Hub bridge safely for ALL Rome II campaigns (Grand Campaign, Imperator Augustus, DLCs).
local twai_ok, twai_err = pcall(function()
	local loaded = pcall(function()
		package.loaded["data.lua_scripts.twai_rome2_bridge"] = nil;
		require("data.lua_scripts.twai_rome2_bridge");
	end);
	if not loaded then
		package.loaded["lua_scripts.twai_rome2_bridge"] = nil;
		require("lua_scripts.twai_rome2_bridge");
	end;
	if twai_rome2_init then
		twai_rome2_init();
	end;
end);

if not twai_ok and out and out.ting then
	out.ting("[TWAI_ROME2] ALL_SCRIPTED_LOAD_ERROR: " .. tostring(twai_err));
end;
