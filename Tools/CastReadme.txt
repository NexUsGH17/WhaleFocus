WhaleFocus Cast · 八角色试用版

完全退出原版（包括托盘），把完整包解压到独立目录，运行 WhaleFocus.exe。不要覆盖旧目录。新旧版本共用用户存档。
左上角点击当前外观名，选择鲸鱼娘、白银龙、Claude、GLM、Kimi、千问、Gemini、Grok。固定外观不会切换聊天身份、API、记忆和密钥。点“跟随聊天服务切换”可恢复联动。首次使用默认按服务选择，默认服务为 DeepSeek。
选择只影响外观。八个模型均来自用户提供的 GLB。原始几何每人 80,000 个三角面，主色贴图 4096×4096，保留 UV（适配 Unity 翻转 V）。原始法线贴图和金属粗糙度贴图未启用。使用程序化骨架与近似权重，支持转身、上半身和手臂动作。发丝、裙摆、手指和尾巴未逐点精修，脸部没有独立表情绑定。旧配布角色的模型和纹理已从此包移除。原工程素材保留。仍有第三方场景及其他授权素材，仅限本地试用。
本包使用既有 Unity Windows 播放器、重编译的 C# 脚本及重新整理的共享资源，未进行 Unity 实机验收。

源码
Source 中的补丁和 Git bundle 相对基准 8bd2d3c，任选一种，不含冗余的角色数据。恢复工程时还要将 WhaleFocus_Data/StreamingAssets/Cast 里的 8 个 .bytes 复制到 UnityApp/Assets/StreamingAssets/Cast。BuildApp 会检查它们。原始 GLB 不需要随程序分发。
RC8 新增手部校准。先将 BakeCast 的原始输出放入单独目录，运行 python Tools/FitHands.py 原始目录 新目录（需要 NumPy），再将新目录中的八个 .bytes 同步至项目及播放器的 StreamingAssets/Cast。不要重复处理已校准的文件。
Tools/BakeCast.cs 为 .NET 8 单文件转换器，参数为 GLB 输入目录、Cast 输出目录。Tools/PackCast.py 针对原 Turn 包的 Unity 6000.6.10f1 特定结构，参数为 Turn 完整包、GLB 目录、目标完整包。要求目标目录已备好同名 .bundle、.patch 和已编译脚本。不同 Unity 版本应通过编辑器重新出包。