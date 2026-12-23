--------------------------------------------------
--
--	Battle_Script_Header.lua (TW-AI-Hub Level 2 Battle VM Probe & Safe Hook, v0.9.0)
--
--------------------------------------------------
--	Loads the standard Rome II battle script library intact first, then runs
--	a crash-hardened, pcall-wrapped Level 2 Battle VM probe (NO string.find / string.sub).
--

function force_require(file)
	package.loaded[file] = nil;
	require (file);
end;

force_require("lua_scripts.lib_types");

__game_mode = __lib_type_battle;

-- path to the script folder
package.path = package.path .. ";data/Script/_Lib/?.lua"

-- header file
force_require("Lib_Header");

-- Attach TW-AI-Hub Level 2 Battle VM probe safely AFTER Lib_Header is loaded.
pcall(function()
	local ok = pcall(function()
		package.loaded["data.lua_scripts.twai_r2_battle"] = nil;
		require("data.lua_scripts.twai_r2_battle");
	end);
	if not ok then
		pcall(function()
			package.loaded["lua_scripts.twai_r2_battle"] = nil;
			require("lua_scripts.twai_r2_battle");
		end);
	end;
	if twai_r2_battle and twai_r2_battle.init_battle_vm then
		twai_r2_battle.init_battle_vm();
	end;
end);
