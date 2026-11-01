<div align="center">

# 部队编制规划器

**Troop Composition Planner**

**简体中文** · [English](README.en.md) · [日本語](README.ja.md) · [한국어](README.ko.md)

[Español](README.es.md) · [Français](README.fr.md) · [Deutsch](README.de.md) · [Русский](README.ru.md)

为《骑马与砍杀2：霸主》设置兵种比例，随时查看目标人数与实际人数。

![游戏版本](https://img.shields.io/badge/Bannerlord-v1.4.8-6b813a)
![模组版本](https://img.shields.io/badge/版本-v0.9.6-blue)
![发布状态](https://img.shields.io/badge/状态-测试版-orange)

[**下载安装包**](https://github.com/jareb1278515513/Bannerlord-Troop-Composition-Planner/releases) · [使用方法](#使用方法) · [更新日志](CHANGELOG.md) · [反馈问题](https://github.com/jareb1278515513/Bannerlord-Troop-Composition-Planner/issues)

</div>

## 功能

- **八种语言**：支持简体中文、英语、日语、韩语、西班牙语、法语、德语和俄语，可在 MCM 中独立选择或跟随游戏；未支持的语言及缺失译文回退英文。
- **全局显示偏好**：在 MCM 中开关士兵标签、俘虏标签、黄色超额提醒和详细悬停说明，默认全部开启。
- **按比例编制**：选择目标兵种、填写比例，自动计算人数；容量可跟随部队上限或手动设置。
- **自动计算培养兵**：低级兵计入可升级的目标，共享升级路线按目标比例分摊，每人只计一次。
- **多套方案**：支持新建、复制、改名和直接切换，方案随战役存档保存。
- **搜索选兵**：独立配置页面，按兵种名称或 ID 搜索，下拉选择。
- **直观标签**：士兵显示目标、培养、非目标与超额；俘虏单独标记目标与可培养。

仅提供规划与统计，不自动招募、升级、解散或转移士兵。

## 安装

**适用版本：Bannerlord v1.4.8**

**前置模组：Harmony、ButterLib、UIExtenderEx、MCM v5**，请使用适配当前游戏的版本。

本页介绍当前源码版本；可下载版本以 Releases 页面实际发布的安装包为准。

1. 从 [Releases](https://github.com/jareb1278515513/Bannerlord-Troop-Composition-Planner/releases) 下载 **`TroopCompositionPlanner-v*-test.zip`**，不要下载 `Source code`。
2. 关闭游戏和启动器，将 ZIP 内整个 `TroopCompositionPlanner` 文件夹解压到游戏的 `Modules` 目录：

   ```text
   Modules/
   └── TroopCompositionPlanner/
       ├── SubModule.xml
       ├── bin/
       ├── GUI/
       └── ModuleData/
   ```

3. 在启动器勾选 **Troop Composition Planner (Test)**，放在 Harmony、ButterLib、UIExtenderEx、MCM v5 和原版战役模块之后；剧情模式也需放在 StoryMode 之后。

升级请替换本模组的完整目录，包括 GUI 和 ModuleData 文件。首次使用建议先备份存档并用副本验证。详见[安装与卸载说明](Module/INSTALL-README.txt)。

## 使用方法

1. 战役中打开**部队 → 编制设置**。
2. 搜索兵种，点击**选择兵种**添加目标，填写比例；合计不超过 **100%**，剩余为自由名额。
3. 按需新建、改名或切换方案，点击**保存并使用**；取消或 Esc 放弃编辑。方案列表展开时，Esc 先收起列表。保留到下次读档还需正常保存战役。
4. 点击**方案详情**查看比例、目标数和实际数；悬停兵种标签查看说明。

全局设置入口为 **MCM → Troop Composition Planner**，确认保存后生效，并跨战役保留。只改变本 Mod 的显示；兵种名称和 MCM 菜单沿用游戏语言，编制方案仍在部队页面配置。

**实际人数包含现役与培养兵。** 例如 A 有 20 人，可升级为 B 或 C；B 设 30%、C 设 20%，则 A 按 3∶2 分为 B 的 12 人和 C 的 8 人。只改变统计归属，不实际升级。

共享培养兵只按其可达目标的正比例分摊；这些目标的比例全为 0 时，不计入任何目标。

部队交互界面两侧均显示标签：外侧只显示目标、培养等身份，不计入编制，也不显示黄色超额；悬停中的目标统计取自玩家侧。转移预览更新人数，取消撤销，俘虏始终不计入士兵实际人数。

<details>
<summary><strong>标签说明</strong></summary>

| 对象 | 标签 | 含义 |
| :--- | :--- | :--- |
| 士兵 | 🟢 目标 | 方案选定的目标兵种 |
| 士兵 | 🔵 培养 / 自动培养 | 可升级为目标的低级兵 |
| 士兵 | 🔴 非目标 | 不属于目标及其培养路线 |
| 士兵 | 🟡 超额 | 归属目标的实际数超出目标数，与原有身份标签同时显示 |
| 俘虏 | 🟢 目标 / 🔵 可培养 | 潜在补员，不计入士兵实际人数 |
| 异常或缺失数据 | ⚪ 灰色提示 | 无法核验，或共享路线未设有效比例 |

共享培养兵可能只有部分方向超额，悬停可查看详情。俘虏“可培养”不代表当前能够招募或升级；非目标俘虏和英雄不显示编制标签。

</details>

## 当前状态

**v0.9.6 为预发布测试版。** 此前版本已有游戏内基本可用反馈，并通过 326 项独立核心测试和编译、静态与安装包检查；存档重载、禁用、长时间性能及其他 MOD 组合仍需专项验证。 MCM 菜单注册、保存/取消及重启恢复仍需手动验证。

已知限制：暂不提供精确可招募俘虏人数；选兵筛选依赖兵种职业标记；损坏配置保留原文并只读降级，暂不提供交互恢复工具。

## 源码

`Source/` 包含核心算法与游戏接入代码，`Module/` 包含模块清单、界面资源和安装说明。仓库不包含本地开发文档、测试、辅助工具及编译产物，源码不能直接作为模组安装。

编译需要 Visual Studio / Build Tools、.NET Framework 4.7.2 开发包，以及本地游戏、UIExtenderEx 和 MCM v5。在 Developer PowerShell 中运行，将游戏路径替换为自己的安装目录：

```powershell
msbuild TroopCompositionPlanner.sln /t:Rebuild /p:Configuration=Release /p:GameRoot="<游戏安装目录>"
```

编译后，将 `Source/TroopCompositionPlanner.Game/bin/Release/` 中的两个自有 DLL 放入模块的 `bin/Win64_Shipping_Client/`，并保留 `Module/` 中的模块清单、GUI 资源和 ModuleData 语言文件。不要打包游戏或前置 DLL。

## 许可证

本项目的原创源码及自有资源采用 [MIT 许可证](LICENSE)，版权署名为 Copyright (c) 2026 jareb1278515513。允许使用、修改、再分发及商用，须保留版权和许可声明。

Bannerlord 及第三方依赖仍遵循各自的授权，不包含在本项目的 MIT 授权范围内。手动组装分发包时，将根目录 LICENSE 一并放入模组目录。
