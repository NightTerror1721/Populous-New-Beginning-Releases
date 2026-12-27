# Populous: New Beginning

**An unofficial, free fan remake of *Populous: The Beginning* (Bullfrog, 1998) for Windows and Linux.** Lead your shaman and her tribe, reshape the land and wipe out your rivals, on a new engine built from scratch.

**[⬇ Download the latest version](https://github.com/NightTerror1721/Populous-New-Beginning-Releases/releases/latest)** · needs your own copy of the original game · **[Join the Discord](https://discord.gg/nUnc4fdnJd)**

![Two tribes fight around a temple while a spell strikes](images/battle.jpg)

## The game

You are the shaman of a tribe. Your followers give you mana, and mana charges your spells. Build huts so the tribe grows, train warriors, firewarriors, preachers and spies, win over the wildmen, worship at the stone heads for their power, and take the fight to the other tribes on foot, by boat or by balloon. The last tribe standing wins.

The aim is to play and look as the original did, and then go further.

| | |
| --- | --- |
| **Skirmish** | You against the computer, alone or in teams, on the original's multiplayer maps or on generated ones |
| **Up to 8 tribes** | The original had 4. Pick each tribe's colour, shaman and building style |
| **Map generator** | 18 kinds of land, from fjords and atolls to volcanoes and canals, with plenty of settings |
| **Computer players** | Seven skill levels and several characters (aggressor, archmage, trickster…), under the same rules as you |
| **Fog of war** | Unexplored land and line of sight, each one optional |
| **Watch a match** | Let the computer tribes fight and follow them with an automatic camera |
| **And also** | The spells of the original, Armageddon, save, load and autosave, and keys you can change |

**Not there yet:** the campaign and multiplayer. This is an early version (0.1), so expect rough edges.

| A tribe's village | Fog of war |
| --- | --- |
| ![Huts, a temple and a guard tower around the reincarnation site](images/village.jpg) | ![A small settlement surrounded by unexplored land](images/fog.jpg) |

![The skirmish screen: map, preview and players](images/skirmish.jpg)

## What you need

- **Your own copy of *Populous: The Beginning***, installed on your PC (GOG, Steam, EA/Epic or the 1998 CD). The download includes no file of it.
- Recommended: the community's [1.5 patch](https://www.populous3.info) on that copy. Without it the game works too; some sounds, music and pictures differ.
- 64-bit Windows 10/11 or Linux, and about 1 GB free.

The game is in English and Spanish.

## How to start

1. Download the file for your system from the [release](https://github.com/NightTerror1721/Populous-New-Beginning-Releases/releases/latest) (not "Source code"):
   - **Windows, installer:** the file ending in `windows-Setup.exe`. Run it.
   - **Windows, portable:** the file ending in `windows-Portable.zip`. Unpack the whole folder where you like, but not inside the original game's folder, and open `Populous New Beginning.exe`.
   - **Linux:** the file ending in `linux.AppImage`. Make it executable (`chmod +x`) and open it.

   Windows may say "Windows protected your PC", because the game is not signed: press *More info*, then *Run anyway*.
2. The launcher opens. Press *Play*. From then on it finds and installs new versions by itself.
3. The first time, the game looks for your copy. If it does not find it, choose the folder that holds `popTB.exe`.
4. It converts what it needs once, in less than a minute. Your copy is only read, never changed.

The `README.txt` in the game's folder has help for common problems and says where your saved games are.

Coming from 0.1.0 or 0.1.1? Those had no launcher: download the new version once, by hand. Your saved games and options are kept, and you can delete the old folder.

## Problems

Tell us in the #bug-reports channel of the [Discord server](https://discord.gg/nUnc4fdnJd), or open an [issue](https://github.com/NightTerror1721/Populous-New-Beginning-Releases/issues). Say your system, where your original copy comes from and what happened. `Player.log` helps, but read it before you attach it: it holds paths of your PC.

## Source code

From 0.1.6 on, the folder [`source`](source) holds the game's own code for the latest version; the code of an earlier one is in that release's "Source code" file. It is there to read, learn from and reuse, but it is not a complete Unity project: it has no graphics, sounds, levels or texts of the original, nor the paid packages of the interface. The part that needs no engine (simulation, AI) builds with .NET. Details: [source/README.md](source/README.md).

## Legal

Not affiliated with, endorsed by or supported by Electronic Arts or Bullfrog Productions. Populous is a trademark of Electronic Arts. The screenshots show the original's art, read from the player's own copy; it belongs to Electronic Arts.

The game (the files of each release) is free to play: see [LICENSE.txt](LICENSE.txt). The code in [`source`](source) is free software under the [GPL, version 3 or later](source/LICENSE). Third-party components: [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
