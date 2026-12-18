# 全员头模试作工具

[查看实拍](../../../docs/art-direction/concept/characters-3d/cast-eyes-20261218/index.html)

依赖 Blender 4.5.5、带 NumPy 和 SciPy 的 Python、Unity 2022.3.6f1 及相邻的 wenyin-blender 目录。造型表按角色 ID 关联模型，年龄参考和配色只用于试作。造型表里的玩家项是捏脸示例。

## 重现流程

1. 准备独立的工作目录和新输出目录。环境变量 WEN_OUT 和 PCSHOP_CHARACTER_SHOTS 指向同一工作目录。CAST_MODELS 和 CAST_PHOTOS 分别指向新输出目录下的 models 和 shots 两个子目录。使用绝对路径。
2. Blender 后台打开 docs/art-direction/concept/characters-3d/wenyin-eyes-20261218/WenYin.blend 并执行 prepare.py，得到模板与部件索引。
3. Python 运行 cast.py，生成 WEN2 网格、部件记录和 shots.txt。可在命令行尾部附加要预览的角色 ID，仅生成所选角色。造型由角色 ID 固定随机种子。
4. Blender 使用空场景在后台执行 library.py，为 shots.txt 中的每个 ID 写出独立文件。Blender 和 Unity 读取同一份中间网格，Unity 另用温音的材质和骨架。
5. 临时将 CastEyesCapture.cs 和相邻目录的 WenYinSilk.shader 复制到项目 Assets/Editor 下的空闲同名位置。使用 Unity 的 -batchmode -force-d3d11 -projectPath 项目根目录 -executeMethod CastEyesCapture.Run 入口。保留图形设备，由脚本进入播放模式并在完成后自行退出。完成后移除本次临时复制的两个文件及对应的新 meta 文件。
6. 整批出完后用 Blender 后台执行 check_library.py，再用 Python 运行 review.py。两者会核对模型、眼球拓扑、实拍清单及角色目录。使用浏览器打开生成的 index.html。给地址附加 ?proof 可在 1204 × 1128、设备像素比 1 的窗口查看四人对照版式。

本流程以参数化源文件和温音母版为输入，重复生成会覆盖输出目录中同名的造型文件。手工修改过的 Blender 文件应另存。
