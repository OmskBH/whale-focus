# Contributing

欢迎提交 Issue 或 PR。这个项目是一个小型的本地 Windows 桌面工具，保持简单、离线、低干扰比堆叠功能更重要。

## 本地开发

环境：Windows 10 / 11 x64、.NET 9 SDK。项目没有 npm 或第三方 NuGet 依赖。

```powershell
# 核心逻辑测试（10 项）
dotnet run --project tests/WhaleFocus.Tests/WhaleFocus.Tests.csproj -c Release

# 构建并运行界面
dotnet build WhaleFocus.sln -c Release
dotnet run --project src/WhaleFocus/WhaleFocus.csproj -c Release -- --demo

# 运行真实窗口冒烟测试（会短暂弹出窗口，演示计时约需 1 分钟）
dotnet run --project src/WhaleFocus/WhaleFocus.csproj -c Release -- --autotest .\artifacts\autotest
```

发布前打包：

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-release.ps1 -Version 1.4.1
```

脚本会在 `artifacts/` 写入 `鲸鱼专注.exe`、5 个原生运行库 DLL、便携 ZIP 与 `SHA256SUMS.txt`；这些生成物已被 `.gitignore` 忽略，不要提交。

## 修改约定

- **计时核心**位于 `src/WhaleFocus.Core/`，保持纯 C#、无 UI 依赖；每个行为变化都应在 `tests/WhaleFocus.Tests/Program.cs` 补充可复现测试。
- **WPF 界面**位于 `src/WhaleFocus/`，目标框架 `net9.0-windows`，启用 `TreatWarningsAsErrors` 与 nullable。
- 保持运行时**不联网**、无遥测、无自动更新、无后台服务。
- 提醒不得抢占键盘焦点或弹出会阻塞操作的系统对话框。
- 调整布局后，请检查 404 × 380 逻辑像素下的命中测试、拖动隔离与托盘召回。
- 不提交 `bin/`、`obj/`、`publish/`、`artifacts/`、`WhaleFocusData/`、`*.exe`、`*.zip`、日志或本机 `settings.json`。
- 不把个人路径、用户名、账号信息或未确认授权的素材写入源码、测试与文档。

## 素材与语音

- 角色图、图标与组合音效由 `tools/generate_assets.py` 确定性生成；修改 `design/` 的源文件后请重新运行脚本并检查差异。
- `tools/generate_voices.py` 需要联网与额外 Python 包，普通构建不需要它。当前固定 WAV 已提交在 `design/voices/` 与 `src/WhaleFocus/Assets/sounds/`。
- 新增或替换素材前，请阅读 [`ASSETS.md`](ASSETS.md) 并确认再分发权利；不要提交来源不明的第三方素材。
- 固定源音频不要用会重采样的工具覆盖；处理流程应保持可复现。

## 测试与冒烟钩子

- `--demo`：演示模式，间隔 12 / 24 / 36 秒，休息 6 秒。
- `--preview <目录>`：输出正式配置的待机、运行、暂停、设置面板预览后退出。
- `--autotest <目录>`：驱动真实窗口并执行 82 项冒烟测试后退出。
- `WHALEFOCUS_DATA_DIR`：指定隔离的数据目录（建议测试时使用）。
- `WHALEFOCUS_TEST_INSTANCE`：为测试进程使用独立的单实例名称，便于在已运行正式版时回归。
- `WHALEFOCUS_TEST_LOG`：输出逐事件测试日志。

这些参数只在开发/测试时使用，不影响普通双击启动。

## 提交与 PR

- 建议使用简洁的 conventional commit 前缀：`feat:`、`fix:`、`docs:`、`ci:`、`test:`、`chore:`。
- 一个 PR 尽量只解决一件事；界面变更请附截图或说明，计时核心变更请附测试结果。
- 提交前确保 `git status` 中没有运行数据、构建产物或本机二进制。
- 维护者发布版本时更新 `CHANGELOG.md`、`release/<tag>/README.md` 与项目版本号，然后推送对应 tag。

欢迎通过 Issue 报告复现步骤、系统版本、期望结果与实际结果；请勿上传含个人路径的日志或录音原件。
