**English** | [Español](README.md)

# Mod Template — Total War: Warhammer III

- **Status:** starter template, not packed into `.pack` or tested in-game yet.
- **Why an external bridge:** WH3's Lua 5.1 sandbox blocks `io.open`, `os.execute`, and HTTP sockets.
- **Next real step:** pack `script/campaign/mod/twai_wh3_bridge.lua`, verify `out()` logging on an installed copy of Warhammer III, and design the return channel to campaign UI (without copying closed-source code from *Living Diplomacy*).
