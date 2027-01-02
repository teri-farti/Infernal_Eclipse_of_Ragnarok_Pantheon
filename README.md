# Infernal Eclipse of Ragnarok Pantheon

[![Download 1.7.1](https://img.shields.io/badge/download-1.7.1-b34525?style=flat)](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/tag/1.7.1)
![88 Mods](https://img.shields.io/badge/88%20Mods-84%20Workshop%20%2B%204%20Custom-8938aa)
![tModLoader 1.4.4](https://img.shields.io/badge/tModLoader%201.4.4-2E8B57?style=flat&logo=steam&logoColor=white)
![C# / .NET 8](https://img.shields.io/badge/C%23%20%2F%20.NET%208-512BD4?style=flat&logo=dotnet&logoColor=white)
![HLSL Shaders](https://img.shields.io/badge/HLSL%20Shaders-E34F26?style=flat)
![Multiplayer](https://img.shields.io/badge/Multiplayer-0078D6?style=flat)
![Steam Deck Profile](https://img.shields.io/badge/Steam%20Deck%20Profile-1A9FFF?style=flat&logo=steamdeck&logoColor=white)
![Cross-Platform](https://img.shields.io/badge/Windows%20%7C%20Linux%20%7C%20macOS-0078D6?style=flat&logo=windows&logoColor=white)
![Active](https://img.shields.io/badge/Active-brightgreen?style=flat)

**88 Mods (84 Workshop + 4 Custom)** in FullLight with Russian enabled. Bring Calamity, Thorium, Fargo’s Souls, Secrets of the Shadows and Mod of Redemption into one progression. Track seals in the adaptive Codex and face the five-phase Pantheon Keeper after Moon Lord.

**Start here** · [Download 1.7.1](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/tag/1.7.1) · [FullLight RU ZIP](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.7.1/InfernalEclipse_FullLight_RU_v1.7.1.zip) · [Installation](#installation-on-windows-linux-steam-deck-and-macos) · [Changelog](CHANGELOG.md) · [Release notes](docs/RELEASE_NOTES_1_7_1.md)

**Windows** · [Choose a ZIP and its Steam collection](#installation-on-windows-linux-steam-deck-and-macos). Click **Subscribe to all** in Steam, extract the ZIP and run `Play.cmd`. Terraria and tModLoader are required. No separate Python or .NET installation is needed.

## World difficulties · 1.7.1

Choose Infernum (Expert), Ragnarok (Master), or **Infernal Eclipse of the Pantheon** at world creation. Each has a different bunny and sky. Pantheon highlights Master, Masochist and Ragnarok together. Eternity and Infernum are included. Terraria and Fargo bosses use Masochist, while Ragnarok takes priority for other bosses where supported.

World cards identify the selected mode. Pantheon worlds show all five mode icons. In the Calamity difficulty menu, the eclipse turns gray when inactive. Activating it outside combat plays a new sound.

Launch with Play.cmd or Play.sh and update both the server and clients to 1.7.1. The launcher handles the compatibility fix for Calamity Entropy 5.0 and Fargo's Souls DLC Recreated 0.50.1. This release also uses FargowiltasCrossmod 1.3.0.3.

При создании мира выберите Инфернум (Эксперт), Рагнарёк (Мастер) или «Адское затмение пантеона». У каждого режима свой заяц и небо. Пантеон выделяет Мастер, Мазохист и Рагнарёк. Вечность и Инфернум тоже включены. Боссы Terraria и Fargo используют Мазохист, для остальных приоритет у Рагнарёка. В списке миров видны выбранный режим и все пять значков Пантеона. В меню Calamity выключенный Пантеон отображается серым. При включении вне боя звучит новый эффект. Для сетевой игры обновите сервер и клиенты до версии 1.7.1. Запускайте сборку через Play.cmd или Play.sh.

## Screenshots

[![Infernal Eclipse of Ragnarok Pantheon — Black Hole main menu](docs/screenshots/menu_black_hole.png)](docs/screenshots/menu_black_hole.png)

The **Black Hole** stays centered as the pointer moves. Starlight bends around the shadow and the inner disk turns faster than its outer edge.

**Pack 1.7.1 · Custom mods 1.7.1** — The current profile now appears beside the Terraria version. The menu hides the Terraria Ambience label, news ticker and version switch button. Ambient sounds and settings are unchanged.

| Breaking the seal | Phase IV · Gravitational lensing |
| :---: | :---: |
| [![The Keeper breaks the seal](docs/screenshots/keeper_arrival.png)](docs/screenshots/keeper_arrival.png) | [![The gravity well bends the laser cage](docs/screenshots/keeper_gravity.png)](docs/screenshots/keeper_gravity.png) |
| **Phase V · Last stand** | **The Keeper’s fall** |
| [![The Keeper’s last stand at 5% health](docs/screenshots/keeper_barrage.png)](docs/screenshots/keeper_barrage.png) | [![The wings break away as the core collapses](docs/screenshots/keeper_shatter.png)](docs/screenshots/keeper_shatter.png) |
| **Pantheon Checklist · Class & Damage Converter** | **IEoOC · frame times, soft cap and world audit** |
| [![Both tabs of the adaptive Codex](docs/screenshots/ui_pantheon_checklist.png)](docs/screenshots/ui_pantheon_checklist.png) | [![Live profiler beside a weapon preview and audit excerpt](docs/screenshots/ui_ieooc_perf_tools.png)](docs/screenshots/ui_ieooc_perf_tools.png) |

Captured in tModLoader with ClientQA. The Codex image pairs two tabs. The diagnostics view puts a sample tooltip and two world audit rows beside the live profiler. In Auto mode, the UI reads panels and colors from the active resources without machine learning.

**Test PC** · Windows, AMD Ryzen 7 7800X3D, GeForce RTX 3070, 64 GB RAM. This is a reference configuration. Minimum hardware requirements have not been measured. The FullLight RU stress test against Devourer of Gods with Eternity Soul averaged 31.1 FPS (1% low 10.8 FPS). For lighter hardware, start with Core or Core RU.

**Check your setup** · Run `Play.cmd --check` to verify the mods without launching Terraria. If Steam missed a mod, you can find its individual link in `Workshop.html`.

**Performance targets** are 165 FPS outside combat and 80+ FPS in combat. Earlier 1280×720 FullLight RU tests averaged 128.2 FPS at rest and 86.3 FPS against the Eater of Worlds, with a 52.3 FPS combat 1% low. [Test conditions and results](docs/V1_1_0_PERFORMANCE.md)

## Core Custom Mods

The ecosystem is built around **4 modular custom mods** with strict separation of responsibilities:

| Mod | Acronym | Status | Side | Role |
| :--- | :---: | :---: | :---: | :--- |
| **Infernal Eclipse of Ragnarok Pantheon** | `IEoRP` | **Required** | Both | Main content unification core: **optional Pantheon Keeper**, **Pantheon Checklist** (with `RecipeBrowser` click-through), **Unified Class & Damage Converter**, cross-mod crafting bridges, and a lightweight built-in main menu. |
| **Infernal Eclipse of Optimization & Compatibility** | `IEoOC` | **Required** | Both | Core engine for **multiplayer netcode hardening**, **frame-time optimization & profiling**, **crash recovery & Safe Boot**, **WorldGen reservation & structure repair**, **full balance rework with tooltip soft-cap previews**, and **client-side sync isolation**. |
| **Infernal Eclipse of Light** | `IEoL` | Optional | Client | Cinematic animated **Black Hole** main menu with HLSL gravitational lensing shaders, **Low-End PC / Steam Deck profile** (render scaling, menu FPS cap, automatic battery `SpriteBatch` fallback), dark UI and client-side graphics bridge. |
| **Infernal Eclipse of Russian** | `IEoRu` | Optional | Client | Full Russian localization for all ecosystem mods, conflict-free patches for uncovered cross-mods, client-side bridge for RU mods, and a **PR-ready untranslated keys logger** for contributors. |

<details>
<summary>View the four mod icons, interface symbols and Pantheon items</summary>

| Pantheon | Optimization | Light | Russian |
| :---: | :---: | :---: | :---: |
| ![Pantheon](mods/IEoRP/icon.png) | ![Optimization](mods/IEoOC/icon.png) | ![Light](mods/IEoL/icon.png) | ![Russian](mods/IEoRu/icon.png) |

![Checklist](mods/IEoRP/Assets/UI/Checklist.png) ![Converter](mods/IEoRP/Assets/UI/Converter.png) ![Codex](mods/IEoRP/Assets/Items/PantheonCodex.png) ![Core](mods/IEoRP/Assets/Items/PantheonEclipseCore.png) ![Scepter](mods/IEoRP/Assets/Items/EclipseScepter.png) ![Relic](mods/IEoRP/Assets/Items/PantheonRelic.png) ![Trophy](mods/IEoRP/Assets/Items/PantheonTrophy.png)

</details>

> **Mixed Multiplayer Support:** Both `IEoL` and `IEoRu` are strictly `Client`-side, and `IEoOC`'s `ClientSideSyncGuard` isolates eligible third-party graphics and localization mods locally on the client. The mixed-client test required one reload. Third-party mods declared as `Both` remain subject to normal tModLoader parity checks.

---

## Modpack Editions

### Edition 1 — Core Content (Performance / No Graphics)
- **Total:** **73 mods** (71 Steam Workshop mods + `IEoRP` + `IEoOC`)
- **Includes:** All 23 major content mods, 12 required libraries, 22 cross-mods & stability fixes, 14 QoL mods, the lightweight `IEoRP` main menu, the optional Pantheon Keeper, and `IEoOC`'s full optimization, netcode, WorldGen protection, and rebalance suite.
- **Excludes:** Visual/shader mods, audio ambience, resource packs, `IEoL`, and Russian translation packs. *(Technical dependencies `Luminance`, `Daybreak`, and `FixRetroLighting` remain included as required by content mods.)*

### Edition 2 — Full Content + Graphics (Complete Experience)
- **Total:** **85 mods + 9 Resource Packs** (82 Steam Workshop mods + `IEoRP` + `IEoOC` + `IEoL`)
- **Includes:** Everything from **Edition 1** plus 11 graphics, lighting, ambience, and UI mods, 9 texture, interface and music packs, and **`Infernal Eclipse of Light`** (upgrading the main menu to the animated Black Hole scene with Steam Deck power scaling).

### Russian profiles (RU)
Both RU archives include the translation profile. In multiplayer, match the two Workshop translation mods with the server.
- `CalamityRuTranslate` (`2831360228`)
- `NoxusBossRu` (`3259964516`)
- **`Infernal Eclipse of Russian`** (`IEoRu`)

---

## Installation on Windows, Linux, Steam Deck and macOS

**Pack 1.7.1** · Choose one row. Download the ZIP and open the Steam collection beside it. Each RU collection already includes the base mods and translations.

**FullLight RU** keeps 33 of the 54 mods from [Akira’s original pack](https://steamcommunity.com/sharedfiles/filedetails/?id=3456508757). We removed 21 mods and added 51 third-party mods and four of our own. [Compare the mod lists](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/blob/1.7.1/docs/ORIGINAL_COMPARISON.md)

Boss Checklist lists **133 bosses, 37 minibosses and 21 events** in FullLight RU. Each phase with its own entry counts separately.

| Download ZIP | Steam collection | Language | Mods | Resource packs |
| --- | --- | --- | ---: | ---: |
| [Core](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.7.1/InfernalEclipse_Core_v1.7.1.zip) | [Core ↗](https://steamcommunity.com/sharedfiles/filedetails/?id=3865763537) | English | 73 | 0 |
| [Core RU](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.7.1/InfernalEclipse_Core_RU_v1.7.1.zip) | [Core RU ↗](https://steamcommunity.com/sharedfiles/filedetails/?id=3865768698) | Russian | 76 | 0 |
| [FullLight](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.7.1/InfernalEclipse_FullLight_v1.7.1.zip) | [FullLight ↗](https://steamcommunity.com/sharedfiles/filedetails/?id=3865771544) | English | 85 | [9 ↗](https://steamcommunity.com/sharedfiles/filedetails/?id=3866018598) |
| [FullLight RU](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/releases/download/1.7.1/InfernalEclipse_FullLight_RU_v1.7.1.zip) | [FullLight RU ↗](https://steamcommunity.com/sharedfiles/filedetails/?id=3865774423) | Russian | 88 | [9 ↗](https://steamcommunity.com/sharedfiles/filedetails/?id=3866018598) |

**Already subscribed?** Keep your subscriptions. Let Steam finish updating Calamity Entropy to 5.0 and FargowiltasCrossmod to 1.3.0.3. Use the launcher in the ZIP to apply the compatibility fixes. Third-party mods and resource packs are distributed through Steam Workshop.

1. Install Terraria and tModLoader in Steam. Keep Steam running and close tModLoader. On Linux and macOS, launch tModLoader once through Steam to finish setup.
2. Extract the ZIP and open `Workshop.html`. Follow the collection link and click **Subscribe to all** on Steam. For FullLight or FullLight RU, also click **Subscribe to all** in the [collection of nine Terraria resource packs](https://steamcommunity.com/sharedfiles/filedetails/?id=3866018598). Wait for Steam to finish downloading.
3. Double-click `Play.cmd` on Windows. On Linux, Steam Deck Desktop Mode or macOS run `bash Play.sh`. Play enables the profile automatically using tModLoader’s own runtime. No separate Python or .NET installation is needed.

Play finds Steam libraries on Windows. For a custom path, run `Play.cmd --tml "D:/SteamLibrary/steamapps/common/tModLoader"`. Launch the pack through Play each time so the compatibility fixes run before mod loading.

**Updating from an earlier ZIP** · Back up the old `Save` folder. Copy `Save/Players` and `Save/Worlds` to the same paths in the new profile. Leave the old cached mods behind. If the launcher reports a version mismatch, check `versions.json` and Steam downloads before starting a world.

**По-русски** · Распакуйте ZIP с `_RU`, откройте `Workshop.html` и перейдите в коллекцию Steam. Нажмите «Подписаться на всё». Для FullLight RU повторите это в [коллекции из девяти ресурс-паков](https://steamcommunity.com/sharedfiles/filedetails/?id=3866018598). Дождитесь загрузки, закройте tModLoader и запустите `Play.cmd`.

## Dedicated server and mixed multiplayer

Use a separate server save directory. Copy the chosen profile's `Mods` and `ModConfigs` there and supply the matching Workshop packages. For FullLight RU keep all `Both` packages on the server. tML filters client-only entries. Launch from the same pack folder and check the loaded list before creating a world. The optional Python helper below is for server administrators and is available in the Workshop ZIP and the repository’s `scripts` directory.

```sh
python launch_ieooc.py --tml "<tModLoader directory>" -- -server -tmlsavedirectory "<server save directory>"
```

FullLight RU requires matching versions of ColoredCalRelics, ColoredFargoRelics, ColouredModsRelics, TerrariaAmbience, TerrariaAmbienceAPI, CalamityRuTranslate and NoxusBossRu on both sides. A Core server can trigger a client reload. Run `/ieooc diff` after joining. Server console commands omit the slash.

Check the [manifest](docs/MODLIST_MANIFEST.json) and the pack’s `versions.json` before updating. This snapshot uses Fargowiltas 3.4.0.10, FargowiltasMusic 0.1.8 and FargowiltasSouls 2.0.0.19 on both sides. Check the SHA-256 pins in [Core](docs/CORE_TESTED.json), [Graphics](docs/GRAPHICS_TESTED.json) and [RU](docs/RU_TESTED.json).

## Troubleshooting

- After two interrupted loads, Safe Boot skips optional hooks. Export diagnostics, correct the suspect mod or version and choose **Reset Safe Boot and reload mods**. `/ieooc reset` clears packet quarantine only.
- For local worlds, stop the game or server and back up the current files. Copy both .wld and .twld from one complete `SAVE/Worlds/IEoOC_Snapshots/<world>/snapshot-*` directory into Worlds. Keep the pair together. Ignore partial directories. The default retains five pairs. Cloud worlds require a local copy.
- Use the pause menu or `/ieooc report` to export `SAVE/IEoOC_Reports/IEoOC_*.zip`. Review log text and environment details before sharing. GenPass timings are in `SAVE/IEoOC_WorldGen_<world>.log`. Contributor Mode writes `SAVE/IEoRu_Contributor_MissingKeys.hjson` on world exit.
- To undo profile activation with tML closed, restore the files from the printed backup into SAVE and remove only newly created preset files that did not have backups.

## Menus and interface

The [audio guide](docs/AUDIO.md) covers the original score, menu music selection, Steam Deck audio limits, protected telegraphs and Vorbis checks.

Press **P** to open the Pantheon Codex. The key can be rebound in Controls. Run `/ieooc perf` in a world to toggle the profiler. See the [graphics guide](docs/VISUALS.md) for the battery profile, asset generation and the pinned FullLight client setup.

The Codex follows your active resource packs in **Auto** mode. In the IEoOC client settings, you can also choose **Vanilla** or **Dark Eclipse**.

| Vanilla | Auto with Stormdark UI |
| :---: | :---: |
| [![Pantheon Checklist with blue Terraria panels](docs/Assets/Readme/Vanilla.png)](docs/Assets/Readme/Vanilla.png) | [![Pantheon Checklist with dark Stormdark panels](docs/Assets/Readme/Stormdark.png)](docs/Assets/Readme/Stormdark.png) |

## Features

### Gameplay & Content (`IEoRP`)
- **Pantheon Keeper** unlocks after Moon Lord. Craft the reusable Pantheon Eclipse Core from 20 Luminite Bars at an Ancient Manipulator. Seals are collectibles. Nameless Deity remains the last Boss Checklist entry when Wrath of the Gods is loaded.
- **Pantheon Checklist:** Dedicated tracker tab displaying the collection status of every boss trophy across 12+ content mods, with direct click-to-open integration in **`RecipeBrowser`**.
- **Five phases** each have their own score. The moving black hole pulls players inward and distorts both the scene and the music. The fight uses Terraria’s standard boss bar. Infernum difficulty adds a fiery relic.
- **Keeper rewards** include a soul, one of ten weapons and a piece of Zenith armor. In Expert and Master, open your treasure bag. Trade duplicates at the Ancient Manipulator for another weapon or another piece of armor in the same category.

![Keeper weapons, Zenith armor and the winged relic](docs/screenshots/keeper_rewards.png)
- **Unified Class & Damage Converter:** Compact character stats tab showing your final effective damage class, elemental type, and post-soft-cap multipliers across `CalamityBardHealer`, `ThrowerUnification`, and `ModOfRedemptionElementalDamageCrossMod`.

### Multiplayer & Network Sync (`IEoOC`)
- **Automatic Packet Quarantine:** On deserialization error spikes, `IEoOC` temporarily mutes the offending addon's spamming `ModPacket` and logs its mod & packet ID instead of crashing the server.
- **Priority Combat Sync Queue:** Guarantees sync ticks for bosses, telegraphs, and high-damage projectiles during boss fights while throttling decorative NPCs and distant background entities.
- **Mid-Fight Reconnect Phase Resync:** Players who disconnect and rejoin mid-boss immediately receive the live phase, arena bounds, and attack timers instead of facing invisible attacks.
- **Unified Co-op I-Frames Arbiter:** Separates hit immunity cooldowns between players and minions/sentries so summoners never eat the entire party's DPS.
- **Build & Config Parity Checker (`/ieooc diff`):** Compares client and server `.tmod` SHA-256 hashes, active patch modules, and key configs, printing exact mismatches directly in chat.

### Optimization & Frame Smoothness (`IEoOC`)
- **Built-In Per-Mod Mini-Profiler (`/ieooc perf`):** Corner HUD overlay displaying the top-5 mods by frame time (`Update` / `Draw`) and active projectile counts to pinpoint lag sources instantly.
- **Dynamic Combat Visual Noise Budget:** When dozens of projectiles fill the screen, `IEoOC` dims allied attack opacity and particles while keeping enemy telegraphs razor-sharp.
- **Lazy Shader & Texture Warmup** requests Luminance and boss effects in batches from the main menu. The queue stops when a world opens or a mod releases its assets.
- **Projectile & Dust Object Pooling:** Reuses high-frequency allocations across prolonged boss phases to reduce .NET GC pauses.

### Bugfixes, World Protection & Balance (`IEoOC`)
- **Pre-Event World Snapshots:** Automatically creates lightweight `.wld` & `.twld` backups before structure generation/repair, entering a `SubworldLibrary` subworld, and the first summon of the optional Pantheon Keeper.
- **Emergency Stuck-Fight Reset (`/ieooc unstuck`):** Safely aborts stuck boss scripts, clears camera/screen locks, and returns players from a frozen subworld back to spawn.
- **"Unkillable" Boss Detector:** If a boss's HP freezes while stuck outside its arena beyond a configurable timer, `IEoOC` gently relocates it into the arena and resets its stuck AI state.
- **Safe Boot Mode:** If loading crashes twice in a row after a mod update, the next startup disables optional visual patches and opens a culprit report modal.
- **One-Click Bug Report Export:** Pause-menu button bundling `IEoOC_Diagnostics.log`, GenPass timings, world audit, active balance profile, mod list, and pack version into a sanitized `.zip` for GitHub Issues.
- **Complete Rebalance & Soft-Cap Tooltip Previews:** Reworks bosses, enemies, weapons, armor, and accessories across 4 profiles (`Pantheon Standard`, `True Infernal`, `Relaxed Crossmod`, `Custom`) with inline tooltip caps (e.g., `capped: +42% -> +28%`).

### World Generation & Structure Protection (`IEoOC`)
- **Biome & Structure Reservation Map:** Reserves protected map rectangles before `Calamity`, `Infernum`, `SOTS`, `Mod of Redemption`, and `Homeward Journey` passes run so later structures never overwrite earlier ones.
- **Shift-Instead-of-Overlap:** On coordinate conflicts, relocates structures to the nearest valid slot in the same depth layer and world side instead of canceling generation.
- **Targeted Structure Rebuild (`/ieooc repair <structure>`):** Rebuilds only a damaged sanctuary, Dungeon chamber, or biome altar without regenerating the whole world.
- **Progression Chest & Altar Protection:** Verifies critical progression items and interactive tiles post-gen, placing any lost essentials into a fallback chest near spawn.
- **Custom Biome Seam Smoothing:** Automatically smooths sheer vertical cliffs, flooded passages, and floating liquid pockets along custom biome boundaries.
- **World-Size Adaptation:** Compresses structure padding proportionally for Small/Medium worlds and warns on the world creation screen when the active mod set is physically cramped.
- **GenPass Timing Log & Seed Audit (`/ieooc worldaudit`):** Logs every `GenPass` duration and overwritten tile count, and prints a compact status map (`OK`, `Shifted`, `Repaired`, `Missing`) with exact coordinates.

### Visuals & Localization (`IEoL` & `IEoRu`)
- **Two-Tier Main Menu & Low-End PC / Steam Deck Profile (`IEoL`):** Lightweight eclipse menu in `IEoRP`, upgraded to the full HLSL **Black Hole** menu in `IEoL` with gravitational lensing render scaling, menu FPS cap, and automatic `SpriteBatch` fallback on battery power.
- **Untranslated Keys Contributor Logger (`IEoRu`):** Optional contributor mode recording untranslated English cross-mod keys into a ready-to-submit PR `.hjson` template.

---

## Commands (`IEoOC`)

| Command | Description |
| :--- | :--- |
| `/ieooc diff` | Compares client/server `.tmod` SHA-256 hashes, active patches, and configs in chat. |
| `/ieooc perf` | Toggles the client HUD with the top five measured mods and active projectile counts. |
| `/ieooc unstuck` | Safely resets a stuck boss script, releases camera locks, and extracts players from frozen subworlds. |
| `/ieooc repair <structure>` | Backs up the saved world and restores the recorded central room. Omit the key to list available structures. |
| `/ieooc reset` | Clears packet quarantine on the host. |
| `/ieooc report` | Exports local diagnostics and cached hashes as a ZIP file. |
| `/ieooc worldaudit` | Displays a compact seed conflict audit (`OK`, `Shifted`, `Repaired`, `Missing`) with exact coordinates. |

---

## Full Modlist (84 Workshop Mods + 9 Resource Packs)

<details>
<summary><strong>A. Core Content Mods (23)</strong></summary>

- `CalamityMod` (`2824688072`) + `CalamityModMusic` (`2824688266`)
- `ThoriumMod` (`2909886416`)
- `Fargowiltas` (`2570931073`) + `FargowiltasSouls` (`2815540735`) + `FargowiltasMusic` (`2782337219`) + `FargoSeeds` (`2802867430`)
- `SOTS` (`2843112914`) — *Secrets of the Shadows*
- `Redemption` (`2893332653`) — *Mod of Redemption*
- `ContinentOfJourney` (`2930931197`) — *Homeward Journey*
- `EbonianMod` (`3415023899`)
- `Consolaria` (`2864843929`)
- `InfernumMode` (`3459129920`)
- `NoxusBoss` (`2995193002`) — *Wrath of the Gods*
- `CalamityHunt` (`3241967932`) — *Hunt of the Old God*
- `CatalystMod` (`2838015851`)
- `CalamityEntropy` (`3316697363`) — *Call of Void*
- `Clamity` (`3028584450`) + `ClamityMusic` (`3161277410`)
- `WoTM` (`3486967746`) — *Wrath of the Machines*
- `HypnosMod` (`3013189983`)
- `InfernalEclipseWeaponsDLC` (`3485175010`) — *Infernal Arsenal Mod*
- `CraftableCalamityItems` (`2891420130`)

</details>

<details>
<summary><strong>B. Required Technical Libraries (12)</strong></summary>

- `Luminance` (`3222493606`), `SubworldLibrary` (`2785100219`), `Daybreak` (`3478363753`)
- `StructureHelper` (`2790924965`), `ParticleLibrary` (`2760520795`), `CollisionLib` (`2776422822`), `BetterDialogue` (`2988092558`)
- `FixRetroLighting` (`3494518010`), `InnoVault` (`3338554501`), `SerousCommonLib` (`2908170107`)
- `SilkyUIFramework` (`3403460014`), `PackBuilder` (`3446119263`)

</details>

<details>
<summary><strong>C. Cross-Mods, Balancing & Stability Fixes (22)</strong></summary>

**Cross-Mods & Balance (14):**
- `InfernalEclipseAPI` (`3456517686`), `RagnarokMod` (`3114886209`), `ThoriumRework` (`3070717963`), `CalamityBardHealer` (`3142064272`)
- `ThrowerUnification` (`3535746309`), `CalamityCrossmodVulnerabilities` (`3351534238`), `WHummusMultiModBalancing` (`3452171528`)
- `RevengeancePlus` (`3427152309`), `FargowiltasCrossmod` (`3044249615`), `FargosSoulsModDLCRecreated` (`3437488846`)
- `homejourfarg` (`3622230282`), `HomewardRagnarok` (`3557455275`)
- `ModOfRedemptionElementalDamageCrossMod` (`3816839005`), `RagnarokOfRedemptionAPI` (`3754984294`)

**WorldGen, Multiplayer & Performance Fixes (8):**
- `InfernumSOTSSanctuaryAdjuster` (`3556808030`), `HomewardWorldGenFix` (`3690381987`)
- `InfernumMultiplayerPatch` (`3521910543`), `CalamitySyncFix` (`3673284500`), `CalamityBossResyncer` (`3417899539`), `CalAddonMultiplayerWorkaround` (`3678033686`)
- `HighFPSSupport` (`3119712528`), `FixedAchievements` (`3021379176`)

</details>

<details>
<summary><strong>D. Quality of Life & Info Mods (14)</strong></summary>

- `MagicStorage` (`2563309347`), `RecipeBrowser` (`2619954303`), `BossChecklist` (`2669644269`), `AlchemistNPCLite` (`2599842771`)
- `ImproveGame` (`2797518634`), `Census` (`2687866031`), `ShopExpander` (`2828370879`), `HelpfulHotkeys` (`2645058109`)
- `BossCursor` (`2816694149`), `WMITF` (`2563851005`), `Munchies` (`3310041861`), `MunchiesAuricSoulsAddon` (`3543514645`)
- `LPBossFightStats` (`3295348980`), `AbilityToRead` (`3408499520`)

</details>

<details>
<summary><strong>E. Graphics, UI & Ambience — Edition 2 Only, Client-Isolated (11 Mods + 9 Resource Packs)</strong></summary>

**Mods (11):**
- `Lights` (`2670628346`), `RealisticSky` (`3172916251`)
- `TerrariaAmbience` (`2811905172`) + `TerrariaAmbienceAPI` (`2826615136`)
- `BetterBossBarPlus` (`3018447913`), `PrettyRarities` (`3201195744`), `FixHotbarRarity` (`3478873966`), `WeaponOutLite` (`3455924006`)
- `ColoredCalRelics` (`2836588773`), `ColoredFargoRelics` (`3233084552`), `ColouredModsRelics` (`3244873353`)

**Resource Packs (9):**
- `2445323408` — Calamity Texture Pack
- `3180019678` — Vanilla+ Textures
- `2448259079` — Stormdark UI
- `2440495380` — Toxi Dark Health and Mana
- `2440540853` — Toxi Dark Inventory Slots
- `2821671904` — Toxi Dark Minimap
- `2440766780` — Boss Colored Relics
- `2448830849` — Calamity Music (Updated)
- `2984690452` — Calamity Infernum Music Pack V3

</details>

<details>
<summary><strong>F. Russian Localization — Optional Client-Isolated Addon (2 Workshop Mods + IEoRu)</strong></summary>

- `CalamityRuTranslate` (`2831360228`) — *Project tRU*
- `NoxusBossRu` (`3259964516`) — *RUnion*
- `IEoRu` — *Infernal Eclipse of Russian*

</details>

---

## Building and staging packs

Use a Git checkout without spaces in its path, Python 3.9+, .NET 8 SDK/runtime and the target loader above. Set `TMODLOADER_PATH` to the directory containing tMLMod.targets. Run `./scripts/build_release.ps1` or `bash scripts/build_release.sh`. This replaces generated `dist/ModPacks` and `dist/release`. Run `python scripts/audit_repo.py` independently or add `--archive <Workshop-ID directory>` for pinned hashes.

CI checks main and tags on Windows, Linux and macOS. A version tag can publish four profile ZIPs and four individual mods plus checksums if a release does not already exist. See the [publishing guide](https://github.com/teri-farti/Infernal_Eclipse_of_Ragnarok_Pantheon/tree/1.7.1/publish) for Steam and itch.io.

See [Workflow](docs/WORKFLOW.md) for environment setup, isolated builds, RU overlays and manual resource pack activation.

- PowerShell: `./scripts/build_all.ps1`
- Bash: `bash scripts/build_all.sh`
- Verify manifests: `python scripts/sync_modpacks.py --check`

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
