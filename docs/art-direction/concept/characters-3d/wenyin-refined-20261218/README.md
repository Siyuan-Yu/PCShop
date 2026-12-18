# 温音 · 脸型与头发精修

[交互对照页](index.html) · [脸与头发](温音-脸与头发.png) · [全身](温音-全身对照.png) · [上一版与精修版](温音-精修前后.png) · [三视角](温音-三视角.png) · [简化概念图对照](温音-简化概念对照.png)

概念图取自[最初五人设定](../qingwan-portraits-20261218/01-cast.png)。另参考了[温音立绘](../../../../../Assets/Resources/PortraitsAnime/life_singer.png)的睫毛、泪痣、发梢、珍珠、肩褶和领口。保留[上一版模型和实拍](../wenyin-blender-20261218/index.html)。

## 拍摄条件

右侧为 Unity 2022.3.6f1 播放模式实拍，试拍工具在独立场景将网格绑定到 `life_singer` 的 18 根骨骼。对照页只对图片做等比显示与取景。两张主对照使用[原画半身](原画半身.png)和[原画站姿](原画站姿.png)，在游戏合手动作基础上按原画调整头部、肩膀、手腕和腿部。近照按发顶到下巴等高，全身按发顶到鞋底等高。

[游戏站姿](游戏站姿.png)保留游戏的合手姿势。[步态一](步态5.png)、[步态二](步态7.png)和[步态三](步态10.png)使用游戏步行动作。[街上近景](街道-拉近查看-白天.png)和[游玩距离](街道-默认距离-白天.png)使用白天街道和游戏相机角度。转台每隔 15° 拍一张，第一张为[全身](全身.png)。

## 改动与限制

- 重塑眼窝、颧弓、鼻尖、下巴和颈部。用贴合脸部的曲面片制作眉毛、眼皮、睫毛、眼白、唇线和泪痣。眼睛沿模型坐标计算褐色虹膜、瞳孔和反光。
- 重做头顶分缝、弧形刘海、贴颊短发、耳后发和交叠的长卷。每束头发保留独立的截面方向，发丝亮纹随网格一起运动。导出时计算接触阴影。
- 增加领口褶边、刺绣、肩部双层飞袖、袖口褶边、门襟和胸针镶边。
- [网格记录](网格记录.tsv)为 96,652 个顶点、190,602 个三角面、一个子网格。用于造型评审。固定表情和固定方向光照，未验证多人同屏性能、坐姿与换装。尚未替换正式角色。

## 源文件与复拍

[Blender 源文件](WenYin.blend)保存可编辑控制笼。脸、发束、衣袖和裙装在各自的集合中。Blender 实体视图只显示基础色，虹膜、发丝和刺绣由 Unity 材质绘制。已重开源文件再次导出，网格顶点位置、蒙皮数据、颜色、发丝坐标和三角面与实拍版本一致。

在项目根目录执行以下命令可导出源文件。修改造型时保留骨骼名、材质属性、集合编号及场景的精修标记。

```powershell
$bin = './work/wenyin-blender/blender-4.5.5-windows-x64/blender.exe'
$tools = './tools/character-art-capture/wenyin-blender'
$src = './docs/art-direction/concept/characters-3d/wenyin-refined-20261218/WenYin.blend'
$env:WEN_OUT = Join-Path (Get-Location).Path 'work/wenyin-blender/refined-export'
& $bin --background --factory-startup --disable-autoexec $src --python-exit-code 14 --python "$tools/export_wen.py"
```

[工具目录](../../../../../tools/character-art-capture/wenyin-blender/)中的 `refine.py` 可从头生成精修版母模，`wenyin.py` 提供通用的骨架、衣裙和建模函数。重新生成母模时另设空的输出目录，避免覆盖手工修改。导出的 `WEN2` 格式在原有数据后增加接触阴影和发丝坐标，复拍脚本同时兼容旧的 `WEN1`。

将 `WenYinStudyCapture.cs` 和 `WenYinSilk.shader` 放入项目副本的 `Assets/Editor`，设置 `PCSHOP_CHARACTER_SHOTS` 指向包含 `WenYin.meshbin` 的目录。使用编辑器参数 `-batchmode -force-d3d11 -projectPath <项目副本完整路径> -executeMethod WenYinStudyCapture.Run` 复拍，输出使用独立存档。评审结束后移除临时编辑器文件。
