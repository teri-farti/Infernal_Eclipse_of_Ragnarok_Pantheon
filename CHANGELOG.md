# Changelog

## v1.1.0 release candidate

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
