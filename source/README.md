# Populous: New Beginning — source code

Source code of an unofficial, free fan project by Krampus: a real-time strategy game in Unity 6 (C#) that plays like
*Populous: The Beginning* and goes further (8 tribes, bigger maps, random maps, a new AI).
Not affiliated with or endorsed by Electronic Arts or Bullfrog Productions. Populous is a trademark of Electronic Arts.

**This is not the whole Unity project and does not open as a playable game.** It has no graphics, sounds, levels, texts or
numbers of the original game, nor the paid packages the interface uses (Evo UI, Quantum Console). To play:
[releases](https://github.com/NightTerror1721/Populous-New-Beginning-Releases/releases).

| Folder | What |
|---|---|
| `Assets/Populous/Core` | The game without an engine: `Simulation` (deterministic, fixed point), `AI`, `Data`, `Formats` and `Conversion` (read the player's own copy) |
| `Assets/Populous/Game` | What needs Unity: `Presentation`, `UI`, `Audio`, `Input`, `App` |
| `Assets/Populous/Editor`, `Resources`, `Content` | Unity editor tools, shaders, AI parameters |
| `Assets/Libraries/BinJson2` | Data files, in JSON and binary |
| `Tools/AiLeague` | AI against AI matches (needs a level and the definitions, not included) |

Build the engine-free part (.NET SDK 8 or later): `dotnet build build/Core.csproj`.

This folder is generated again with every released version, so pull requests cannot be merged here.
Bugs and ideas: [issues](https://github.com/NightTerror1721/Populous-New-Beginning-Releases/issues).

## Licence

Copyright (C) 2026 Krampus. Free software under the [GNU General Public License, version 3](LICENSE) or, at your option, any later version. No warranty.

Additional permission under section 7 of the GPL: you may combine this program with the Unity engine and its packages, Evo UI and
Quantum Console, and convey the result. Those are not under the GPL and keep their own terms.

The licence covers the author's code only. It gives no right over *Populous: The Beginning*, its data, names or trademarks, which belong
to their owners. `Tools/Lua/src/*.patch` changes Lua, which has the MIT licence (Copyright (C) 1994-2026 Lua.org, PUC-Rio).
