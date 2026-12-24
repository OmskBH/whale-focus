# WhaleFocus v1.4.1 验证记录

本文件根据 v1.4.1 交付时的原始验证记录整理为公开版本，去除了本机路径与第二人称描述，保留技术结论与哈希。发布日期：2026-12-24。

## 环境

- Windows x64
- .NET SDK 9.0.304
- 原始交付为自包含单文件发布；最终本地修复版为自包含便携版（`win-x64`，`鲸鱼专注.exe` 与 5 个原生运行库 DLL 同目录）
- 自动化环境无可用扬声器，因此对格式、时长、顺序、音量与 API 调用做了客观检查；主观听感需由使用者试听确认。

## 本次发布整理重跑

2026-12-24 在源码提升为仓库根目录后重新运行：

```powershell
dotnet run --project tests/WhaleFocus.Tests/WhaleFocus.Tests.csproj -c Release
```

结果：**10 / 10 项通过**。

以下先记录修复后的重建版复验，再保留原始交付时的历史验证记录。

## 修复后重建验证（2026-12-24）

- **图标修复**：`tools/generate_assets.py` 改为生成标准 BMP 条目的 ICO（`bitmap_format="bmp"`），同时重建 `app.ico` 与 `tray.ico`。用 `System.Drawing.Icon` 重新解码两个 ICO，选取的 32 × 32 图像均为正确的角色头像（修复前为乱码像素）；通过 shell 图像列表从修复后的 EXE 提取 16 / 32 / 48 / 256 像素图标也均为正确头像，`Icon.ExtractAssociatedIcon` 同样正常。
- **最小化修复**：测试验证点击最小化按钮后 `IsVisible == true`、`WindowState == Minimized`、`ShowInTaskbar == true`，且 `_tray` 已成功创建；`ShowFromTray()` 可将窗口恢复为 `Normal`。显式 `HideToTray()` 仍可隐藏窗口并由 `ShowFromTray()` 召回；若 `_tray` 创建失败则隐藏操作回退为最小化到任务栏。按钮工具提示与无障碍名称同步改为“最小化到任务栏”。
- **真实按钮调用复核**：通过 Windows UI Automation 对修复版窗口的 `MinimizeButton` 执行 `Invoke` 后，进程仍存活且响应、窗口进入 `IsIconic == true` 且可见、任务栏中“鲸鱼专注”按钮仍可见；随后可恢复窗口。此检查与只调用内部 Click 的冒烟测试互补。
- **启动方式修复**：单文件试验版把 WPF 原生运行库嵌入 EXE，并在启动时解包到 `%TEMP%\.net\鲸鱼专注\...`；在受限环境/临时目录异常时出现 `Failure processing application bundle / Failed to create directory`。最终改为自包含便携包：`鲸鱼专注.exe` 与 `D3DCompiler_47_cor3.dll`、`PenImc_cor3.dll`、`PresentationNative_cor3.dll`、`vcruntime140_cor3.dll`、`wpfgfx_cor3.dll` 同目录，不再需要运行时解包。未设置任何测试环境变量时直接启动根目录 EXE，进程 3 秒后仍响应、窗口标题为“鲸鱼专注”。
- **自动测试**：在隔离的 `WHALEFOCUS_DATA_DIR`、独立 `WHALEFOCUS_TEST_INSTANCE` 与独立日志下，对最终 `win-x64` 自包含便携版运行 `--autotest`，得到 **82 / 82 PASS，RESULT: PASS**。事件序列包含 `loaded` → `minimized` → `shown` → `hidden` → `shown`，没有 `tray-setup-failed`。
- **最终正常启动 + 真实按钮复核**：以普通环境启动根目录最终版后，用 UI Automation 实际调用 `MinimizeButton`（此时按钮名称与帮助文本均为“最小化到任务栏”）；进程保持存活且响应，窗口 `IsIconic == true`、`IsWindowVisible == true`，任务栏按钮“鲸鱼专注 · 悬浮提醒 - 1 个运行窗口”存在且 `IsOffscreen == false`。随后恢复窗口，`IsIconic == false`，进程仍响应。
- **构建产物（2026-12-24 最终版）**：
  - `鲸鱼专注.exe`：70,784,195 字节，ProductVersion 1.4.1，FileVersion 1.4.1.0，SHA-256 `97F66BEF88FEE0F3AE796BF6424ED379447DDB6DCBE4883D6313F26115F8C66D`；运行时需与下方 5 个 DLL 同目录；
  - 同目录原生运行库：`D3DCompiler_47_cor3.dll`（4,916,840 字节）、`PenImc_cor3.dll`（157,968）、`PresentationNative_cor3.dll`（1,236,256）、`vcruntime140_cor3.dll`（120,400）、`wpfgfx_cor3.dll`（1,959,184）；
  - `鲸鱼专注-v1.4.1-win-x64.zip`：70,093,371 字节，SHA-256 `54207ACCDBE5AD20653647ADD3D6A8ED29458AD7B491A7EC2B0DD8FA1F42CB22`，`SHA256SUMS.txt` 记录该 ZIP 哈希。
- **打包内容**：ZIP 含 `鲸鱼专注.exe`、上述 5 个 DLL、`使用说明.txt`、`预览图.png`、`提醒效果预览.png`、`设置界面预览.png`。GitHub Release 只发布完整 ZIP 与 `SHA256SUMS.txt`，不单独发布裸 EXE，避免缺少同目录运行库。

> 上述为修复本次报告问题后的新构建；它替代了发布前本地重建的旧版产物。GitHub Actions 仍会在推送标签时由同一源码重新构建，并以 Release 中的 `SHA256SUMS.txt` 为准。

## 核心逻辑测试：10 / 10

`tests/WhaleFocus.Tests/Program.cs` 使用无第三方框架的控制台测试，覆盖：

1. 初始状态使用 20 / 40 / 50 分钟并处于待机；
2. 开始后 20 分钟触发护眼提醒；
3. 提醒后暂停 60 秒，期间三个倒计时与“已专注”不推进，结束后自动继续；
4. 第 40 分钟护眼与久坐同时到期，合并为一次组合提醒；第 50 分钟触发喝水；
5. 手动暂停期间冻结，继续后从暂停处接续；
6. 每 250 ms 推进一次、共 4800 次，恰好触发一次护眼提醒，无累计漂移；
7. 大时间增量按“提醒 → 休息 → 继续”完整消耗；
8. 重置清空倒计时、已专注、休息余额与提醒高亮；
9. 下一次提醒选择按最早到期项目；
10. 非法配置（0 分钟间隔、0 秒休息）被拒绝。

## 原始交付记录：真实 WPF 窗口冒烟测试 79 / 79

`鲸鱼专注.exe --autotest <输出目录>` 在演示时间（12 / 24 / 36 秒，休息 6 秒）下驱动真实窗口、`DispatcherTimer` 与按钮事件。原始交付的 v1.4.1 源码构建版与 `dotnet publish` 后的单文件 EXE 均有通过记录。

覆盖要点：

- 启动与提醒气泡出现时不抢占当前焦点；
- 窗口 404 × 380、卡片 368 × 344 的紧凑逻辑尺寸；
- 图钉、喇叭、设置齿轮、最小化、关闭、主按钮、重置七个按钮中心的最上层命中测试都落在按钮自身；
- 七个按钮及其子元素不会触发整窗拖动；角色与提醒行仍可拖动；
- 点击开始、暂停、继续、重置后的计时状态与自动提醒；
- 休息状态下的气泡、文案、按钮禁用、对应行高亮与倒计时；
- 休息期间“已专注”不增加；休息结束后自动继续并收起旧气泡；
- 静音 / 恢复、置顶 / 取消置顶、隐藏到托盘与召回；
- 系统托盘图标、右键菜单与十段音频释放到 `sounds-v5`；
- 三条语音按“护眼 / 久坐 / 喝水”映射，播放顺序为“提示音在前、对应语音在后”，多语音间隔 160 ms；
- 七种提醒集合（3 个单项 + 4 个组合）到 WAV 的映射；
- 设置面板打开、取消、非法输入拒绝、保存后重建与持久化；
- 输入框、滑块、复选框不会触发拖动；35% 音量试听生成 `bundle-1-35.wav` 并成功播放；
- 只改静音不重置计划；右上角喇叭与设置复选框同步；
- 事件日志确认 `PlaySoundW` 返回成功并开始异步播放，自动提醒 `audio=True`。

原始测试事件序列摘要：

```text
reminder EyeCare audio=True volume=80 bundle=bundle-1-80.wav sequence=eye.wav>护眼.wav
audition EyeCare volume=35 started=True sequence=eye.wav>护眼.wav
schedule-updated eye=1 sedentary=2 hydration=3 rest=1
settings-saved
rest-ended
```

## 原始交付版复验（历史）

原始交付（修复前）的 `鲸鱼专注.exe` 为 v1.4.1.0、75,937,666 字节，SHA-256：

```text
35BC7413165F16A8495DA2BA5640173AC8BF6CDAD4E29EB6F2DD5D6D187F1175
```

该 EXE 基于同一套测试通过 79 / 79 项，结果为 `RESULT: PASS`。从 EXE 资源提取的十段 WAV 释放到 `sounds-v5`，三条语音 SHA-256 与 `design/voices/` 源文件一致。

> 仓库不提交这个本机二进制；GitHub Release 由源码重新构建，因此不同构建的哈希可能不相同。发布时以下载得到的 `SHA256SUMS.txt` 为准。

## 音频校验

以下 10 段 WAV 均为 44.1 kHz / 双声道 / 16-bit PCM，文件无削波，起止处有淡入淡出。

| 文件 | 时长 | 峰值 | RMS | 说明 |
| --- | --- | --- | --- | --- |
| `eye.wav` | 3.000 s | -1.00 dBFS | -28.17 dBFS | 护眼风铃，取素材前 3 秒 |
| `sedentary.wav` | 2.550 s | -3.10 dBFS | -18.92 dBFS | 久坐钟声，未改动 |
| `water.wav` | 3.000 s | -1.00 dBFS | -22.16 dBFS | 喝水倒水，取素材前 3 秒 |
| `combo_eye_sedentary.wav` | 3.000 s | -2.85 dBFS | -20.79 dBFS | 护眼 + 久坐 |
| `combo_eye_water.wav` | 3.320 s | -2.85 dBFS | -24.12 dBFS | 护眼 + 喝水 |
| `combo_sedentary_water.wav` | 3.280 s | -2.85 dBFS | -19.33 dBFS | 久坐 + 喝水 |
| `combo_all.wav` | 3.500 s | -2.85 dBFS | -20.51 dBFS | 三项全部 |
| `护眼.wav` | 3.000 s | -1.00 dBFS | -18.33 dBFS | “看远处，眨眨眼。”自然语速 |
| `久坐.wav` | 3.000 s | -1.00 dBFS | -19.09 dBFS | “起来走两步。”自然语速 |
| `喝水.wav` | 3.000 s | -1.00 dBFS | -20.60 dBFS | “喝点水吧。”自然语速 |

补充记录：

- 三条语音均为 132,300 帧 / 529,244 字节；v1.4.1 语速改为 `+0%` 后，有效发声区间约缩短为 0.186–1.840 秒（护眼）、0.175–1.129 秒（久坐）、0.215–1.037 秒（喝水），尾部留白更长。
- 护眼单条播放包 6.120 秒（269,892 帧 / 1,079,612 字节，80% 音量）；前 3.000 秒为 `eye.wav`，3.000–3.120 秒为静音间隔，3.120–6.120 秒为 `护眼.wav`。
- 组合音效由 `tools/generate_assets.py` 确定性混合；原始记录中重跑脚本前后 10 段音频与组合资源哈希一致。
- 喝水源素材原始电平较低，处理后提升约 +15 dB 到峰值 -1.00 dBFS；护眼底料前 3 秒峰值超过 0 dBFS，归一化时降低约 -1.07 dB 以避免削波。

## 已知未覆盖项

- 本机自动化环境没有扬声器，未完成人耳主观听感测试；
- 未执行商业代码签名，未在真实 Android/其他平台验证（本项目只支持 Windows）；
- 在线 TTS 的条款与素材再分发许可需由发布者确认，详见 `ASSETS.md`；
- 本次 GitHub 发布整理没有实际推送远程仓库，GitHub Actions 待首次推送标签时运行。
