# Infernal Eclipse of Ragnarok Pantheon

[![Download 1.0.1](https://img.shields.io/badge/download-1.0.1-b34525?style=flat)](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/tag/1.0.1)
![88 Mods](https://img.shields.io/badge/88%20Mods-84%20Workshop%20%2B%204%20Custom-8938aa)
![tModLoader 1.4.4](https://img.shields.io/badge/tModLoader%201.4.4-2E8B57?style=flat&logo=steam&logoColor=white)

Bring Calamity, Thorium, Fargo’s Souls and Mod of Redemption into one Terraria world.

At the end of the optional Pantheon fight, the Keeper’s core goes dark. Stay inside the arena for 20 seconds as the last ring of attacks closes in.

[![Black Hole main menu](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/raw/1.0.1/docs/screenshots/menu_black_hole.png)](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/tree/1.0.1/docs/screenshots)

## Choose your download

| Profile | Custom mods | Workshop subscriptions | Total |
| --- | --- | --- | --- |
| Core | IEoOC + IEoRP | 71 mods | 73 mods |
| FullLight | Core + IEoL | 82 mods and 8 Terraria resource packs | 85 mods and 8 packs |
| RU editions | IEoRu | 2 translation mods | Adds 3 to either base |

FullLight RU runs 88 mods. Core RU runs 76. Download one ZIP for the launcher and settings. The individual `.tmod` files are for manual installations.

## Four original mods

- **IEoRP · Ragnarok Pantheon** adds a five-phase Keeper and a Codex with the Pantheon Checklist and Class & Damage Converter. Requires IEoOC.
- **IEoOC · Optimization & Compatibility** connects the progression and balance systems. Inspect frame times with `/ieooc perf`, check world structures with `/ieooc worldaudit` and compare builds with `/ieooc diff`.
- **IEoL · Light** adds the fixed Black Hole menu, a lensed star field, dramatic combat effects and a low-power Steam Deck preset. Client only.
- **IEoRu · Russian** translates the four mods and adds an optional missing-string log. Client only.

| The Keeper | Collapse |
| --- | --- |
| ![Gravity well](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/raw/1.0.1/docs/screenshots/boss_pantheon_final.png) | ![Final phase](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/raw/1.0.1/docs/screenshots/boss_pantheon_collapse.png) |
| ![Codex tabs](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/raw/1.0.1/docs/screenshots/ui_pantheon_checklist.png) | ![Profiler and audit](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/raw/1.0.1/docs/screenshots/ui_ieooc_perf_tools.png) |

These scenes were captured in a test world. The UI previews combine tabs and display a soft-cap example next to the live profiler. Frame rates vary by hardware and encounter. [Performance tests](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/blob/1.0.1/docs/V1_1_0_PERFORMANCE.md)



**Pack 1.0.1** · Pick one ZIP for your language and hardware. Each has a separate `Save` directory. The four Infernal Eclipse mods remain at version 1.1.0.

| Archive | Language | Workshop + custom | Resource packs |
| --- | --- | --- | --- |
| [Core](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.1/InfernalEclipse_Core_v1.0.1.zip) | English | 71 + 2 = 73 | 0 |
| [Core RU](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.1/InfernalEclipse_Core_RU_v1.0.1.zip) | Русский | 73 + 3 = 76 | 0 |
| [FullLight](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.1/InfernalEclipse_FullLight_v1.0.1.zip) | English | 82 + 3 = 85 | 8 |
| [FullLight RU](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.1/InfernalEclipse_FullLight_RU_v1.0.1.zip) | Русский | 84 + 4 = 88 | 8 |

**What changed in 1.0.1** · Play uses the runtime installed with tModLoader. All four profiles now recognize Fargowiltas 3.4.0.7 and FargowiltasSouls 2.0.0.16. The ZIP contains the selected Infernal Eclipse mods and launcher. All third-party mods and resource packs come from Steam Workshop.

1. Install Terraria and tModLoader in Steam. Keep Steam running and close tModLoader. On Linux and macOS, launch tModLoader once through Steam to finish setup.
2. Extract one profile ZIP into a new writable folder. Open `Workshop.html` and subscribe to the listed mods. FullLight also lists eight Terraria resource packs. Wait for Steam to finish downloading.
3. Double-click `Play.cmd` on Windows. On Linux, Steam Deck Desktop Mode or macOS run `bash Play.sh`. Play enables the profile automatically using tModLoader’s own runtime. No separate Python or .NET installation is needed.

Play finds Steam libraries on Windows. For a custom path, run `Play.cmd --tml "D:/SteamLibrary/steamapps/common/tModLoader"`. Launch the pack through Play each time so the compatibility fixes run before mod loading.

**Updating from 1.0.0** · Back up the old `Save` folder. Copy `Save/Players` and `Save/Worlds` to the same paths in the new profile. Leave the old cached mods behind. If the launcher reports a version mismatch, check `versions.json` and Steam downloads before starting a world.

**По-русски** · Установите Terraria и tModLoader в Steam. Распакуйте ZIP с `_RU`, откройте `Workshop.html` и подпишитесь на зависимости. Дождитесь загрузки, закройте tModLoader и запустите `Play.cmd`. Моды включатся автоматически. Отдельно устанавливать Python и .NET не нужно.

## Support my projects

If you want to support the development, here are my crypto addresses:

![EVM](https://img.shields.io/badge/EVM%20(ETH%20%7C%20USDT%20%7C%20BNB%20%7C%20MATIC)-627EEA?style=flat&logo=ethereum&logoColor=white)
`0x7a6D3A943fb0b83aeF9adfA01899a175daecbBBF`

![Solana](https://img.shields.io/badge/Solana%20(SOL)-9945FF?style=flat&logo=solana&logoColor=white)
`3CAUvQYbE4kKQvaVErHvxBMPCxvvRYsYt4FpvdUZsYTq`

![TON](https://img.shields.io/badge/TON-0098EA?style=flat&logo=ton&logoColor=white)
`UQDogqc3a9oA5nD5PUSBtkTqkOVMgHwLx5zGIYFQosZ68SBQ`

![TRON](https://img.shields.io/badge/TRON%20(TRC20)-EF0027?style=flat&logo=tron&logoColor=white)
`TM8YHpAs9HUFF6MAPvukdUxqax233nRBQZ`

![Stellar](https://img.shields.io/badge/Stellar%20(XLM)-000000?style=flat&logo=stellar&logoColor=white)
`GAQJG6576Q6OR3HPB6JDFN4K7VF4QH5YBLM6MXKZEEWKLNO6LJ72BQAZ`

![Bitcoin](https://img.shields.io/badge/Bitcoin%20(BTC)-F7931A?style=flat&logo=bitcoin&logoColor=white)
`bc1qvu9vu6s9snfs5n7cytf2hqhkasg9qamwcyumpq`

---

**teri-farti — tf_game**

[![Website](https://img.shields.io/badge/Website-000000?style=flat&logo=googlechrome&logoColor=white)](https://teri-farti.github.io/tf_game_page/)
[![GitHub](https://img.shields.io/badge/GitHub-181717?style=flat&logo=github&logoColor=white)](https://github.com/teri-farti)
