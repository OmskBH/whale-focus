# GitHub 发布指南

本仓库已整理为可直接推送的本地 Git 仓库：分支为 `main`，当前版本标签为 `v1.4.1`，还没有配置远端。本文记录建议的 About、topics、Release 与首次推送步骤。内容由本仓库维护者（AI 编程智能体，模型 `deepseek-flash`）整理。

> **公开前先确认素材权利。** 请先阅读 [`ASSETS.md`](ASSETS.md)，确认角色立绘、提示音、久坐钟声与微软 TTS 语音的输出可以按计划公开再分发。如果暂时不能确认，先创建私有仓库，或替换相应素材后再公开。

## 1. 创建 GitHub 仓库

在 GitHub 新建名为 `whale-focus` 的空仓库（不要初始化 README、`.gitignore` 或 License），或使用 GitHub CLI：

```powershell
gh repo create <你的GitHub用户名>/whale-focus --public --description "鲸鱼专注：会提醒护眼、起身和喝水的 Windows 悬浮桌宠计时器。.NET 9 / WPF，完全离线。"
```

如果仓库已创建，在仓库根目录关联远端并推送：

```powershell
git remote add origin https://github.com/<你的GitHub用户名>/whale-focus.git
git push -u origin main
git push origin v1.4.1
```

推送 `main` 会触发 [`.github/workflows/ci.yml`](.github/workflows/ci.yml)；推送 `v1.4.1` 标签会触发 [`.github/workflows/release.yml`](.github/workflows/release.yml)，在 `windows-latest` 上重新运行测试、构建自包含便携版、生成便携 ZIP 与 `SHA256SUMS.txt`，并创建 GitHub Release。

> 标签工作流需要仓库 Actions 处于启用状态，并使用工作流中声明的 `contents: write` 权限。首次发布前可在 Actions 页面确认运行结果。

## 2. Repository About

**Description：**

```text
鲸鱼专注：会提醒护眼、起身和喝水的 Windows 悬浮桌宠计时器。.NET 9 / WPF，完全离线，含桌面悬浮窗、组合提醒和中文语音。
```

**Website：** 留空。桌面应用不需要 GitHub Pages。

**Topics（18 个）：**

```text
desktop-pet
focus-timer
break-reminder
eye-care
hydration-reminder
sedentary-reminder
productivity
windows
wpf
dotnet
csharp
self-contained
offline-app
desktop-widget
whale
timer
ai-assisted
personal-project
```

**Social preview：** 建议上传 [`docs/preview-ready.png`](docs/preview-ready.png) 或以该图为主体重新裁切为 1280 × 640。

## 3. Release 标注

- Tag：`v1.4.1`
- Title：`鲸鱼专注 v1.4.1`
- Release notes：由 [`release/v1.4.1/README.md`](release/v1.4.1/README.md) 自动读取
- 自动附加文件：
  - `鲸鱼专注-v1.4.1-win-x64.zip`（含 `鲸鱼专注.exe`、5 个原生运行库 DLL、使用说明与三张预览图）；
  - `SHA256SUMS.txt`（便携 ZIP 的 SHA-256）。

Release notes 开头建议：

```markdown
鲸鱼专注 v1.4.1：三条中文提醒语音改为自然默认语速，保留 3 秒容器与既有音效、设置、试听逻辑。
Windows 10/11 x64 请下载便携 ZIP，解压后保持 EXE 与 5 个 DLL 同目录运行，无需另装 .NET。

AI 声明：本仓库代码、文档与发布配置由 DeepSeek Harness 中的 deepseek-flash（DeepSeek Flash）智能体编写与整理；素材权利与使用限制见 ASSETS.md。
```

## 4. 标签与模板

GitHub 默认自带 `bug`、`enhancement`、`documentation`、`good first issue`、`help wanted`。建议再创建：

| 标签 | 颜色 | 用途 |
| --- | --- | --- |
| `ui` | `fbca04` | WPF 界面、托盘、动画、拖动与交互 |
| `audio` | `1d76db` | 提示音、语音、混音、音量与播放 |
| `timer-core` | `5319e7` | 计时状态机、提醒合并、休息与恢复 |
| `packaging` | `bfd4f2` | 构建、发布工作流与安装包 |

使用 GitHub CLI 一键设置 About、topics 与新增标签：

```powershell
powershell -ExecutionPolicy Bypass -File scripts\setup-github.ps1 -Repository <你的GitHub用户名>/whale-focus
```

需要先执行 `gh auth login`。脚本只更新仓库设置与标签，不会替你推送代码或发布 Release。

## 5. 发布前检查清单

- [ ] `git status --short` 为空；`git ls-files` 中没有 `鲸鱼专注.exe`、根目录运行库 DLL、便携 ZIP、`WhaleFocusData/`、日志、`bin/`、`obj/`、`artifacts/` 或个人路径；
- [ ] `git log --oneline --decorate` 包含 `main` 与 `v1.4.1`；
- [ ] 运行过 `powershell -ExecutionPolicy Bypass -File scripts\build-release.ps1 -Version 1.4.1`，核心测试 10 / 10 通过，产物与本地校验文件生成成功；
- [ ] 已处理 [`ASSETS.md`](ASSETS.md) 的素材授权确认；
- [ ] 没有把本机 `%LOCALAPPDATA%\WhaleFocus\` 的数据、个人邮箱或私有笔记纳入提交；
- [ ] 推送 `main` 与 `v1.4.1` 后，CI 与 Release 工作流均为绿色，Release 附件可下载且校验匹配。

## 6. 可选：完全用 GitHub CLI 创建并推送

如果本机已安装并登录 GitHub CLI，可在仓库根目录执行（会修改远端仓库并推送，请先确认账号与仓库名）：

```powershell
gh repo create <你的GitHub用户名>/whale-focus --public --source . --remote origin --push
git push origin v1.4.1
```

## 许可提醒

代码与项目文档采用 MIT License；角色立绘、录音与 TTS 语音并非 MIT 授权范围。不要把本仓库的 `LICENSE` 理解为已取得全部角色与音频的再分发许可，详见 [`ASSETS.md`](ASSETS.md)。
