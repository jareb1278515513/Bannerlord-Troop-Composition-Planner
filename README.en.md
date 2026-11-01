<div align="center">

# Troop Composition Planner

**部队编制规划器**

[简体中文](README.md) · **English** · [日本語](README.ja.md) · [한국어](README.ko.md)

[Español](README.es.md) · [Français](README.fr.md) · [Deutsch](README.de.md) · [Русский](README.ru.md)

Plan your army composition in Mount & Blade II: Bannerlord and compare target troop counts with your current totals.

![Game version](https://img.shields.io/badge/Bannerlord-v1.4.8-6b813a)
![Mod version](https://img.shields.io/badge/Version-v0.9.6-blue)
![Release status](https://img.shields.io/badge/Status-Pre--release-orange)

[**Download**](https://github.com/jareb1278515513/Bannerlord-Troop-Composition-Planner/releases) · [Usage](#usage) · [Changelog (Chinese)](CHANGELOG.md) · [Report an issue](https://github.com/jareb1278515513/Bannerlord-Troop-Composition-Planner/issues)

</div>

## Features

- **Eight languages**: Simplified Chinese, English, Japanese, Korean, Spanish, French, German, and Russian. Choose a language independently in MCM or follow the game; unsupported languages and missing translations fall back to English.
- **Global display preferences**: toggle soldier labels, prisoner labels, yellow excess warnings, and detailed hover hints in MCM. All are enabled by default.
- **Percentage-based composition**: choose target troop types and percentages to calculate target counts. Capacity can follow your party size limit or use a manually entered value.
- **Automatic training counts**: lower-tier troops count toward targets they can upgrade into. Troops with shared upgrade paths are split between reachable targets in proportion to their configured percentages, counting each soldier only once.
- **Multiple presets**: create, duplicate, rename, and directly switch between presets. Presets are stored in each campaign's save data.
- **Troop search**: search by troop name or ID and select from a dropdown on a dedicated configuration page.
- **Status labels**: identify target troops, troops in training, non-target troops, and excess counts. Prisoners have separate target and trainable labels.

The mod provides planning and statistics only. It does not automatically recruit, upgrade, dismiss, or transfer troops.

## Installation

**Supported game: Bannerlord v1.4.8**

**Required mods: Harmony, ButterLib, UIExtenderEx, and MCM v5**, using versions compatible with your game.

This README describes the current source version. Available downloads depend on the versions published on Releases.

1. Download **`TroopCompositionPlanner-v*-test.zip`** from [Releases](https://github.com/jareb1278515513/Bannerlord-Troop-Composition-Planner/releases), rather than a `Source code` archive.
2. Close the game and launcher, then extract the entire `TroopCompositionPlanner` folder from the ZIP into the game's `Modules` directory:

   ```text
   Modules/
   └── TroopCompositionPlanner/
       ├── SubModule.xml
       ├── bin/
       ├── GUI/
       └── ModuleData/
   ```

3. Enable **Troop Composition Planner (Test)** in the launcher. Place it after Harmony, ButterLib, UIExtenderEx, MCM v5, and the native campaign modules; for story campaigns, also place it after StoryMode.

When updating, replace the complete mod folder, including its GUI and ModuleData files. Before first use, back up your save and test with a copy. Further details are in the [installation and removal guide (Chinese)](Module/INSTALL-README.txt).

## Usage

Chinese button labels are included below to help you find the corresponding controls.

1. In a campaign, open the **Party** screen, then **Composition settings (编制设置)**.
2. Search for a troop type, open **Select troop (选择兵种)**, choose a result, and enter its percentage. The total must not exceed **100%**; any remainder is left as unallocated capacity.
3. Create, rename, or switch presets as needed, then click **Save and use (保存并使用)**. Cancel or Esc discards the edits; if the preset list is open, Esc closes that list first. Save the campaign normally to retain your settings when you load it again.
4. Open **Preset details (方案详情)** to view percentages, target counts, and current counts. Hover over troop labels for more information.

Open **MCM → Troop Composition Planner** for global preferences. Changes apply after saving in MCM and persist across campaigns. They affect this mod only; troop names and the MCM menu keep the game language. Composition presets remain in the Party screen.

**Current counts include troops already of the target type and lower-tier troops assigned to that target for planning.** For example, if 20 troops of type A can upgrade into B or C, with B set to 30% and C to 20%, A is split 3:2: 12 count toward B and 8 toward C. This changes statistical attribution only; no troops are actually upgraded.

Shared training troops are split only among reachable targets with positive percentages. If all such target percentages are zero, those troops do not count toward any target.

Labels appear on both sides of the party interaction screen. The outside side shows identity only, contributes no composition counts, and has no yellow excess label; its hover statistics refer to your party. Transfers update the preview, cancellation reverts it, and prisoners never count as active soldiers.

<details>
<summary><strong>Label guide</strong></summary>

| Applies to | Label meaning | Explanation |
| :--- | :--- | :--- |
| Troops | 🟢 Target (目标) | A troop type selected as a target in the preset |
| Troops | 🔵 Training (培养) / Automatic training (自动培养) | Lower-tier troops that can upgrade into a target |
| Troops | 🔴 Non-target (非目标) | Troops outside the target types and their upgrade paths |
| Troops | 🟡 Excess (超额) | The current count of an attributed target exceeds its target count; shown alongside the original identity label |
| Prisoners | 🟢 Target (目标) / 🔵 Trainable (可培养) | Potential reinforcements, excluded from current troop counts |
| Uncertain or missing data | ⚪ Grey notice | Data cannot be verified, or no positive percentage is set for reachable shared targets |

Only some of a shared troop type's target directions may be over quota; hover for details. A prisoner's “Trainable” label does not mean it can currently be recruited or upgraded. Non-target prisoners and heroes receive no composition labels.

</details>

## Status

**v0.9.6 is a pre-release test version.** Basic in-game usability has been reported for earlier versions, and 326 independent core tests, compilation, static checks, and package checks have passed. Save/load, disabling the mod, long-session performance, and compatibility with other mods still require dedicated validation. MCM menu registration, save/cancel behavior, and persistence after restarting still require manual validation.

Known limitations: exact recruitable prisoner counts are not provided; troop selection filtering relies on occupation flags; damaged configurations are preserved in their original form and fall back to read-only mode, with no interactive recovery tool yet.

## Source

`Source/` contains the core algorithms and game integration code. `Module/` contains the module manifest, UI resources, and installation guide. Local development documents, tests, helper tools, and build outputs are excluded from the repository. The source tree cannot be installed directly as a mod.

To build, you need Visual Studio / Build Tools, the .NET Framework 4.7.2 Developer Pack, and local installations of the game, UIExtenderEx, and MCM v5. Run the following in Developer PowerShell, replacing the placeholder with your game installation directory:

```powershell
msbuild TroopCompositionPlanner.sln /t:Rebuild /p:Configuration=Release /p:GameRoot="<game installation directory>"
```

Place the two mod DLLs from `Source/TroopCompositionPlanner.Game/bin/Release/` into the module's `bin/Win64_Shipping_Client/` directory, keeping the manifest, GUI resources, and ModuleData language files from `Module/`. Do not include game or prerequisite DLLs in your package.

## License

Original source code and project-owned resources are licensed under the [MIT License](LICENSE). Copyright (c) 2026 jareb1278515513. Use, modification, redistribution, and commercial use are permitted, provided the copyright and license notices are retained.

Bannerlord and third-party dependencies remain subject to their own licenses and are not covered by this MIT grant. When assembling a distribution manually, include the root LICENSE file in the mod folder.
