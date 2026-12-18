# 温音的 Blender 造型试作

[打开造型对照页](index.html) · [下载可编辑模型](WenYin.blend) · [查看制作工具](../../../../../tools/character-art-capture/wenyin-blender/)

本轮只做温音。对照页把[简化概念图](../qingwan-cel-20261218/01-概念.png)、[上一版 Unity 试拍](../qingwan-cel-20261218/02-全身.png)和新模型按头顶到鞋底等高排列。拖动右栏或单人图即可切换 24 个角度。每格相隔 15°，第一个角度用[全身照](全身.png)，另有[正面](正面.png)、[侧面](侧面.png)、[近照](近照.png)和[背面](背面.png)。

## 造型和游戏表现

- 在 Blender 4.5.5 LTS 中重做头颈、眼型、鼻口、双马尾、发结、衬衣、胸针、裙褶、手指和鞋袜。源文件内的 01 到 05 集合可以分别编辑。00 存放共用骨架，90 存放原模型供比较，默认隐藏。
- Unity 2022.3.6f1 编辑器在播放模式下创建游戏角色 `life_singer`，试拍网格沿用角色的 18 根骨骼，合并为一个蒙皮网格。87 个制作部件导出后共 39,793 个顶点、77,682 个三角面，详见[网格记录](网格记录.tsv)。正式游戏仍使用原角色。
- [迈步](步态5.png)、[跨步](步态7.png)、[收步](步态10.png)来自游戏步行动作的三个采样时刻。可用[拉近街景](街道-拉近查看-白天.png)和[游玩距离](街道-默认距离-白天.png)检查双马尾和上衣在小镇里的辨识度。
- 当前表情固定，角色使用固定方向的分层明暗。侧面下颌和马尾轮廓还有些硬。尚未接入眨眼或换装，也未验证坐姿、夜间光照和多人同屏性能。

## 继续修改与复拍

在项目根目录执行以下 PowerShell 命令，可以从手工修改过的源文件导出。可编辑副本应保留原骨骼名、顶点组、材质自定义属性和集合编号。

```powershell
$bin = './work/wenyin-blender/blender-4.5.5-windows-x64/blender.exe'
$src = './docs/art-direction/concept/characters-3d/wenyin-blender-20261218/WenYin.blend'
$tools = './tools/character-art-capture/wenyin-blender'
$env:WEN_OUT = Join-Path (Get-Location).Path 'work/wenyin-blender/from-source'
& $bin --background --factory-startup --disable-autoexec $src --python-exit-code 14 --python "$tools/export_wen.py"
```

`export_wen.py` 生成 `WenYin.meshbin`。已从归档的模型重新导出并核对顶点位置、权重、颜色及三角面。零件顺序可能变化，法线分量存在约 0.00000012 的浮点误差。另一个脚本 `wenyin.py` 从头生成初始造型，会写入新的同名模型，运行时应指定独立的输出目录。

复拍时把工具目录的 `WenYinStudyCapture.cs` 和 `WenYinStudy.shader` 放入项目副本的 `Assets/Editor`。将环境变量 `PCSHOP_CHARACTER_SHOTS` 设为包含 `WenYin.meshbin` 的目录，在同一目录下创建 UTF-8 文本 `角色列表.txt`，内容为一行 `life_singer`。使用 Unity 编辑器参数 `-batchmode -force-d3d11 -projectPath <项目副本完整路径> -executeMethod WenYinStudyCapture.Run`。编辑器进入播放模式后拍摄，完成后自行退出。输出使用独立临时存档，图片先写入工作目录，保留选中的实拍用于评审。
