# Infernal Eclipse of Ragnarok Pantheon

![tModLoader 1.4.4](https://img.shields.io/badge/tModLoader%201.4.4-2E8B57?style=flat&logo=steam&logoColor=white)
![C# / .NET 8](https://img.shields.io/badge/C%23%20%2F%20.NET%208-512BD4?style=flat&logo=dotnet&logoColor=white)
![HLSL Shaders](https://img.shields.io/badge/HLSL%20Shaders-E34F26?style=flat)
![84+ Mods](https://img.shields.io/badge/84%2B%20Mods-8A2BE2?style=flat)
![Multiplayer](https://img.shields.io/badge/Multiplayer-0078D6?style=flat)
![Steam Deck Ready](https://img.shields.io/badge/Steam%20Deck%20Ready-1A9FFF?style=flat&logo=steamdeck&logoColor=white)
![Cross-Platform](https://img.shields.io/badge/Windows%20%7C%20Linux%20%7C%20macOS-0078D6?style=flat&logo=windows&logoColor=white)
![Active](https://img.shields.io/badge/Active-brightgreen?style=flat)

A large-scale **Terraria (tModLoader 1.4.4)** mega-modpack and custom 4-mod ecosystem uniting **Calamity (Infernum, Wrath of the Gods & Wrath of the Machines)**, **Thorium**, **Fargo's Souls**, **Secrets of the Shadows**, **Mod of Redemption**, **Homeward Journey**, **Ebonian**, **Consolaria**, **Clamity**, **Calamity Entropy**, and over 70 supporting mods into one cohesive, rebalanced, deeply optimized, crash-resilient, multiplayer-ready experience.

---

## Core Custom Mods

The ecosystem is built around **4 modular custom mods** with strict separation of responsibilities:

| Mod | Acronym | Status | Side | Role |
| :--- | :---: | :---: | :---: | :--- |
| **Infernal Eclipse of Ragnarok Pantheon** | `IEoRP` | **Required** | Both | Main content unification core: **Final Pantheon Boss**, **Pantheon Checklist** (with `RecipeBrowser` click-through), **3 Anchor Boss Trials**, **Unified Class & Damage Converter**, cross-mod crafting bridges, and a lightweight built-in main menu. |
| **Infernal Eclipse of Optimization & Compatibility** | `IEoOC` | **Required** | Both | Core engine for **multiplayer netcode hardening**, **frame-time optimization & profiling**, **crash recovery & Safe Boot**, **WorldGen reservation & structure repair**, **full balance rework with tooltip soft-cap previews**, and **client-side sync isolation**. |
| **Infernal Eclipse of Light** | `IEoL` | Optional | Client | Cinematic animated **Black Hole** main menu with HLSL gravitational lensing shaders, **Low-End PC / Steam Deck profile** (render scaling, menu FPS cap, automatic battery `SpriteBatch` fallback), dark-cosmic UI, custom soundscape, and client-side graphics bridge. |
| **Infernal Eclipse of Russian** | `IEoRu` | Optional | Client | Full Russian localization for all ecosystem mods, conflict-free patches for uncovered cross-mods, client-side bridge for RU mods, and a **PR-ready untranslated keys logger** for contributors. |

> **Mixed Multiplayer Support:** Both `IEoL` and `IEoRu` are strictly `Client`-side, and `IEoOC`'s `ClientSideSyncGuard` isolates eligible third-party graphics and localization mods locally on the client. Players running **Edition 1 (Core EN)**, **Edition 2 (Full + Graphics)**, and the **RU Addon** can all play together seamlessly on the same dedicated server.

---

## Modpack Editions

### Edition 1 — Core Content (Performance / No Graphics)
- **Total:** **73 mods** (71 Steam Workshop mods + `IEoRP` + `IEoOC`)
- **Includes:** All 23 major content mods, 12 required libraries, 22 cross-mods & stability fixes, 14 QoL mods, the lightweight `IEoRP` main menu, the Final Pantheon Boss, Anchor Trials, and `IEoOC`'s full optimization, netcode, WorldGen protection, and rebalance suite.
- **Excludes:** Visual/shader mods, audio ambience, resource packs, `IEoL`, and Russian translation packs. *(Technical dependencies `Luminance`, `Daybreak`, and `FixRetroLighting` remain included as required by content mods.)*

### Edition 2 — Full Content + Graphics (Complete Experience)
- **Total:** **85 mods + 8 Resource Packs** (82 Steam Workshop mods + `IEoRP` + `IEoOC` + `IEoL`)
- **Includes:** Everything from **Edition 1** plus 11 graphics, lighting, ambience, and UI mods, 8 curated dark-UI/texture resource packs, and **`Infernal Eclipse of Light`** (upgrading the main menu to the animated Black Hole scene with Steam Deck power scaling).

### Optional — Russian Localization Addon (RU)
Can be layered locally on top of **either Edition 1 or Edition 2** without requiring installation on the server:
- `CalamityRuTranslate` (`2831360228`)
- `NoxusBossRu` (`3259964516`)
- **`Infernal Eclipse of Russian`** (`IEoRu`)

---

## Key Features

### Gameplay & Content (`IEoRP`)
- **Final Pantheon Boss:** A 4-phase endgame superboss whose summon item is forged from the drops of every flagship boss across **Calamity (Infernum, Wrath of the Gods & Wrath of the Machines)**, **Thorium**, **Fargo's Souls**, **Secrets of the Shadows**, **Mod of Redemption**, **Homeward Journey**, **Ebonian**, **Consolaria**, **Clamity**, and **Calamity Entropy**.
- **Pantheon Checklist:** Dedicated tracker tab displaying the collection status of every boss trophy across 12+ content mods, with direct click-to-open integration in **`RecipeBrowser`**.
- **Intermediate Anchor Boss Trials:** 3 optional arena/wave benchmark challenges positioned between key progression tiers (e.g., transitioning from `ThoriumMod` / `SOTS` into late `InfernumMode` and `NoxusBoss`) to test real DPS and survivability against the active rebalance profile.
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
- **Lazy Shader & Texture Warmup:** Pre-compiles heavy `Luminance` and boss effects on the loading screen to eliminate first-appearance combat micro-stutters.
- **Projectile & Dust Object Pooling:** Reuses high-frequency allocations across prolonged boss phases to reduce .NET GC pauses.

### Bugfixes, World Protection & Balance (`IEoOC`)
- **Pre-Event World Snapshots:** Automatically creates lightweight `.wld` & `.twld` backups before structure generation/repair, entering a `SubworldLibrary` subworld, and the first summon of the Final Pantheon Boss.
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

## Built-In Commands (`IEoOC`)

| Command | Description |
| :--- | :--- |
| `/ieooc diff` | Compares client/server `.tmod` SHA-256 hashes, active patches, and configs in chat. |
| `/ieooc perf` | Toggles the corner mini-profiler showing top-5 mods by `Update`/`Draw` time and projectiles. |
| `/ieooc unstuck` | Safely resets a stuck boss script, releases camera locks, and extracts players from frozen subworlds. |
| `/ieooc repair <structure>` | Creates a safety snapshot and rebuilds a specific damaged structure without regenerating the world. |
| `/ieooc worldaudit` | Displays a compact seed conflict audit (`OK`, `Shifted`, `Repaired`, `Missing`) with exact coordinates. |

---

## Full Modlist (84 Workshop Mods + 8 Resource Packs)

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
<summary><strong>E. Graphics, UI & Ambience — Edition 2 Only, Client-Isolated (11 Mods + 8 Resource Packs)</strong></summary>

**Mods (11):**
- `Lights` (`2670628346`), `RealisticSky` (`3172916251`)
- `TerrariaAmbience` (`2811905172`) + `TerrariaAmbienceAPI` (`2826615136`)
- `BetterBossBarPlus` (`3018447913`), `PrettyRarities` (`3201195744`), `FixHotbarRarity` (`3478873966`), `WeaponOutLite` (`3455924006`)
- `ColoredCalRelics` (`2836588773`), `ColoredFargoRelics` (`3233084552`), `ColouredModsRelics` (`3244873353`)

**Resource Packs (8):**
- `2445323408` — Calamity Texture Pack
- `3180019678` — Vanilla+ Textures
- `2448259079` — Stormdark UI
- `2440495380` — Toxi Dark Health and Mana
- `2440540853` — Toxi Dark Inventory Slots
- `2821671904` — Toxi Dark Minimap
- `2440766780` — Boss Colored Relics
- `2448830849` — Calamity Music (Updated)

</details>

<details>
<summary><strong>F. Russian Localization — Optional Client-Isolated Addon (2 Workshop Mods + IEoRu)</strong></summary>

- `CalamityRuTranslate` (`2831360228`) — *Project tRU*
- `NoxusBossRu` (`3259964516`) — *RUnion*
- `IEoRu` — *Infernal Eclipse of Russian*

</details>

---

## Installation

1. Download the latest release archive (`InfernalEclipse_Core` or `InfernalEclipse_FullLight`) and `.tmod` files from **Releases**.
2. Copy the `.tmod` files (`IEoRP.tmod`, `IEoOC.tmod`, and optionally `IEoL.tmod` / `IEoRu.tmod`) into your tModLoader `Mods/` folder.
3. Extract your chosen ModPack folder into tModLoader's `ModPacks/` directory:
   - **Windows:** `Documents\My Games\Terraria\tModLoader\Mods\ModPacks\`
   - **Linux / Steam Deck:** `~/.local/share/Terraria/tModLoader/Mods/ModPacks/`
   - **macOS:** `~/Library/Application Support/Terraria/tModLoader/Mods/ModPacks/`
4. Launch **tModLoader (64-bit, 16 GB RAM recommended)** → **Workshop** → **Mod Packs** → enable the pack and let tModLoader download any missing Workshop mods.
5. *(Optional)* Run `apply_ru_addon.ps1` / `apply_ru_addon.sh` from `InfernalEclipse_RU_Addon` to enable Russian localization.
6. *(Dedicated Servers)* Install **Edition 1 (`InfernalEclipse_Core`)** on the server — clients with Edition 2 (`IEoL`) and/or the RU Addon (`IEoRu`) can join directly, and admins can run `/ieooc diff` or `/ieooc worldaudit` at any time.

---

## Repository Structure

```text
├── mods/
│   ├── IEoRP/        # Final Boss, Pantheon Checklist, Anchor Trials, Class Converter & Base Menu
│   ├── IEoOC/        # Netcode Hardening, Profiler, WorldGen Protection, Safe Boot, Rebalance & Diagnostics
│   ├── IEoL/         # Black Hole Menu, Steam Deck Profile, Dark UI, Shaders & Graphics Client Bridge
│   └── IEoRu/        # RU Localization, Client Bridge & PR-Ready Untranslated Keys Logger
├── modpacks/
│   ├── InfernalEclipse_Core/
│   ├── InfernalEclipse_FullLight/
│   └── InfernalEclipse_RU_Addon/
├── scripts/          # Cross-platform build, asset/audio generation, and QA audit scripts
└── docs/             # Architecture specs, 84-mod manifest, and QA reports
```

---

## Building from Source

```bash
# Windows (PowerShell)
./scripts/build_release.ps1

# Linux / macOS
./scripts/build_release.sh
```

Requires **.NET 8 SDK** and a local **tModLoader 1.4.4** installation (auto-detected or configured via `TMODLOADER_PATH`).

---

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
