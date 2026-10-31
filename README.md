# Troop Composition Planner

《骑马与砍杀2：霸主》部队编制规划器。目标游戏为v1.4.8，提供兵种比例、自由名额、培养统计、原版队伍标记与俘虏潜在补员提示，保持原版玩法不变。

## 当前状态

2026年10月31日完成阶段2核心算法的第一轮实现：容量与比例、升级图与六类分类、多目标培养分配、缺额超额和俘虏独立统计。50项独立测试在Debug和Release均通过，包含3000组比例随机检查、2000组名册检查及最高10000节点合成图。

只读游戏数据适配层已针对本地v1.4.8程序集编译通过。当前仍没有SubModule入口、原版UI扩展或配置保存，不能直接安装或在游戏内使用。游戏内功能未验证。

## 文档

- [开发实施计划书](docs/开发实施计划书.md)：阶段、架构、算法规则、估算、风险与交付条件。
- [阶段1技术核验报告](docs/阶段1技术核验报告.md)：本地依赖、真实API、UI结构和待验证项。
- [测试验收矩阵](docs/测试验收矩阵.md)：原需求T01至T22与边界用例。
- [需求快照](docs/requirements.md)：与原始doc目录需求逐字一致，便于版本追踪。
- [Git管理方法](docs/GIT管理方法.md)：分支、提交、发布与依赖管理。
- [更新日志](CHANGELOG.md)。

## 接口编译核验

核心工程与独立测试无需游戏、第三方包或网络，使用Visual Studio MSBuild和本机.NET Framework 4.7.2参考程序集。为使用已就绪的离线工具链，核心当前以net472构建，纯算法不引用游戏；未来若需要再增加netstandard2.0目标。测试工程采用零第三方依赖的独立断言运行器，不是dotnet test项目。

~~~powershell
./tools/Test-Core.ps1
./tools/Test-Core.ps1 -Configuration Debug
~~~

脚本会重新构建TroopCompositionPlanner.sln，运行独立测试并保存结果到artifacts/core-tests。可直接用Visual Studio打开解决方案。游戏桥接单独构建，不影响无游戏环境下的核心测试：

~~~powershell
./tools/Test-GameBridge.ps1 -GameRoot '<本机Bannerlord安装根目录>'
~~~

桥接输出为x64，仅供编译核验，不包含SubModule入口。TaleWorlds依赖均不复制到输出目录。源码位于Source，测试位于Tests。

在仓库根目录运行PowerShell：

~~~powershell
.\tools\Test-ApiSurface.ps1 -GameRoot '<本机Bannerlord安装根目录>'
~~~

要求本地游戏、UIExtenderEx、Roslyn编译器和.NET Framework 4.7.2引用程序集。可用CompilerPath和FrameworkReferencePath参数指定现有工具。探针只编译到artifacts/api-probe，不执行游戏代码或部署Modules。编译成功只证明签名可引用。

## 后续执行

用户已授权继续离线开发，并禁止代理打开游戏测试。后续实现配置持久化、刷新协调、原版界面和加载入口；需要运行证据时提供手动测试步骤，由用户自行执行。Modules继续只供只读参考，不自动部署。机器路径由本地参数提供，不提交游戏或第三方前置DLL及存档。详细人工验证清单见测试验收矩阵。
