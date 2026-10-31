# Troop Composition Planner

《骑马与砍杀2：霸主》部队编制规划器。目标游戏为v1.4.8，提供兵种比例、自由名额、培养统计、原版队伍标记与俘虏潜在补员提示，保持原版玩法不变。

## 当前状态

2026年10月31日完成阶段2核心算法第一版、阶段3刷新协调及生命周期源码，并推进阶段4最小原版队伍UI接入。83项独立测试在Debug和Release均通过，包含25项刷新回归、8项概览投影、3000组比例随机检查、2000组名册检查及最高10000节点合成图。

只读游戏适配、生命周期及UI源码已针对本地v1.4.8与UIExtenderEx程序集在Debug和Release编译通过。新增PartyVM打开/刷新/关闭绑定、可展开概览与说明提示，使用局部XML插入，不替换原版界面。刷新采用事件合并、轻量补查、缓存和失败退避；取消临时预览不提交培养分配变化。尚无SubModule.xml、编制设置窗口、逐兵种明细/状态标记或配置保存，不能直接安装使用。阶段3运行对账与阶段4界面布局、提示、原版操作均待手测，未标记整体通过。

概览包括方案名称、成员/英雄/伤兵、普通兵容量、目标现役/培养、两类缺额、自由比例/名额/占用、非目标/待分配/异常人数、超限和俘虏已识别潜在补员。缺目标时相关汇总显示无法核验，俘虏不抵扣现役缺额；目前只有空的内存方案，明确提示后续接入完整配置，不伪造示例兵种。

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

桥接输出为x64，包含入口源码的编译结果，仅供接口核验，不是完整安装包。TaleWorlds依赖均不复制到输出目录。源码位于Source，测试位于Tests；当前只有空的内存方案，不写入游戏名册或存档载荷。

阶段4新增UI静态校验；先构建对应配置，再运行：

~~~powershell
./tools/Test-PartyUi.ps1 -GameRoot '<本机Bannerlord安装根目录>' -Configuration Release
~~~

该脚本只用Mono.Cecil读取本MOD与本地提示VM的元数据，检查唯一XPath、内嵌XML与源码一致、绑定/命令、回调声明和内存中的插入结果；不加载执行本MOD或游戏程序集，不保存原版XML。当前复用已安装Harmony目录中的Mono.Cecil，也可用CecilPath指定已有副本。静态通过不等于界面渲染或鼠标/手柄操作通过。

在仓库根目录运行PowerShell：

~~~powershell
.\tools\Test-ApiSurface.ps1 -GameRoot '<本机Bannerlord安装根目录>'
~~~

要求本地游戏、UIExtenderEx、Roslyn编译器和.NET Framework 4.7.2引用程序集。可用CompilerPath和FrameworkReferencePath参数指定现有工具。探针只编译到artifacts/api-probe，不执行游戏代码或部署Modules。编译成功只证明签名可引用。

## 后续执行

用户已授权继续离线开发，并禁止代理打开游戏测试。下一步继续阶段4逐兵种目标明细、士兵状态及Tooltip，再做阶段4B俘虏标记；阶段5再接入完整设置与持久化。需要运行证据时提供测试包与手动步骤，由用户自行执行；当前无需打开游戏。Modules继续只供只读参考，不自动部署。机器路径由本地参数提供，不提交游戏或第三方前置DLL及存档。详细人工验证清单见测试验收矩阵。
