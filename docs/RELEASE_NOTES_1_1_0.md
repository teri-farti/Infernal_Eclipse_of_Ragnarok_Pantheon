# Infernal Eclipse of Ragnarok Pantheon · Pack 1.0.1

Terraria 1.4.4 · tModLoader 2026.10.3.1 · Play uses the runtime installed with tModLoader.

[![Black Hole main menu](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/raw/1.0.1/docs/screenshots/menu_black_hole.png)](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/tree/1.0.1/docs/screenshots)

The optional Pantheon Keeper now has five phases. Survive a 20-second collapse to expose its core. After Moon Lord, craft its reusable summon from 20 Luminite Bars at the Ancient Manipulator. The three Anchor trials have been retired. The Codex follows the active resource pack, and the Black Hole stays centered as the pointer moves.



**Pack 1.0.1** · Pick one ZIP for your language and hardware. Each has a separate `Save` directory. The four Infernal Eclipse mods remain at version 1.1.0.

**FullLight RU** keeps 33 of the 54 mods from [Akira’s original pack](https://steamcommunity.com/sharedfiles/filedetails/?id=3456508757). We removed 21 mods and added 51 third-party mods and four of our own. [Compare the mod lists](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/blob/1.0.1/docs/ORIGINAL_COMPARISON.md)

Boss Checklist lists **133 bosses, 37 minibosses and 21 events** in FullLight RU. Each phase with its own entry counts separately.

| Archive | Language | Workshop + custom | Resource packs |
| --- | --- | --- | --- |
| [Core](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.1/InfernalEclipse_Core_v1.0.1.zip) | English | 71 + 2 = 73 | 0 |
| [Core RU](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.1/InfernalEclipse_Core_RU_v1.0.1.zip) | Russian | 73 + 3 = 76 | 0 |
| [FullLight](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.1/InfernalEclipse_FullLight_v1.0.1.zip) | English | 82 + 3 = 85 | 8 |
| [FullLight RU](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.1/InfernalEclipse_FullLight_RU_v1.0.1.zip) | Russian | 84 + 4 = 88 | 8 |

**What changed in 1.0.1** · Play uses the runtime installed with tModLoader. All four profiles now recognize Fargowiltas 3.4.0.7 and FargowiltasSouls 2.0.0.16. The ZIP contains the selected Infernal Eclipse mods and launcher. All third-party mods and resource packs come from Steam Workshop.

1. Install Terraria and tModLoader in Steam. Keep Steam running and close tModLoader. On Linux and macOS, launch tModLoader once through Steam to finish setup.
2. Extract one profile ZIP into a new writable folder. Open `Workshop.html` and subscribe to the listed mods. FullLight also lists eight Terraria resource packs. Wait for Steam to finish downloading.
3. Double-click `Play.cmd` on Windows. On Linux, Steam Deck Desktop Mode or macOS run `bash Play.sh`. Play enables the profile automatically using tModLoader’s own runtime. No separate Python or .NET installation is needed.

Play finds Steam libraries on Windows. For a custom path, run `Play.cmd --tml "D:/SteamLibrary/steamapps/common/tModLoader"`. Launch the pack through Play each time so the compatibility fixes run before mod loading.

**Updating from 1.0.0** · Back up the old `Save` folder. Copy `Save/Players` and `Save/Worlds` to the same paths in the new profile. Leave the old cached mods behind. If the launcher reports a version mismatch, check `versions.json` and Steam downloads before starting a world.

**По-русски** · Установите Terraria и tModLoader в Steam. Распакуйте ZIP с `_RU`, откройте `Workshop.html` и подпишитесь на зависимости. Дождитесь загрузки, закройте tModLoader и запустите `Play.cmd`. Моды включатся автоматически. Отдельно устанавливать Python и .NET не нужно.

**Test PC** · Windows, AMD Ryzen 7 7800X3D, GeForce RTX 3070, 64 GB RAM. This is a reference configuration. Minimum hardware requirements have not been measured. The FullLight RU stress test against Devourer of Gods with Eternity Soul averaged 31.1 FPS (1% low 10.8 FPS). For lighter hardware, start with Core or Core RU.

**Check your setup** · Run `Play.cmd --check` to verify the profile without launching Terraria. If a dependency is missing, open `Workshop.html` in the extracted folder and let Steam finish downloading.
