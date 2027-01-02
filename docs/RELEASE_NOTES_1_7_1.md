# Infernal Eclipse of Ragnarok Pantheon · 1.7.1

Terraria 1.4.4 · tModLoader 2026.10.3.1 · IEoOC, IEoRP, IEoL and IEoRu 1.7.1

Choose Infernum (Expert), Ragnarok (Master), or **Infernal Eclipse of the Pantheon** at world creation. Each has a different bunny and sky. Pantheon highlights Master, Masochist and Ragnarok together. Eternity and Infernum are included. Terraria and Fargo bosses use Masochist, while Ragnarok takes priority for other bosses where supported.

World cards identify the selected mode. Pantheon worlds show all five mode icons. In the Calamity difficulty menu, the eclipse turns gray when inactive. Activating it outside combat plays a new sound.

Launch with Play.cmd or Play.sh and update both the server and clients to 1.7.1. The launcher handles the compatibility fix for Calamity Entropy 5.0 and Fargo's Souls DLC Recreated 0.50.1. This release also uses FargowiltasCrossmod 1.3.0.3.

При создании мира выберите Инфернум (Эксперт), Рагнарёк (Мастер) или «Адское затмение пантеона». У каждого режима свой заяц и небо. Пантеон выделяет Мастер, Мазохист и Рагнарёк. Вечность и Инфернум тоже включены. Боссы Terraria и Fargo используют Мазохист, для остальных приоритет у Рагнарёка. В списке миров видны выбранный режим и все пять значков Пантеона. В меню Calamity выключенный Пантеон отображается серым. При включении вне боя звучит новый эффект. Для сетевой игры обновите сервер и клиенты до версии 1.7.1. Запускайте сборку через Play.cmd или Play.sh.

**Workshop** · Fargowiltas 3.4.0.10, FargowiltasSouls 2.0.0.19, Redemption 0.8.0.5100 and CalamityRuTranslate 3.2.1.169 (RU).

**Pack 1.7.1** · Choose one row. Download the ZIP and open the Steam collection beside it. Each RU collection already includes the base mods and translations.

**FullLight RU** keeps 33 of the 54 mods from [Akira’s original pack](https://steamcommunity.com/sharedfiles/filedetails/?id=3456508757). We removed 21 mods and added 51 third-party mods and four of our own. [Compare the mod lists](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/blob/1.7.1/docs/ORIGINAL_COMPARISON.md)

Boss Checklist lists **133 bosses, 37 minibosses and 21 events** in FullLight RU. Each phase with its own entry counts separately.

| Download ZIP | Steam collection | Language | Mods | Resource packs |
| --- | --- | --- | ---: | ---: |
| [Core](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.7.1/InfernalEclipse_Core_v1.7.1.zip) | [Core ↗](https://steamcommunity.com/sharedfiles/filedetails/?id=3865763537) | English | 73 | 0 |
| [Core RU](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.7.1/InfernalEclipse_Core_RU_v1.7.1.zip) | [Core RU ↗](https://steamcommunity.com/sharedfiles/filedetails/?id=3865768698) | Russian | 76 | 0 |
| [FullLight](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.7.1/InfernalEclipse_FullLight_v1.7.1.zip) | [FullLight ↗](https://steamcommunity.com/sharedfiles/filedetails/?id=3865771544) | English | 85 | [9 ↗](https://steamcommunity.com/sharedfiles/filedetails/?id=3866018598) |
| [FullLight RU](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.7.1/InfernalEclipse_FullLight_RU_v1.7.1.zip) | [FullLight RU ↗](https://steamcommunity.com/sharedfiles/filedetails/?id=3865774423) | Russian | 88 | [9 ↗](https://steamcommunity.com/sharedfiles/filedetails/?id=3866018598) |

**Already subscribed?** Keep your subscriptions. Let Steam update FargowiltasSouls to 2.0.0.19 and, for RU profiles, CalamityRuTranslate to 3.2.1.169. Use the launcher in the ZIP to apply the compatibility fixes. Third-party mods and resource packs are distributed through Steam Workshop.

1. Install Terraria and tModLoader in Steam. Keep Steam running and close tModLoader. On Linux and macOS, launch tModLoader once through Steam to finish setup.
2. Extract the ZIP and open `Workshop.html`. Follow the collection link and click **Subscribe to all** on Steam. For FullLight or FullLight RU, also click **Subscribe to all** in the [collection of nine Terraria resource packs](https://steamcommunity.com/sharedfiles/filedetails/?id=3866018598). Wait for Steam to finish downloading.
3. Double-click `Play.cmd` on Windows. On Linux, Steam Deck Desktop Mode or macOS run `bash Play.sh`. Play enables the profile automatically using tModLoader’s own runtime. No separate Python or .NET installation is needed.

Play finds Steam libraries on Windows. For a custom path, run `Play.cmd --tml "D:/SteamLibrary/steamapps/common/tModLoader"`. Launch the pack through Play each time so the compatibility fixes run before mod loading.

**Updating from an earlier ZIP** · Back up the old `Save` folder. Copy `Save/Players` and `Save/Worlds` to the same paths in the new profile. Leave the old cached mods behind. If the launcher reports a version mismatch, check `versions.json` and Steam downloads before starting a world.

**По-русски** · Распакуйте ZIP с `_RU`, откройте `Workshop.html` и перейдите в коллекцию Steam. Нажмите «Подписаться на всё». Для FullLight RU повторите это в [коллекции из девяти ресурс-паков](https://steamcommunity.com/sharedfiles/filedetails/?id=3866018598). Дождитесь загрузки, закройте tModLoader и запустите `Play.cmd`.

**Test PC** · Windows, AMD Ryzen 7 7800X3D, GeForce RTX 3070, 64 GB RAM. This is a reference configuration. Minimum hardware requirements have not been measured. The FullLight RU stress test against Devourer of Gods with Eternity Soul averaged 31.1 FPS (1% low 10.8 FPS). For lighter hardware, start with Core or Core RU.

**Check your setup** · Run `Play.cmd --check` to verify the mods without launching Terraria. If Steam missed a mod, you can find its individual link in `Workshop.html`.
