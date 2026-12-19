# WhaleFocus 0.9.6

WhaleFocus 是一款 Windows 桌面 3D 番茄钟。八个角色可以陪你专注、听歌，也能在休息时聊两句。计时、待办和本地陪伴离线可用。接入大模型后，你还可以让角色帮忙读代码、查找文件，任务进度会显示在她面前的屏幕上。

**[下载 Windows x64 版（ZIP，约 237 MiB）](https://github.com/NexUsGH17/WhaleFocus/releases/download/v0.9.6/WhaleFocus-0.9.6-Windows-x64.zip)**　[版本说明与校验文件](https://github.com/NexUsGH17/WhaleFocus/releases/tag/v0.9.6)

请先从系统托盘退出旧版，将 ZIP 完整解压到新文件夹，双击 `WhaleFocus.exe`。无需安装 Unity。在线聊天和项目助手的模型调用需自备 API Key。

![WhaleFocus 0.9.6 实机画面，深海鲸游挂画、桌面音响和窗边的唱片柜](docs/images/room-0.9.6.jpg)

## 0.9.6 更新

- **房间布置**　打开「换装 → 房间布置」，可以换上深海鲸游挂画、月相挂饰和挂钟，调整窗帘、风铃与窗边绿植。桌面设备与房间布置可以一起保存。
- **桌面收纳**　默认使用「精简」布局。「阅读」会摆上书、笔筒和便签，「完整」会恢复全部配件。便签能显示第一条未完成的待办，分享屏幕前可以单独收起。
- **休息角**　懒人沙发、毯子和猫窝挪到了画面边缘。完成一个番茄后，猫咪会伸懒腰。点击「近看猫咪」可以看全。
- **7.1 音响**　桌面放了三只前置音箱，四只环绕音箱分布在座位两侧和后方，低音炮在桌下。可选石墨黑、暖白或收起。音响只改变房间里的模型和动画，电脑的音频输出保持原样。
- **唱片柜与音乐联动**　环境音或桌面音乐会带动唱片和振膜。想让它们在收起播放器后继续动，可在「唱片柜」打开「后台音乐联动」。它默认关闭，开启后会读取播放状态和系统输出音量峰值，不使用麦克风。
- **角色装饰与照片**　八套专属摆件默认随角色切换，也可以固定喜欢的一套。桌面拍立得和柜上相框可以共用一张本地照片，保存搭配时仅在本机保留缩略图。

试用后遇到问题，或想说说哪一步不顺手，可以[在这里留言](https://github.com/NexUsGH17/WhaleFocus/issues/new)。请先遮住截图中的密钥、对话和私人文件名。

## 0.9.5 更新

- 新增「换装」。点顶部「音乐」旁的「换装」，可在全景和四个设备近景中试搭。新设备可单独选黑色或白色，灯效有关闭、冰蓝、暖橙和渐变四档。桌面可以换成原始木、电竞白或电竞黑。点「保存搭配」后，下次打开仍会保留。
- 将双显示器换成一块曲面屏，默认使用 49 英寸 G9。另有 57 英寸 Neo G9、30 英寸 21∶9 宽屏和 27 英寸 G7。Codex 画面和任务进度随屏幕比例调整。台灯改成夹在桌子右后沿，移除了屏幕下方的圆形灯座。
- 新增无线 MX 10.1、MX 8.3 和有线 MX 9.0、MX 6.0 键盘，毒蝰 V3 Pro、罗技 G PRO X Superlight 2 鼠标，以及 ROG、拜亚动力、索尼风格的头戴耳机。保留原装键鼠和耳机，点耳机仍可打开音乐面板。
- Agent 可以在桌边工作。角色会转向键盘，屏幕显示进度，完成后回头简短汇报。点「查看结果」可读全文。默认只读，改写前会请你查看改动，确认后才会写入。
- 切换角色时，界面主题和陪伴卡名称同步更新，聊天服务、密钥和对话保持不变。选择「跟随聊天服务切换」可恢复联动。
- 调整角色坐姿、椅子位置、头发高光和房间光照。使用矮轴键盘时，手腕和指尖会随键帽高度调整。
- Windows 短暂占用存档时，程序会自动重试保存。持续失败时保留原存档并提示。

## 0.9.4 更新

- 调整八位角色的发丝纹理和反光，修补肥鱼、千问头发上的白块。转头时，两侧发束会摆动，停下后逐渐回落。
- 调整八位角色的颈部、衣领和肩部，减少转头时胸口和肩膀跟着扭动的情况。微调说话时的嘴形和下巴动作。
- 重做肥鱼的肩线。打字或伸手握鼠标时，袖子随手肘伸缩，肩头保持圆润。

## 0.9.3 更新

- 在「设置」里选择陪伴角色、对话模型、思考强度和称呼。每个服务单独保存密钥，切换角色编辑多组设置后可以一次保存。
- 在「Agent」里单独选择项目助手使用的模型和思考强度，改动自动保存。项目助手和聊天共用当前服务的密钥。可选档位随型号变化。
- 更新 Kimi 和 Grok 的三维模型，调整八位角色的发丝、表情、手势和衣褶，修正 Claude 转头时的领口变形。要让外观跟随当前服务，请点左上角的角色名，选择「跟随聊天服务切换」。

在线功能需要自行填写密钥。Windows 使用当前用户账户加密保存密钥。请勿上传密钥文件、个人存档或聊天记录。中国内地千问 Token Plan 仅用于手动发起的交互式项目任务，普通聊天请使用百炼按量密钥。详见[使用说明](docs/BETA-README.txt)和[阿里云的套餐说明](https://help.aliyun.com/zh/model-studio/token-plan-permissions-and-usage)。

## 桌面音乐

在支持 Windows 系统媒体控件（SMTC）的客户端里开始播放，再点左上角「音乐」或桌上的耳机。点播放器左下角可以切换音源。切歌、跳转和曲目信息由客户端提供，部分版本需要先在播放器设置中启用系统媒体控件。

按 F3 隐藏或恢复界面。隐藏时仍可以点耳机，按 Esc 收起播放器。收起面板后音乐会继续播放，WhaleFocus 停止读取曲目信息。若开启「后台音乐联动」，仍会读取播放状态和系统输出音量峰值。

## 打开工程

1. 在 Unity Hub 安装 Unity **6000.6.10f1** 和 Windows 构建支持。
2. 打开仓库中的 `UnityApp` 目录，等待依赖与资源导入完成。
3. 需要还原完整房间时，将已有的 3D Everything **Modern Office** 资源包导入到 `UnityApp/Assets/Modern Office/`。请保留原包的目录和 GUID。此资源包由项目的 `.gitignore` 排除，房间里部分道具和打包所用的版权说明依赖它。
4. 打开 `Assets/Scenes/WhaleFocus.unity`，点击 Play。程序在运行时搭建房间。

## 测试和构建

在仓库根目录用 PowerShell 运行以下命令。测试使用 Unity 附带的 .NET SDK，默认路径为 Unity Hub 的标准安装目录。

```powershell
.\Tools\CheckRelease.ps1
```

关闭同一项目的 Unity 编辑器后，可以从命令行构建 Windows x64 版本。

```powershell
$editor = "C:\Program Files\Unity\Hub\Editor\6000.6.10f1\Editor\Unity.exe"
$project = (Resolve-Path .\UnityApp).Path
& $editor -batchmode -quit -projectPath $project -executeMethod BuildPlayer.Run -logFile "$PWD\unity-build.log" | Out-Null
if ($LASTEXITCODE -ne 0) { throw "请检查 unity-build.log" }
.\Tools\BuildVoice.ps1
.\Tools\BuildMusic.ps1
```

在 Windows 交互式桌面上，可运行 `.\Tools\BuildMusic.ps1 -Check` 检查媒体控制。测试会短暂创建一个静音媒体会话。

输出文件为 `Build/WhaleFocus.exe`。需要生成配布包时，请先检查 `Tools/PackageBeta.ps1` 所列依赖。打包脚本会读取 Modern Office 自带的 Readme.txt。

## 源码目录

| 路径 | 内容 |
| --- | --- |
| `UnityApp/Assets/Scripts` | 计时、待办、界面、房间、天气与角色动作 |
| `UnityApp/Assets/Scripts/Ai` | 本地陪伴、在线模型和项目助手 |
| `UnityApp/Assets/StreamingAssets/Cast` | 八个角色的运行时数据 |
| `UnityApp/Assets/Editor` | Unity 场景生成、构建与编辑器测试 |
| `Tools` | 检查脚本、语音与音乐辅助、模型处理和打包工具 |
| `Prototype` | 早期网页原型 |

这是当前版本的源码快照。原始美术工程、旧版角色文件、个人设置、历史开发日志和视频配音工具均未收录。部分早期美术处理脚本依赖本地原始文件和路径。在线模型密钥应在程序中自行配置，请勿提交到仓库。

## 源码许可

WhaleFocus 自有源码采用 [MIT 许可证](LICENSE)，允许修改、再分发和商用。复制或分发源码、编译后的程序或其中的实质性部分时，请随附完整的 MIT 许可证，保留其中的版权声明和许可声明。无需公开你的改动。

在项目说明或「关于」中致谢时，可以使用以下署名。

> WhaleFocus — SoARCu9‘U7_N'A · Ucore 优可工作室 · WhaleFocus contributors

展示位置由你选择。上述示例不增加 MIT 条款，也不能代替许可证原文。

MIT 仅适用于本项目自有代码。模型、贴图、场景等素材及第三方组件另有许可，复用前请查阅 [素材使用说明](LICENSE-ASSETS.md) 和 [项目署名](CREDITS.md)。

## 署名与使用说明

**Ucore 优可工作室**　·　制作人 SoARCu9‘U7_N'A

AI 协作由 Astra（Codex）、肥鱼（DeepSeek）和小克（Claude）完成。特别感谢海宝、牛森、山羊。

- [使用说明](docs/BETA-README.txt) 和 [随包署名](docs/BETA-CREDITS.txt)
- [项目署名](CREDITS.md) 和 [素材来源](docs/ASSET-SOURCES.md)
- [代码许可](LICENSE) 和 [素材使用说明](LICENSE-ASSETS.md)

本项目为非官方、非商业同人作品。第三方组件、角色设计和美术素材各自保留原有的署名与许可条件。
