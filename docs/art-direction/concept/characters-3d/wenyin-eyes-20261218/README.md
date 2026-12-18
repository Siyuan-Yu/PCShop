# 温音 · 独立眼球与眼睑

[交互对照页](index.html) · [四个角度的眼部特写](温音-眼部对比.png) · [正脸](温音-正脸对比.png) · [平视转头](温音-平视对比.png) · [歪头姿势](温音-两角度对比.png) · [新三视角](温音-三视角.png) · [日常站姿](温音-日常站姿.png) · [Blender 文件](WenYin.blend)

## 造型

[上版](../wenyin-profile-20261218/index.html)的眼白与虹膜沿面部曲面投射。这一版将左右眼球分别建成封闭椭球，虹膜是各自眼球下的独立弧面。每只眼球的原点在球心，虹膜颜色、瞳孔和高光由 Unity 试拍材质读取虹膜局部坐标绘制。Blender 默认视窗显示材质底色。

上下眼睑在眼球前方分别建模，内侧包住眼球，外缘埋入眼眶。睫毛沿眼皮重新贴合，保留原来的正面轮廓。眼皮和脸部接缝处沿用连续皮肤的环境遮蔽和法线过渡。鼻梁、嘴唇、头发、耳饰与服饰未重塑。

## 拍摄与核对

- 左列沿用上一版 Unity 播放模式实拍，右列是本次相同取景与光照下的实拍。平视组包括 −45°、0°、30°、45°、60°、75°、90°，另存上版歪头姿势。
- 两版导出网格的左右虹膜水平中心和宽度一致，脸宽均为 157.690，下巴最低点均为 348.533。上、下眼睑会在转头时遮住一部分眼球，正脸的睫毛、眼角和眼白露出量略有变化。
- Blender 源文件中眼球、虹膜和上下眼睑可分别选择。Unity 试拍保留原 18 根骨骼，导出为一个蒙皮网格，未添加眨眼、眼球跟随和注视逻辑。本版为造型评审，未替换游戏中的正式角色。

## 重建

用 Blender 4.5 运行 [refine.py](../../../../../tools/character-art-capture/wenyin-blender/refine.py)，指定独立的 `WEN_OUT` 目录，脚本参数为 `-- --portrait --long-face --light-hair --profile --eyes`。去掉 `--eyes` 可生成上一版。眼部建模见 [portrait_eyes.py](../../../../../tools/character-art-capture/wenyin-blender/portrait_eyes.py)。重新导出请使用更新后的 `export_wen.py`、`WenYinSilk.shader` 和 `WenYinStudyCapture.cs`，其余步骤见[复拍说明](../wenyin-face-20261218/README.md)。
