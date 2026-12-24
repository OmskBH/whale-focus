# 鲸鱼专注 · WhaleFocus

![代码许可：MIT](https://img.shields.io/badge/code%20license-MIT-yellow)
![核心测试：10 项通过](https://img.shields.io/badge/core%20tests-10%20passing-brightgreen)
![.NET 9 / WPF](https://img.shields.io/badge/.NET-9%20%C2%B7%20WPF-512bd4)
![Windows 10/11 x64](https://img.shields.io/badge/platform-Windows%2010%2F11%20x64-0078d4)
![离线运行](https://img.shields.io/badge/runtime-offline-171512)
![AI 辅助开发：DeepSeek Flash](https://img.shields.io/badge/AI%20assisted-deepseek--flash-6f42c1)

一只会提醒你护眼、起身活动和喝水的鲸鱼桌宠。**WhaleFocus（鲸鱼专注）** 是一个纯本地的 Windows 悬浮计时器：三个倒计时并行运行，到点后用气泡、提示音和中文语音提醒，随后自动进入短暂的休息时间。

![待机界面](docs/preview-ready.png)

## 功能亮点

- **三个独立倒计时**：默认护眼 20 分钟、久坐 40 分钟、喝水 50 分钟；点击“开始专注”后同时运行，可分别自定义间隔。
- **不打扰的提醒**：到点后角色轻微弹跳、显示对话气泡，并按场景播放“提示音 → 120 ms 间隔 → 中文语音”；不弹系统对话框，不抢键盘焦点。
- **同时到期自动合并**：例如第 40 分钟护眼与久坐一起到期，只显示一次组合气泡并播放对应组合音效，再依次播放对应语音。
- **自动休息**：任意提醒触发后，三个倒计时与“已专注”一起暂停（默认 1 分钟），休息结束后自动继续。
- **时间与声音设置**：可修改护眼 / 久坐 / 喝水 / 休息分钟数（各 1–600 分钟），调节总音量（0–100%）、静音，并逐项试听完整提醒。
- **悬浮窗与托盘**：紧凑的 404 × 380 逻辑像素窗口，可拖动并记住位置；支持置顶、静音、最小化到任务栏、隐藏到系统托盘和单实例唤醒。
- **离线、私密**：运行时不联网、无广告、无后台服务；设置只保存在本机。

## 下载与运行

Windows 10 / 11 x64 用户可从本仓库的 [Releases](../../releases/latest) 下载最新版本的 `鲸鱼专注-v1.4.1-win-x64.zip` 便携包。它自带 .NET 9 运行时，不需要另装 .NET；解压后**把整个文件夹放在一起使用**，保留 `鲸鱼专注.exe` 与同目录的 5 个原生运行库 DLL。

> 仓库不提交约 70 MB 的构建产物。推送 `v*` 标签后，[发布工作流](.github/workflows/release.yml) 会在 Windows 环境重新构建、运行测试、打包并创建 GitHub Release，Release 只附带 ZIP 与 `SHA256SUMS.txt`。不要单独下载或移动 EXE：它需要与 5 个运行库 DLL 位于同一目录。
>
> v1.4.1 发布说明见 [`release/v1.4.1/README.md`](release/v1.4.1/README.md)。2026-12-24 最终修复版本地构建 `鲸鱼专注.exe` 的 SHA-256 为 `97F66BEF88FEE0F3AE796BF6424ED379447DDB6DCBE4883D6313F26115F8C66D`，便携 ZIP 的 SHA-256 为 `54207ACCDBE5AD20653647ADD3D6A8ED29458AD7B491A7EC2B0DD8FA1F42CB22`；原始交付旧构件的历史哈希见验证记录。

### 直接使用

1. 解压便携包后双击同目录的 `鲸鱼专注.exe`，小鲸鱼会悬浮在桌面右下角，可拖到合适的位置。
2. 点击右侧蓝色主按钮“开始专注”，三个倒计时同时开始。
3. 到点后按提示看着远处、起身活动或喝水；休息结束后自动继续计时。
4. 右上角齿轮用于设置间隔、休息时长、音量、静音和逐项试听。

### 快速预览提醒效果

```powershell
& ".\鲸鱼专注.exe" --demo
```

演示模式将间隔缩短为 12 / 24 / 36 秒、休息 6 秒，标题旁会出现“演示”徽标。正常双击启动不会进入演示模式。

完整的按钮、托盘、设置与常见问题说明见 [`使用说明.txt`](使用说明.txt)。

## 界面预览

| 待机 | 运行中 |
| --- | --- |
| ![待机界面](docs/preview-ready.png) | ![运行中界面](docs/preview-running.png) |

| 时间与声音设置 | 提醒与休息（演示模式） |
| --- | --- |
| ![设置面板](docs/preview-settings.png) | ![提醒效果](docs/preview-resting.png) |

以上图片由真实 WPF 窗口以 2.5× 分辨率渲染，未做手工修饰。

## 隐私与本地数据

- 程序运行时不发起网络请求，不包含遥测、广告 SDK 或自动更新。
- 设置与位置保存在 `%LOCALAPPDATA%\WhaleFocus\settings.json`；运行音频缓存与播放包也位于该目录。
- 若首选目录不可写，会依次回退到临时目录或程序旁的 `WhaleFocusData`；可用环境变量 `WHALEFOCUS_DATA_DIR` 指定独立数据目录。
- 想恢复默认状态，退出程序后删除 `settings.json` 即可。
- 提示音为本地固定 WAV；中文语音只在生成素材时使用在线 TTS，最终程序不联网。

## 从源码构建

环境要求：Windows 10 / 11 x64、[.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0)。项目没有第三方 NuGet 依赖。

```powershell
# 1. 核心逻辑测试（10 项）
dotnet run --project tests/WhaleFocus.Tests/WhaleFocus.Tests.csproj -c Release

# 2. 构建整个解决方案
dotnet build WhaleFocus.sln -c Release

# 3. 以演示模式启动
dotnet run --project src/WhaleFocus/WhaleFocus.csproj -c Release -- --demo

# 4. 发布 win-x64 自包含便携版（EXE 与原生运行库 DLL 位于同一输出目录）
dotnet publish src/WhaleFocus/WhaleFocus.csproj -c Release -r win-x64 `
  --self-contained true -p:PublishSingleFile=true `
  -p:EnableCompressionInSingleFile=true `
  -p:DebugType=None -p:DebugSymbols=false -o publish
```

> 请不要加 `IncludeNativeLibrariesForSelfExtract=true`：那会把 WPF 原生运行库嵌入单文件并在首次启动时解包到 `%TEMP%`；某些受限环境或临时目录异常时会导致启动失败。保留 5 个 DLL 与 EXE 同目录可完全避免这一步。

也可以使用仓库内的发布脚本，一次完成测试、便携版发布、ZIP 与校验文件生成：

```powershell
powershell -ExecutionPolicy Bypass -File scripts\build-release.ps1 -Version 1.4.1
```

产物写入 `artifacts/`：

- `鲸鱼专注.exe` 与同目录的 `D3DCompiler_47_cor3.dll`、`PenImc_cor3.dll`、`PresentationNative_cor3.dll`、`vcruntime140_cor3.dll`、`wpfgfx_cor3.dll`：可直接运行的便携版，必须保持在一起；
- `鲸鱼专注-v1.4.1-win-x64.zip`：含上述 6 个程序文件、使用说明与三张预览图的完整便携包；
- `SHA256SUMS.txt`：便携 ZIP 的 SHA-256（GitHub Release 的校验依据）。

可选素材重建（需要 Python、Pillow、numpy；语音重合成另需网络及 `edge-tts soundfile scipy`）：

```powershell
python tools/generate_assets.py
python tools/generate_voices.py   # 可选，仅重新生成语音时使用
```

`tools/generate_assets.py` 是确定性的：图像/图标重绘后，重复运行得到相同的资源文件；`tools/generate_voices.py` 依赖在线语音服务，不同时间的结果可能有细微差异。当前发布使用的固定源文件在 `design/` 中，普通构建不需要运行任一脚本。

## 测试与验证

- **核心逻辑 10 / 10**：`tests/WhaleFocus.Tests` 覆盖计时、提醒合并、休息后自动继续、手动暂停、小步推进无漂移、重置、下一次提醒选择及非法配置拒绝。当前发布整理已重新运行并通过。
- **真实 WPF 冒烟测试 82 / 82**：`鲸鱼专注.exe --autotest <输出目录>` 驱动真实窗口、按钮命中测试、设置面板、音频释放、语音顺序与自动继续；修复后的 v1.4.1 重建 EXE 于 2026-12-24 通过 **82 / 82**，并覆盖最小化到任务栏、从任务栏/托盘恢复与显式隐藏到托盘。
- **发布版复验**：原始交付旧构件保留 79 项历史记录，修复后重建版为 82 项；详见 [`docs/verification-v1.4.1.md`](docs/verification-v1.4.1.md)。
- **GitHub Actions**：每次 push / pull request 在 `windows-latest` 上构建并运行核心测试，配置见 [`.github/workflows/ci.yml`](.github/workflows/ci.yml)。

> 自动化环境没有可用的扬声器，语音听感、语速与音量的主观效果需由使用者试听确认；脚本中的测试钩子不影响普通启动。

## 项目结构

```text
.
├── WhaleFocus.sln
├── src/
│   ├── WhaleFocus.Core/          # 纯 C# 计时状态机，无 UI 依赖
│   └── WhaleFocus/               # .NET 9 WPF 悬浮界面
│       ├── App.xaml(.cs)         # 单实例、启动参数、异常日志
│       ├── MainWindow.xaml(.cs)  # 界面、动画、交互、内置冒烟测试
│       ├── Services/             # 托盘、提示音、设置、存储路径、文案
│       └── Assets/               # 角色图、图标、7 段音效、3 条语音
├── tests/WhaleFocus.Tests/       # 无第三方框架的 10 项核心测试
├── tools/
│   ├── generate_assets.py        # 重建角色图、图标与组合音效
│   └── generate_voices.py        # 可选：重新合成三条中文语音
├── design/                       # 原始素材与固定音频源文件
├── docs/                         # 真实界面预览与验证记录
├── scripts/
│   ├── build-release.ps1         # 本地与 CI 共用的发布打包脚本
│   └── setup-github.ps1          # 可选：设置 About、topics 和标签
├── release/v1.4.1/README.md      # 当前版本发布说明
├── .github/
│   ├── ISSUE_TEMPLATE/
│   └── workflows/                # ci.yml + release.yml
├── AI_USAGE.md                   # AI 参与范围
├── ASSETS.md                     # 素材来源与授权提示
├── CHANGELOG.md
├── CONTRIBUTING.md
├── GITHUB_PUBLISHING.md
├── LICENSE
└── README.md
```

## 计时模型

`WhaleFocus.Core.TimerEngine` 的 `Advance(delta)` 是一个可确定性测试的状态机：

1. 只在 `Running` 状态扣减三个余额并累计 `Elapsed`。
2. 任一余额归零即进入 `Resting`，重置到期项目的下一轮倒计时；其他项目保持剩余值，并记录 `ActiveReminders`。
3. `Resting` 只扣减 `RestDuration`，结束后回到 `Running` 并由 UI 自动继续。
4. `Ready` 与 `Paused` 下调用 `Advance` 不改变任何数值。

WPF 端每 200 ms 用 `Stopwatch` 计算真实时间增量，UI 线程偶尔卡顿不会造成固定漂移；超过 5 秒的间隔按休眠处理，不会醒来后连续补响。

## 素材、许可与 AI 声明

- **代码与项目文档**采用 [MIT License](LICENSE)。
- **角色立绘、衍生图标、提示音与 TTS 语音**不属于 MIT 授权范围，其来源和发布前注意事项见 [`ASSETS.md`](ASSETS.md)。在将素材作为开源项目再分发之前，请确认拥有相应权利或先用自定义素材替换。
- 中文语音由 `zh-CN-XiaoxiaoNeural` 在线合成后固定为本地 WAV；微软在线语音输出可能受其服务条款约束，商业分发前请自行确认。相关说明同样记录在 [`ASSETS.md`](ASSETS.md)。
- 本仓库的代码、测试、文档与发布物料在 **DeepSeek Harness** 中由编程智能体编写、修改和整理，当前会话模型为 **`deepseek-flash`（DeepSeek Flash）**。用户提出产品需求、提供素材并确认方向；历史记录与验证边界见 [`AI_USAGE.md`](AI_USAGE.md)。
- AI 生成内容可能存在错误或遗漏。本项目是桌面提醒工具，不提供医疗建议；实际使用前请自行评估。

## 贡献与发布

- 欢迎提交 Issue 或 PR，先阅读 [`CONTRIBUTING.md`](CONTRIBUTING.md)。
- 版本变更见 [`CHANGELOG.md`](CHANGELOG.md)。
- GitHub 仓库创建、About 文案、topics、Release 与推送命令见 [`GITHUB_PUBLISHING.md`](GITHUB_PUBLISHING.md)。

## 许可

源代码与项目文档使用 [MIT License](LICENSE)。素材的授权范围单独说明于 [`ASSETS.md`](ASSETS.md)。
