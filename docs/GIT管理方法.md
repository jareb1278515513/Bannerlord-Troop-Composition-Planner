# Troop Composition Planner — Git版本管理规范

本项目必须使用Git进行完整版本管理，从开发开始阶段就建立仓库。

## 1. 初始化要求

1. 检查项目目录是否已经存在Git仓库。
2. 如果不存在，执行`git init -b main`。
3. 创建适合C#、Visual Studio和Bannerlord MOD开发的`.gitignore`。
4. 创建README.md、CHANGELOG.md和docs目录。
5. 将MOD开发需求文档保存为`docs/requirements.md`。
6. 完成项目初始化后，创建首次提交。
7. 不得删除或覆盖已有Git历史。

## 2. 分支管理

采用轻量级功能分支策略：

- `main`：稳定主分支。
- `feature/*`：新增功能。
- `fix/*`：修复BUG。
- `refactor/*`：代码重构。
- `docs/*`：文档修改。

每个功能尽量独立开发和测试。

未经用户明确同意，不允许强制推送、删除远程分支或重写公共提交历史。

## 3. 提交规范

使用Conventional Commits格式：

- `feat: implement upgrade tree analyzer`
- `feat: add troop composition calculator`
- `feat: integrate party screen markers`
- `fix: prevent duplicate training allocation`
- `refactor: separate roster adapter`
- `docs: update requirements`
- `test: add capacity calculation tests`
- `chore: initialize repository`

每次提交应对应一个明确、可追溯的修改目标。

## 4. Codex工作要求

每次开始任务时：

1. 检查`git status`。
2. 检查当前分支。
3. 阅读相关需求文档。
4. 不覆盖用户已有未提交修改。
5. 根据任务创建或切换合适的分支。

每次完成任务时：

1. 检查代码差异。
2. 执行可用的编译与测试。
3. 记录实际测试结果。
4. 更新必要的文档。
5. 提交本次任务相关文件。
6. 汇报提交哈希、分支和测试结果。

不得声称未执行的测试已经通过。

## 5. 版本管理

采用语义化版本号：

- `v0.1.0`：核心计算模块可用。
- `v0.2.0`：升级树识别完成。
- `v0.3.0`：游戏数据集成完成。
- `v0.4.0`：队伍管理界面集成。
- `v0.5.0`：俘虏标记完成。
- `v0.9.0`：完整功能测试版。
- `v1.0.0`：首次稳定发布版。

以上为规划版本，不代表功能已经完成。

正式版本发布时创建Git Tag。

## 6. 安全与文件管理

禁止提交：

- 游戏本体DLL。
- 第三方前置DLL。
- 未授权的游戏资源。
- 用户个人存档。
- 密钥、令牌或密码。
- 本地机器绝对路径配置。
- 大型临时编译文件。

第三方依赖通过本地引用、构建参数或合法的包管理方式获取。

## 7. GitHub远程仓库

如果用户提供GitHub仓库地址并授权推送：

1. 配置`origin`。
2. 检查远程仓库状态。
3. 推送已确认的分支。
4. 后续按功能开发、测试、提交和推送。

在未获得用户授权前，不要自动创建公开仓库或推送源码。

## 8. 最终要求

项目必须做到：

- 可以查看完整修改历史。
- 可以回退到任意稳定提交。
- 可以独立开发和测试新功能。
- 可以使用Git Tag标记发布版本。
- 可以从仓库源码重新构建MOD。
- Git仓库中不包含游戏本体及未经授权的第三方资源。

请在MOD正式开发前完成Git初始化和版本管理配置，并将其纳入后续所有开发阶段。