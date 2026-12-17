# Gaoshou · 高手

[中文](README.md) | [English](README-EN.md)

A character mod for **[Slay the Spire 2](https://store.steampowered.com/app/2868840/Slay_the_Spire_2/)**. It brings Gaoshou, the deadpan angler from *Diceomancer*, up the Spire with his own card pool, relics, potions, events, and a notebook full of keywords.

> **Work in progress**: the mod is in active development. Expect bugs, and card balance is still being tuned. Feedback and ideas are welcome.

**Get it:** [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3794146241) · **Feedback:** [GitHub Issues](https://github.com/MeadalFlute/sts2-gaoshou/issues)

![Gaoshou](./ReadmeImage/Workshop/ENG/cover.png)

## Current version

| Item | Value |
| --- | --- |
| Mod version | 1.4.26 (the source of truth is `Gaoshou.json`) |
| Game version | public-beta 0.115.0 |
| Required dependency | RitsuLib 0.6.16 |
| Multiplayer | Supported |

## Before you climb

1. Subscribe to and enable this mod on the Steam Workshop.
2. Subscribe to and enable its required dependency, [RitsuLib](https://steamcommunity.com/sharedfiles/filedetails/?id=3747602295).
3. This mod is built for **public-beta 0.115.0**. On the stable branch, also subscribe to [CVC: Cross-Version Compatibility Patch](https://steamcommunity.com/sharedfiles/filedetails/?id=3783150604). Load CVC before Gaoshou, select Gaoshou in CVC's General settings, then fully restart the game. CVC cannot fix every compatibility issue.

## What's in the mod

- **A new character, Gaoshou**: his own card pool, relics, potions, and powers. Multiplayer supported.
- **91 cards plus 15 generated cards**, including 11 signature Waste cards. Every card is illustrated.
- **Energy and Stars**: pay for many cards with Stars in addition to Energy. Play with the order and colors of your cards to trigger **Flow** and find different lines in the same hand.
- **Keyword mechanics**: Flow, Kick, Miracle, Phantom, Storm, Rebound and more. **Storm** looks at your resources after the play; **Miracle** cares how the card reached your hand.
- **Relics and events**: 8 exclusive relics and the starter relic Master's Amulet; 10 custom events, each with its own toggle. You can also disable selected base-game events to keep the event pool the same size.
- **Easy to pick up**: a paged in-game tutorial, keyword tooltips, and hand highlights. Many cards also carry a short flavor line, shown in hover tips outside combat.
- **Art and sound**: layered card art with animated color, attack sound effects and replay animations. Under Gaoshou: The Pro → Card Appearance you can make card frames follow each card's color or use the theme gold.

### Keywords at a glance

| Keyword | Effect |
| --- | --- |
| Flow | If this card shares no color with the last card played, trigger its extra effect. The first card played in each combat also counts. |
| Kick n | Discard up to n cards from your hand. For each card actually discarded, resolve this card's effect one extra time. |
| Miracle | If this card was not automatically drawn at the start of this turn, trigger its extra effect. |
| Phantom n | After playing, add n monochromatic Exhaust copies that cost 1 less to your hand. The copies cannot create further copies and do not return to your hand after being played. |
| Storm (condition) | After playing, if your current Energy or Stars meet the condition on the card, resolve its effect one extra time. |
| Rebound | Return this card to your hand after playing it. |
| Temporary | A card temporarily added during combat. |
| Hoard | At end of turn, retain up to n cards, then lose stacks equal to the number actually retained. |
| Bonus n | When drawn, draw n extra cards. |
| Virtue | When played, gain 1 Energy and draw 1 card. |
| Limited | Each turn, you can only play 1 Limited card. |

> Keyword texts follow the in-game hover tips and `Gaoshou/localization/eng/card_keywords.json`; numbers and balance may change at any time.

## Repository layout

The repository root is the [Godot](https://godotengine.org/) / .NET project; source and resources live together.

| Path | Contents |
| --- | --- |
| `GaoshouCode/` | C# sources: `Cards/`, `Relics/`, `Powers/`, `Events/`, `Potions/`, `Keywords/`, `Patches/`, `Tutorial/`, `Art/`, `Audio/`, `Characters/` |
| `Gaoshou/` | Godot resources: `images/` (card art, layered portraits, …), `audio/`, `localization/`, `scenes/`, `shaders/` |
| `ReadmeImage/` | Promotional images and GIFs used by the README and the Workshop page |
| `Gaoshou.csproj` | Project file (Godot.NET.Sdk 4.5.1, target framework net9.0) |
| `Gaoshou.json` | Release manifest: version, dependencies, `min_game_version` |
| `Directory.Build.props` | Game reference baseline (`GaoshouGameVersion`) |
| `export_presets.cfg` | PCK export preset, including the packaging rules for layered portraits and sound effects |
| `.github/` | `workflows/release.yml` release pipeline and issue templates |
| `LICENSE.md` | Code license and asset copyright notice |

Localization lives under `Gaoshou/localization/`: identically named JSON files under `zhs/` and `eng/` must have the same key sets, and so must `tutorial/zhs.json` and `tutorial/eng.json`. Do not redefine vanilla keywords such as `EXHAUST` or `INNATE`.

## Building from source

Prerequisites: Windows, the .NET 9 SDK, Godot 4.5.1 (Mono) with export templates — or let MSBuild use the NuGet reference packages so no local game install is needed.

```powershell
# Restore and compile against NuGet reference packages; no PCK export, no deployment
dotnet build Gaoshou.csproj -c Release -p:UseSts2RefLib=true -p:RunPckExport=false -p:CopyModOnBuild=false
```

A full local build loads the game assemblies from your own game install; the workspace-level `Build.ps1` used for day-to-day local builds is not part of this repository. Releases are built and uploaded by the [Release to Steam Workshop](.github/workflows/release.yml) workflow when a `v*` tag is pushed. The `main` branch targets the game's public-beta branch and `release` targets the stable branch; the manifest's `version`, `min_game_version`, and dependency versions must match the branch, as enforced by the workflow.

## Development & feedback

- Found a bug? File it through the [bug report template](.github/ISSUE_TEMPLATE/bug_report.md). Please include your game version, mod version, steps to reproduce, and a log if possible. For multiplayer issues, tell us whether you hosted or joined.
- Card ideas, balance suggestions, events, or potions? Use the [feature request template](.github/ISSUE_TEMPLATE/feature_request.md).
- Pull requests are welcome. Keep one commit focused on one change, and check that the `eng` and `zhs` key sets still match after touching localization.

## Credits

- **Assets**: card art, icons, and some sound effects come from **[Diceomancer](https://store.steampowered.com/app/2501600/_/)**. All rights to the assets belong to their original creators; this project is a fan-made character adaptation for learning purposes only.
- **AssetRipper**: asset extraction — https://github.com/AssetRipper/AssetRipper
- **RitsuLib**: modding framework — https://github.com/Ritsu-Ritsu/RitsuLib
- **LexNinja2**: reference for the mod framework and card-pool integration — https://github.com/Flimsyyy/LexNinja2
- **Well Laid Plans Multiplayer**: reference for the multiplayer patch — https://github.com/Redem714233/WellLaidPlansMultiplayer

## License

- **Code**: [CC BY-NC-SA 4.0](LICENSE.md) (Attribution–NonCommercial–ShareAlike).
- **Assets**: card art, icons, and sound effects taken from Diceomancer are **not** covered by the code license; they belong to their respective creators.
