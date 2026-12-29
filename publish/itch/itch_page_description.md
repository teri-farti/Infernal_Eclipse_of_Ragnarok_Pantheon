# Infernal Eclipse of Ragnarok Pantheon

[![Download 1.0.0](https://img.shields.io/badge/download-1.0.0-b34525?style=flat)](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/tag/1.0.0)
![88 Mods](https://img.shields.io/badge/88%20Mods-84%20Workshop%20%2B%204%20Custom-8938aa)
![tModLoader 1.4.4](https://img.shields.io/badge/tModLoader%201.4.4-2E8B57?style=flat&logo=steam&logoColor=white)

Bring Calamity, Thorium, Fargo’s Souls and Mod of Redemption into one Terraria world.

At the end of the optional Pantheon fight, the Keeper’s core goes dark. Stay inside the arena for 20 seconds as the last ring of attacks closes in.

[![Black Hole main menu](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/raw/1.0.0/docs/screenshots/menu_black_hole.png)](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/tree/1.0.0/docs/screenshots)

## Choose your download

| Profile | Custom mods | Workshop subscriptions | Total |
| --- | --- | --- | --- |
| Core | IEoOC + IEoRP | 71 mods | 73 mods |
| FullLight | Core + IEoL | 82 mods and 8 Terraria resource packs | 85 mods and 8 packs |
| RU editions | IEoRu | 2 translation mods | Adds 3 to either base |

FullLight with RU runs 88 mods. Core with RU runs 76. The standalone channel provides the four custom files for experienced players. Start with a base ZIP for the complete setup and its launcher. You need your own copy of Terraria 1.4.4 and tModLoader 2026.10.3.1.

## Four original mods

- **IEoRP · Ragnarok Pantheon** adds a five-phase Keeper and a Codex with the Pantheon Checklist and Class & Damage Converter. Requires IEoOC.
- **IEoOC · Optimization & Compatibility** connects the progression and balance systems. Inspect frame times with `/ieooc perf`, check world structures with `/ieooc worldaudit` and compare builds with `/ieooc diff`.
- **IEoL · Light** adds the fixed Black Hole menu, a lensed star field, dramatic combat effects and a low-power Steam Deck preset. Client only.
- **IEoRu · Russian** translates the four mods and adds an optional missing-string log. Client only.

| The Keeper | Collapse |
| --- | --- |
| ![Gravity well](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/raw/1.0.0/docs/screenshots/boss_pantheon_final.png) | ![Final phase](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/raw/1.0.0/docs/screenshots/boss_pantheon_collapse.png) |
| ![Codex tabs](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/raw/1.0.0/docs/screenshots/ui_pantheon_checklist.png) | ![Profiler and audit](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/raw/1.0.0/docs/screenshots/ui_ieooc_perf_tools.png) |

These scenes were captured in a test world. The UI previews combine tabs and display a soft-cap example next to the live profiler. Frame rates vary by hardware and encounter. [Performance tests](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/blob/1.0.0/docs/V1_1_0_PERFORMANCE.md)



**Pack 1.0.0** uses four custom mods at **1.1.0**. Pick one archive. Each includes the launcher and its own save directory.

| Archive | Language | Workshop + custom | Resource packs |
| --- | --- | --- | --- |
| [Core](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.0/InfernalEclipse_Core_v1.0.0.zip) | English | 71 + 2 = 73 | 0 |
| [Core RU](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.0/InfernalEclipse_Core_RU_v1.0.0.zip) | Русский | 73 + 3 = 76 | 0 |
| [FullLight](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.0/InfernalEclipse_FullLight_v1.0.0.zip) | English | 82 + 3 = 85 | 8 |
| [FullLight RU](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.0.0/InfernalEclipse_FullLight_RU_v1.0.0.zip) | Русский | 84 + 4 = 88 | 8 |

1. Install Terraria 1.4.4, tModLoader 2026.10.3.1, Python 3.9+ and .NET 8. Close the game and unpack one ZIP into a writable folder.
2. Subscribe to the IDs in `Mods/install.txt`. For FullLight also install the eight Terraria resource packs in `ResourcePacks/enabled.json`. Wait for Steam downloads to finish.
3. Double-click `Play.cmd` on Windows. For a different Steam library use `python start_pack.py --tml "D:/SteamLibrary/steamapps/common/tModLoader"`. On Linux, Steam Deck Desktop Mode and macOS run `python3 start_pack.py --tml "/path/to/tModLoader"` from the extracted directory.
4. The launcher checks every external file by SHA-256, applies presets on first launch and starts the bootstrap. Use `--check` to prepare without starting. Updated Workshop files may differ, particularly Fargowiltas and FargowiltasSouls. Copy your matching archived versions into the extracted `Mods/` directory and retry. Without them the launcher stops before loading the world.
5. Keep the launcher open. Each profile uses its own `Save/Players` and `Save/Worlds`. Back up existing saves before copying them with their companion files. Use a new world when changing the mod list.

**По-русски** · Распакуйте один архив, установите зависимости из `Mods/install.txt` и запустите `Play.cmd`. Для русской версии выберите архив с `_RU`. При несовпадении версии положите проверенный файл в `Mods`. Обычный запуск из Steam пропускает загрузчик совместимости.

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
