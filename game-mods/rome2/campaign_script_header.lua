--------------------------------------------------
--
--	Campaign_Script_Header.lua (clean vanilla passthrough)
--
--------------------------------------------------
--	Loads the standard Rome II campaign script library intact.
--	TW-AI-Hub attaches exclusively via all_scripted.lua after
--	export_triggers so campaign intro cutscenes and Escape skip
--	handlers (e.g. Caesar in Gaul) are never disturbed.
--

function force_require(file)
	package.loaded[file] = nil;
	require (file);
end;

force_require("lua_scripts.lib_types");

__game_mode = __lib_type_campaign;

-- path to the script folder
package.path = package.path .. ";data/Script/_Lib/?.lua"

-- header file
force_require("Lib_Header");
