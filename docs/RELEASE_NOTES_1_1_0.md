# Infernal Eclipse of Ragnarok Pantheon · Pack 1.0.0

Terraria 1.4.4 · tModLoader 2026.10.3.1 · .NET 8 · Python 3.9+

[![Black Hole main menu](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/raw/1.0.0/docs/screenshots/menu_black_hole.png)](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/tree/1.0.0/docs/screenshots)

The optional Pantheon Keeper now has five phases. Survive a 20-second collapse to expose its core. After Moon Lord, craft its reusable summon from 20 Luminite Bars at the Ancient Manipulator. The three Anchor trials have been retired. The Codex follows the active resource pack, and the Black Hole stays centered as the pointer moves.



**Pack 1.0.0** uses four custom mods at **1.1.0**. Pick one archive. Each includes the launcher and its own save directory.

В **FullLight RU** сохранились 33 из 54 модов [оригинальной сборки Akira](https://steamcommunity.com/sharedfiles/filedetails/?id=3456508757). Мы убрали 21 мод и добавили 51 сторонний и 4 собственных. [Сравнить состав сборок](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/blob/1.0.0/docs/ORIGINAL_COMPARISON.md)

**FullLight RU по данным Boss Checklist** — 133 босса, 37 мини-боссов и 21 событие. Этапы с отдельными записями считаются отдельно.

| Archive | Language | Workshop + custom | Resource packs |
| --- | --- | --- | --- |
| [Core](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.0/InfernalEclipse_Core_v1.0.0.zip) | English | 71 + 2 = 73 | 0 |
| [Core RU](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.0/InfernalEclipse_Core_RU_v1.0.0.zip) | Русский | 73 + 3 = 76 | 0 |
| [FullLight](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.0/InfernalEclipse_FullLight_v1.0.0.zip) | English | 82 + 3 = 85 | 8 |
| [FullLight RU](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.0/InfernalEclipse_FullLight_RU_v1.0.0.zip) | Русский | 84 + 4 = 88 | 8 |

1. Install Terraria 1.4.4, tModLoader 2026.10.3.1, Python 3.9+ and .NET 8. Close the game and unpack one ZIP into a writable folder.
2. Subscribe to the IDs in `Mods/install.txt`. For FullLight also install the eight Terraria resource packs in `ResourcePacks/enabled.json`. Wait for Steam downloads to finish.
3. Double-click `Play.cmd` on Windows. For a different Steam library use `python start_pack.py --tml "D:/SteamLibrary/steamapps/common/tModLoader"`. On Linux, Steam Deck Desktop Mode and macOS run `python3 start_pack.py --tml "/path/to/tModLoader"` from the extracted directory.
4. The launcher checks every external file by SHA-256, applies presets on first launch and starts the bootstrap. Use `--check` to prepare without starting. Updated Workshop files may differ, particularly Fargowiltas 3.4.0.6 and FargowiltasSouls 2.0.0.15. Copy your matching archived versions into the extracted `Mods/` directory and retry. Without them the launcher stops before loading the world.
5. Keep the launcher open. Each profile uses its own `Save/Players` and `Save/Worlds`. Back up existing saves before copying them with their companion files. Use a new world when changing the mod list.

**По-русски** · Распакуйте один архив, установите зависимости из `Mods/install.txt` и запустите `Play.cmd`.
