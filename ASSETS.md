# 素材来源与授权说明 / Asset Credits

本文件说明仓库中图片、音频等非代码素材的来源与授权边界。它不构成法律意见；如计划公开托管、再分发或商业使用，请根据素材的实际来源自行确认权利。

## 授权范围

| 范围 | 内容 | 授权 |
| --- | --- | --- |
| 源代码与项目文档 | `src/`、`tests/`、`tools/`、`scripts/`、`.github/`、`*.md`、`使用说明.txt` | [MIT License](LICENSE) |
| 角色与音频素材 | `design/`、`src/WhaleFocus/Assets/` 下的图片、图标与 WAV | **不在 MIT 授权范围内**，见下表 |

MIT License 不授予任何人复制、发布或再分发下表素材的权利。素材仍归各自权利人所有；本仓库仅因项目构建和运行需要而随附这些文件。

## 角色图与图标

| 路径 | 来源 | 说明 |
| --- | --- | --- |
| `design/source.webp` | 项目原始角色立绘 | 1536 × 1536 透明 WebP；作为素材源头只读保存 |
| `src/WhaleFocus/Assets/character.png` | 由 `tools/generate_assets.py` 从 `design/source.webp` 裁剪、缩放与重采样生成 | 角色立绘的衍生图 |
| `src/WhaleFocus/Assets/app-icon.png`、`app.ico`、`tray.ico` | 由同一脚本从角色图生成 | 图标衍生文件 |

角色图的版权与再分发许可由原始权利人保留。本仓库不声明对这些图像拥有开源授权；公开或商业发布前，请确认已取得所需许可，或替换为自有/可再分发的素材后重新运行 `tools/generate_assets.py`。

## 提示音

| 路径 | 来源 | 说明 |
| --- | --- | --- |
| `design/eye.wav` | 项目提供的风铃录音素材，取前 3.000 秒并转码、淡出、归一化 | 44.1 kHz / 双声道 / 16-bit PCM |
| `design/water.wav` | 项目提供的倒水录音素材，取前 3.000 秒并转码、淡出、归一化 | 同上 |
| `design/sedentary.wav` | 项目早期版本的合成钟声，已固定为源文件 | 2.550 秒 |
| `src/WhaleFocus/Assets/sounds/combo_*.wav` | `tools/generate_assets.py` 用上述三个固定源文件确定性混合生成 | 4 个组合提醒音效 |
| `src/WhaleFocus/Assets/sounds/eye.wav`、`water.wav`、`sedentary.wav` | 由脚本从 `design/` 原样复制 | 与源文件字节一致 |

项目提供的两段录音与久坐钟声不附带可再分发许可声明。发布者应确认录音来源、使用范围与第三方权利；如无法确认，请替换为自己的音频，或在发布时移除这些素材。`tools/generate_assets.py` 不会改动 `design/` 下的源文件。

## 中文语音

| 路径 | 内容 |
| --- | --- |
| `design/voices/护眼.wav` | “看远处，眨眨眼。” |
| `design/voices/久坐.wav` | “起来走两步。” |
| `design/voices/喝水.wav` | “喝点水吧。” |
| `src/WhaleFocus/Assets/sounds/` 中同名文件 | 由 `tools/generate_voices.py` 复制到应用资源的同一文件 |

三条语音由 `tools/generate_voices.py` 调用在线 `edge-tts`，使用 Microsoft 的 `zh-CN-XiaoxiaoNeural` 神经语音以默认语速合成，之后固定为本地 WAV；程序运行时不会联网。**在线 TTS 输出的再分发与商业使用可能受 Microsoft 服务条款约束**，此处不授予任何超出服务条款的权利。公开发布或商业分发前请自行确认适用条款；如有疑问，请改用有权再分发的语音，或移除相关语音资源与播放逻辑。

脚本需要的 `edge-tts`、`soundfile`、`scipy`、`numpy`、`Pillow` 等工具仅用于可选重建，不随仓库再分发。

## 运行时与依赖

- 项目不依赖第三方 NuGet 包；界面使用 .NET 9 的 WPF 与 Windows 自带播放 API。
- 通过发布脚本生成的便携版（`鲸鱼专注.exe` 与同目录 5 个原生运行库 DLL）自包含 Microsoft .NET 运行时，其使用受 Microsoft 的运行时许可约束。
- 界面预览图 `docs/preview-*.png` 是项目软件界面的真实渲染图，用于项目展示；其中展示的角色图仍属于上述角色素材。

## 发布前检查清单

- [ ] 已确认角色立绘的来源与公开再分发许可，或已替换为自有素材；
- [ ] 已确认护眼风铃、喝水倒水与久坐钟声的公开再分发许可，或已替换为自有音频；
- [ ] 已确认 `zh-CN-XiaoxiaoNeural` 语音输出适用于目标发布方式；
- [ ] 若替换了任何素材，已重新运行 `python tools/generate_assets.py` 并检查 `git diff`；
- [ ] 没有把 `WhaleFocusData/`、`settings.json`、日志或其他个人数据加入提交。

如不能确认某项素材的权利，请先以私有仓库使用，或删除/替换对应素材后再公开仓库与 Release。
