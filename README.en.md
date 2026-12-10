**English** · [Русский](README.md) · [Español](README.es.md)

# Sandustry Trainer

An external trainer for **single-player** Sandustry 0.6.1 on Windows.  
It does not modify game files: the game is launched with a Chromium debugging port and controlled over the DevTools Protocol.

Windows 10/11 · .NET Framework 4.x · MIT

![Trainer screenshot](docs/screenshot.png)

> ### This is a small vibe-coded project
>
> Built for personal use, quickly, without any production-grade process: no tests, no CI, no code review. The code is straightforward and a bit hacky in places. It works, but don't treat it as a reference implementation. Fork it, change it, break it and rebuild it — the MIT license allows that.

## Features

- **Gold ×1000** — physical gold at the cursor.
- **Fluxite ×25** — a fluxite vein at the cursor.
- **Spawn any resource** — every element in the game (ores, liquids, gases, powders) with a configurable amount from 1 to 20,000.
- **Infinite stamina**.
- **Noclip** — walk through terrain and structures.
- **Hotkeys** — open the window with `Insert` or `~`.
- **Rebindable actions** — bind any button to a key, including `Ctrl` / `Alt` / `Shift` combos.
- Dark UI, action log, settings persisted between launches.

## Hotkeys

| Key | Action |
|---|---|
| `Insert` | show / hide the trainer (in-game and in the trainer itself) |
| `~` (backtick key) | show / hide the trainer while the game window is active |
| "Клавиша" button | bind a key to an action |

In the binding dialog: `Delete` removes the binding, `Esc` cancels.

Hotkeys **do not block typing**: a bound letter is still typed normally. An action fires only while the game window is active and no text input is focused inside the game. For letters you type in chat or text fields, prefer a `Ctrl` / `Alt` combo to avoid accidental triggers.

## Requirements

- Windows 10/11 (x64).
- .NET Framework 4.x — included with Windows by default.
- Sandustry 0.6.1.
- Single-player only.

## Usage

1. Put `SandustryTrainer.exe` next to `Sandustry.exe` (if it is elsewhere, the trainer will ask for the game path).
2. Launch the trainer.
3. If the game is already running without the debugging port, the trainer offers to restart it — the game saves normally.
4. The trainer connects and enables debug mode. It does not load the world by itself: click Continue in the game and the trainer will pick up the loaded world automatically.
5. `Insert` / `~` toggles the trainer window.

Settings and key bindings are stored in `SandustryTrainer.json` next to the EXE.

## Building from source

Only .NET Framework 4.x is required (it ships with Windows):

```bat
build.cmd
```

The script uses `csc.exe` from `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319` and embeds the JS files from `src\resources` as resources.

Layout:

```
src/Trainer.cs                 — UI, CDP client, hotkeys
src/resources/bootstrap.js     — wrapper around the game's internal APIs
src/resources/gold.js          — gold spawn
src/resources/fluxite.js       — fluxite spawn
src/resources/spawn.js         — selected element spawn
src/resources/tick.js          — stamina / noclip
src/resources/list_elements.js — element list from the game
src/resources/elements.json    — embedded element list snapshot
```

## How it works

1. The game is launched with `--remote-debugging-port=9222`.
2. `debug.active` is enabled in `localStorage` and the page reloads.
3. The trainer connects to Chromium over WebSocket (CDP) and evaluates JS in the game context.
4. The scripts locate the game's internal modules and call their APIs to spawn elements and modify the player.

The game, its files and `app.asar` are not modified. No memory patching. Nothing is installed system-wide.

## Antivirus and SmartScreen

The EXE is not code-signed, so SmartScreen may warn you. The trainer also uses a global keyboard hook and a localhost connection, which can trigger false positives in some antivirus products. If you don't trust the prebuilt EXE, build it from source with a single `build.cmd`.

## Limitations

- Single-player only. Do not use it in multiplayer or any competitive mode.
- Targets Sandustry 0.6.1. Internal APIs may change in other versions.
- Technical elements (ids 2, 34, 38, 39, 40, 42) are hidden from the spawn list.
- Spawn position is taken from the last mouse position in the game.
- No auto-update: a new version is a new EXE in Releases.

## Disclaimer

Unofficial project, not affiliated with the Sandustry developers. Use at your own risk. All rights to the game and its assets belong to their respective owners; this repository contains no game files. The project is not intended to bypass DRM, protection or online play.

## License

MIT — see [LICENSE](LICENSE).
