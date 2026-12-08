# ExoddusMod – Oddworld: Soulstorm "Exoddus Edition"

An unofficial fan mod for **Oddworld: Soulstorm Enhanced Edition** that brings back some abilities from
*Abe's Exoddus* and aims for a funnier game.

![ExoddusMod](installer/assets/cover.jpg)

## Features

| Key | What it does |
|---|---|
| F1 | Drink Brew; possess the gas cloud with the orb, hold Chant again to detonate it |
| F2 | One-tap actions: tying, pickpocketing, untying, healing, closing help |
| F3, Space | Skip any cutscene or video with one tap |
| F4 | Show or hide the mod's on-screen information |
| F5 | Stacks of 99; items are kept from level to level |
| F6 | 10 of every item (cheat) |
| F7 | Invincibility, zappers included (cheat) |
| F8 / F9 | Previous / next checkpoint (cheat) |
| F10 | Game speed x1 / x2 / x5 / x10 (cheat) |
| Chant | Steer the orb; if only background sligs can be reached, the nearest is possessed by itself |
| A / D | Possessed background slig: walk on safe platforms (experimental) |
| RMB, S+RMB | Possessed background slig: aim to the side / shoot at Abe's platform |

Without a key: mines explode when hit, blasted or burned; zapper orbs can be destroyed; prompts show keyboard
keys while you use the keyboard; the camera zooms in on a possessed background slig (experimental); the menus
list the mod's controls. Each feature can be switched off in `BepInEx\config\local.exoddusmod.cfg`.

## Legal

- Not affiliated with, supported or approved by Oddworld Inhabitants. Oddworld, Abe and the related names,
  characters and trademarks belong to their owners.
- For use with a purchased copy of the game. The game's files are not included and not modified.
- Free of charge; selling it or distributing it for money is not allowed.
- No licence is granted for this repository's own code: all rights reserved. Third-party components and their
  licences are listed in [`installer/licenses`](installer/licenses/NOTICES.txt).
- Provided "as is", without warranty. It may cause faults, crashes or loss of saves; use it at your own risk.

## Use of AI

The code, tests, documentation and installer were largely made with artificial intelligence (Anthropic Claude,
OpenAI ChatGPT/Codex), following human ideas, direction and play-testing. The cover picture was made with AI
as well.

## Building

This folder has to sit inside the game folder (`<game>\ExoddusMod`). The game needs **BepInEx 6 (IL2CPP,
be.793)** installed and started at least once, because the plugin references the generated `BepInEx\interop`
assemblies.

```powershell
dotnet run --project tests/ExoddusMod.Core.Tests
```

```powershell
python -I tools/deploy.py
```

To build the installer (`dist\ExoddusMod-Setup-<version>.exe`), put the official BepInEx package into
`downloads\bepinex-793` (not part of this repository), then run:

```powershell
python -I installer/build.py
```

## Layout

- `src/ExoddusMod.Core` – logic independent of the game, covered by `tests/`
- `src/ExoddusMod.Plugin` – the BepInEx plugin
- `installer/` – the installer (English and Hungarian)
- `tools/` – analysis and helper scripts
- `docs/` – plans and development notes
