[English](README.en.md) | **Español**

# Plantilla mod — Total War: Warhammer III

- **Estado:** plantilla inicial sin empaquetar en `.pack` ni probada en el juego.
- **Motivo del puente externo:** Lua 5.1 en WH3 bloquea `io.open`, `os.execute` y sockets HTTP.
- **Siguiente paso real:** empaquetar `script/campaign/mod/twai_wh3_bridge.lua`, validar salida `out()` con el juego instalado y definir el canal de retorno hacia la UI de campaña (sin copiar código cerrado de *Living Diplomacy*).
