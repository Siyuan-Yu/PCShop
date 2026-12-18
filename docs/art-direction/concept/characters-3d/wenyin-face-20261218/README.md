# 温音 · 脸型、眉眼和发顶

[交互对照页](index.html) · [正脸](温音-正脸对比.png) · [侧身](温音-侧身对比.png) · [日常站姿](温音-日常站姿.png) · [三个角度](温音-三视角.png) · [概念图与实拍](温音-脸与头发.png) · [全身](温音-全身对照.png)

## 观察造型

左右两版的正脸、侧身和日常站姿，分别使用相同的 Unity 镜头、姿势和画面裁切。正脸原图高 1360 像素，中央发顶从第 408 行降到第 497 行，眼睛高度基本不变。以瞳孔下沿为参照，发顶到眼部的距离从约 409 像素减至 317 像素，缩短约 22%。这组数字只描述正面投影。

- 头骨上半部和发根一起降低，收薄刘海靠近额头的部分，把部分发梢向两边拨开，眉毛上方多留出一点空间。双马尾保留长度，稍微收窄并下移发结。
- 从颧弓到下巴逐段调整脸型，改变唇峰、下唇和下巴的侧面起伏。把眼睑改得更舒展，降低上挑的眼尾，重新做了睫毛、瞳孔、眼下亮边和轻微不对称的笑弧。
- [上一版](../wenyin-refined-20261218/index.html)和[最初的五人设定](../qingwan-portraits-20261218/01-cast.png)单独保留。[日常站姿](游戏站姿.png)用游戏的合手动作。[原画半身](原画半身.png)和[原画站姿](原画站姿.png)在 Unity 中对照概念图摆姿。转台每格 15°，第一帧为[全身照](全身.png)。

## 文件与复拍

[可编辑母版](WenYin.blend)沿用 18 根骨骼。Unity 2022.3.6f1 编辑器在播放模式下读取导出的网格，并绑定到温音 `life_singer` 的骨架上。模型有 99,482 个顶点、194,910 个三角面和一个子网格，见[网格记录](网格记录.tsv)。从保存的文件重新导出后，顶点位置、颜色、权重、发丝坐标与三角面均与本轮实拍版一致。

在项目根目录执行以下命令，可从 Blender 源文件单独导出网格。

```powershell
$bin = './work/wenyin-blender/blender-4.5.5-windows-x64/blender.exe'
$tools = './tools/character-art-capture/wenyin-blender'
$src = './docs/art-direction/concept/characters-3d/wenyin-face-20261218/WenYin.blend'
$env:WEN_OUT = Join-Path (Get-Location).Path 'work/wenyin-blender/face-export'
& $bin --background --factory-startup --disable-autoexec $src --python-exit-code 14 --python "$tools/export_wen.py"
```

[工具目录](../../../../../tools/character-art-capture/wenyin-blender/)中，`portrait_face.py` 定义脸部控制环、五官与发型调整。使用 Blender 参数 `--python refine.py -- --portrait` 可从头生成本轮母版，运行时另设空的输出目录，避免覆盖手改内容。省略 `--portrait` 则生成上一版。导出器和着色器保留上一版的材质编号。眼部细节、头发和刺绣的最终效果以 Unity 材质为准。

复拍流程见[上一版说明](../wenyin-refined-20261218/README.md)。仍为固定表情、固定方向光的造型评审模型。未替换正式角色，未验证多人同屏性能与换装。
