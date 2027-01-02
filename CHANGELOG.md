# Changelog

## Pack 1.7.1 · World difficulties

- Choose Infernum (Expert), Ragnarok (Master), or Infernal Eclipse of the Pantheon at world creation. Each has a different bunny and sky. Pantheon highlights Master, Masochist and Ragnarok together. Eternity and Infernum are included. Terraria and Fargo bosses use Masochist, while Ragnarok takes priority for other bosses where supported.
- World cards identify the selected mode. Pantheon worlds show all five mode icons. In the Calamity difficulty menu, the eclipse turns gray when inactive. Activating it outside combat plays a new sound.
- Launch with Play.cmd or Play.sh and update both the server and clients to 1.7.1. The launcher handles the compatibility fix for Calamity Entropy 5.0 and Fargo's Souls DLC Recreated 0.50.1. This release also uses FargowiltasCrossmod 1.3.0.3.

## Pack 1.7.0 · Infernal Eclipse of the Pantheon

- Select **Infernal Eclipse of the Pantheon** below the Fargo options when creating a world, or click the eclipse at the bottom of the Calamity difficulty menu outside combat. Terraria and Fargo bosses use Masochist with Eternity. Other bosses use Ragnarok with Infernum where supported. Bosses without a custom attack pattern keep their own AI.
- The world saves your choice. Update the server and every client to 1.7.0 together. Launch with Play.cmd or Play.sh so the compatibility fixes load before the mods.
- Updated all four local mods to 1.7.0. Refreshed Workshop dependencies for Fargowiltas 3.4.0.10, FargowiltasSouls 2.0.0.19, Redemption 0.8.0.5100 and CalamityRuTranslate 3.2.1.169 (RU).

## Pack 1.0.9 · Main menu

- The current profile now appears beside the Terraria version. The menu hides the Terraria Ambience label, news ticker and version switch button. The mod and its sound effects remain enabled.
- Updated the four local mods to 1.3.2 and corrected the launcher instructions in their English and Russian descriptions.

## Pack 1.0.8 · Free flight

- Removed the Keeper’s arena walls and return force. The phase IV black hole still pulls nearby players.
- Flying far from the summon point preserves the fight, including the opening sequence and final survival timer. Updated the four local mods to 1.3.1.

## Pack 1.0.7 · The Keeper’s last stand

- Updated IEoOC, IEoRP, IEoL and IEoRu to 1.3.0 across the four profiles.
- Added opening and death scenes, a full-screen cosmic sky and support for the selected Terraria boss health bar.
- The Keeper shuffles eight attacks. Lasers vary in count, width, angle and speed. At 5% health the damaged Keeper fires spirals even after the core opens.
- The gravity well bends the live scene and the battle audio. All five phases have new percussion, strings and brass, with separate charge and impact sounds.
## Pack 1.0.6 · Keeper rewards

- Each victory awards the Soul of the Infernal Pantheon, one weapon and one Zenith armor piece. Expert and Master players receive these in their treasure bags. Exchange a weapon for any other Keeper weapon or swap armor pieces at an Ancient Manipulator.
- The full pack includes ten weapons covering melee, ranged, magic, summon, throwing, rogue, bard, healer, ritualist and void magic. The Zenith set grants two minions and switches from offense to defense at half health.
- All ten Keeper weapons have distinct silhouettes, faceted metalwork and luminous edges. A winged eye now hovers over a carved pedestal in both the gold and full-color relics. Existing relics keep their item and tile IDs.

## Pack 1.0.5 · Keeper of the Eclipse

- Eight attacks include a two-tone spear fan with escape lanes, sweeping beams with moving filaments and a cross-arena charge. Each three-hit phrase ends with a second of recovery.
- Added a live 180 BPM score in D Phrygian dominant, synchronized impacts, mechanical charge sounds and a linked stereo limiter.
- The Keeper folds overlapping flight feathers on the downstroke. During phase IV a star collapses into an orbiting quasar. Its shadow, plasma streams, gravitational pull and distortion move together.

## Pack 1.0.4 · Peanut tiles and chat

- Fixed camera jitter between the dirt and peanut layers under SOTS bushes. Existing worlds keep their tiles and drops, including Evostone and dirt.
- Disabled the delayed Ragnarok welcome messages in all four profiles. The chat filter also covers the later messages in existing saves.
- Restored the multiplayer notice filter for Redemption 0.8.0.5090 when joining with an older client configuration.

## Pack 1.0.3 · FullLight resource collection

- Both FullLight editions enable nine Terraria resource packs, including Calamity Infernum Music Pack V3. Open the [resource collection](https://steamcommunity.com/sharedfiles/filedetails/?id=3866018598) and choose **Subscribe to all**. Core editions need only the mod collection.

## Pack 1.0.2 · Steam collections

- Each ZIP now opens its own Steam collection from `Workshop.html`. Use **Subscribe to all** once for your chosen profile. The RU collections already include the translation mods.
- FullLight lists the eight Terraria resource packs separately. The individual mod links remain available for troubleshooting.
- Updated compatibility fixes and Workshop checksums for FargowiltasSouls 2.0.0.17 and CalamityRuTranslate 3.2.1.166.

## Pack 1.0.1 · Workshop launcher

- Extract a profile and open `Workshop.html` for direct links to its Steam dependencies. Launch through `Play.cmd` on Windows or `bash Play.sh` on Linux and macOS.
- Play uses tModLoader’s runtime and enables the profile in a separate save directory. Players no longer need to install Python or .NET separately.
- Updated the Workshop checksums and compatibility fixes for Fargowiltas 3.4.0.7 and FargowiltasSouls 2.0.0.16. All third-party packages remain on Workshop.

## Pack 1.0.0 · custom mods v1.1.0

### Combat and progression

- The optional Pantheon Keeper changes phase at 75%, 50%, 25% and 5% health. Survive the last 1,200 ticks to open the core. The first summon takes 210 ticks and repeat summons take 60.
- Retired Cinder, Tide and Astral Anchor along with their keys and trial display. The Keeper now has articulated wings, a moving mantle, a new fourth-phase score and distinct arrival and gravity cues.
- Defeat Moon Lord to unlock the Keeper. Craft the reusable core from 20 Luminite Bars at an Ancient Manipulator. All seals are collectibles. Nameless Deity stays last in Boss Checklist when present. Existing save keys stay valid.
- The Eclipse Scepter fires piercing solar crescents. Updated the Keeper’s relic and added an animated fiery variant for Infernum.

### Menus, combat effects and UI

- Centered the lensed Black Hole independently of the pointer. The shader draws three star layers and a rotating disk in one pass. The battery profile falls back to SpriteBatch.
- Added StarGate, DimensionSlash, gravitational lensing and configurable camera movement. The combat scene queues textures and shaders asynchronously during setup.
- The Codex adapts to active resource packs using panel textures and palette sampling, without machine learning. Vanilla and Dark Eclipse remain available. The Checklist links to recipes, and the converter shows the selected weapon's damage after caps.

### Frame times and early launch fixes

- The adaptive effects budget preserves enemy attack cues. Warmup runs in batches. The profiler ranks update and draw times separately. Empty passes in Ebonian and Calamity and redundant damage calculations in Calamity Entropy now skip unnecessary work.
- Targets are 165 FPS outside combat and 80+ in combat. Earlier 1280×720 FullLight RU runs averaged 128.2 FPS idle and 86.3 against the Eater of Worlds, with a 52.3 combat 1% low. See [measurements](docs/V1_1_0_PERFORMANCE.md).
- Reviewed Redemption 0.8.0.5090, CalamityHunt 1.2.4, ThoriumRework 1.6.11 and CalamityRuTranslate 3.2.1.165. Updated archive checks, version-specific fixes and prefetch lists. The RU overlay brings FullLight to 88 mods.
- Eight downloadable artifacts now share a SHA-256 manifest. The ZIPs contain the same four custom binaries as the standalone downloads across their respective profiles, plus the gallery and instructions.

- Updated the 84 Workshop pins and the four local mods. Every profile includes a version and side inventory.
- Start the pack with `launch_ieooc.py` on clients and servers. IEoOC now adapts specific incompatible dependencies in memory before mod loading. The four local .tmod files alone cannot handle those early failures.
- Added checks for packet framing, boss reconnects, co-op hits and ExtraAI field order. The server skips client-only dialogue UI lookup.
- World audits track separate ruins and islands, compare coastlines and count dungeon blocks and walls inside suspect sites. The active Redemption lab pass can move before clearing tiles.
- See the [v1.1.0 audit](docs/V1_1_0_BUGFIX_AUDIT.md) for tested worlds, remaining loader warnings and test coverage.

## v1.0.0

- Core includes 71 Workshop dependencies, IEoOC and IEoRP. FullLight adds IEoL, 11 Workshop mods and a preset for eight resource packs.
- RU Addon creates a separate 76 or 88 mod profile with IEoRu, CalamityRuTranslate and NoxusBossRu.
- Balanced client settings, Pantheon Standard balance, co-op cooldown separation for summons, network recovery and five local world snapshots are enabled by default.
- Added menu presets, soft cap tooltip control and Linux handheld model detection alongside automatic battery fallback.
- Reports now go to `IEoOC_Reports/`. Translation contributors can export `IEoRu_Contributor_MissingKeys.hjson`.
- Release builds verify manifests, asset casing, localization, logic and package identities before creating three ZIPs and SHA256SUMS.txt.

### Compatibility

Target loader 2026.10.3.1 for Terraria 1.4.4. Workshop subscriptions can change after testing. The mixed Core / FullLight RU test required reloading without seven third-party Both mods. See README for the tested versions and recovery steps.
