# Infernal Eclipse of Ragnarok Pantheon · Pack 1.0.0

Terraria 1.4.4 · tModLoader 2026.10.3.1 · .NET 8 · Python 3.9+

[![Black Hole main menu](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/raw/1.0.0/docs/screenshots/menu_black_hole.png)](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/tree/1.0.0/docs/screenshots)

The optional Pantheon Keeper now has five phases. Survive a 20-second collapse to expose its core. After Moon Lord, craft its reusable summon from 20 Luminite Bars at the Ancient Manipulator. The three Anchor trials have been retired. The Codex follows the active resource pack, and the Black Hole stays centered as the pointer moves.



**Pack 1.0.0** uses four custom mods at **1.1.0**. Pick one archive. Each includes the launcher and its own save directory.

**FullLight RU** keeps 33 of the 54 mods from [Akira’s original pack](https://steamcommunity.com/sharedfiles/filedetails/?id=3456508757). We removed 21 mods and added 51 third-party mods and four of our own. [Compare the mod lists](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/blob/1.0.0/docs/ORIGINAL_COMPARISON.md)

Boss Checklist lists **133 bosses, 37 minibosses and 21 events** in FullLight RU. Each phase with its own entry counts separately.

| Archive | Language | Workshop + custom | Resource packs |
| --- | --- | --- | --- |
| [Core](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.0/InfernalEclipse_Core_v1.0.0.zip) | English | 71 + 2 = 73 | 0 |
| [Core RU](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.0/InfernalEclipse_Core_RU_v1.0.0.zip) | Russian | 73 + 3 = 76 | 0 |
| [FullLight](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.0/InfernalEclipse_FullLight_v1.0.0.zip) | English | 82 + 3 = 85 | 8 |
| [FullLight RU](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.0/InfernalEclipse_FullLight_RU_v1.0.0.zip) | Russian | 84 + 4 = 88 | 8 |

1. Install Terraria 1.4.4, tModLoader 2026.10.3.1, Python 3.9+ and .NET 8. Close the game and unpack one ZIP into a writable folder.
2. Subscribe to the IDs in `Mods/install.txt`. For FullLight also install the eight Terraria resource packs in `ResourcePacks/enabled.json`. Wait for Steam downloads to finish.
3. Double-click `Play.cmd` on Windows. For a different Steam library use `python start_pack.py --tml "D:/SteamLibrary/steamapps/common/tModLoader"`. On Linux, Steam Deck Desktop Mode and macOS run `python3 start_pack.py --tml "/path/to/tModLoader"` from the extracted directory.
4. The launcher checks every external file by SHA-256, applies presets on first launch and starts the bootstrap. Use `--check` to prepare without starting. Updated Workshop files may differ, particularly Fargowiltas 3.4.0.6 and FargowiltasSouls 2.0.0.15. Copy your matching archived versions into the extracted `Mods/` directory and retry. Without them the launcher stops before loading the world.
5. Keep the launcher open. Each profile uses its own `Save/Players` and `Save/Worlds`. Back up existing saves before copying them with their companion files. Use a new world when changing the mod list.

For Russian localization, choose an archive with `_RU` in its filename. Launch the pack through `Play.cmd` or `start_pack.py`. Starting tModLoader directly from Steam skips the compatibility launcher.

**Test PC** · Windows, AMD Ryzen 7 7800X3D, GeForce RTX 3070, 64 GB RAM. This is a reference configuration. Minimum hardware requirements have not been measured. The FullLight RU stress test against Devourer of Gods with Eternity Soul averaged 31.1 FPS (1% low 10.8 FPS). For lighter hardware, start with Core or Core RU.

**Before you launch**, close all other instances of tModLoader. On Windows, open Command Prompt in the profile folder and run `Play.cmd --check` to verify the setup without starting the game. If the check fails, compare each dependency’s version and SHA-256 hash with the manifest. Back up your saves and create a new world when switching profiles.
