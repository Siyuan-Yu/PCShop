# 青湾镇角色发型 · Unity 实拍

后续的店员分款、侧面轮廓、衣摆与动作调整见[青湾镇人物造型与动作复核](../town-motion-20261221/README.md)。本页保留调整前的静态样片。

[逐人对照](index.html)　[居民同机位](cast.png)　[捏脸同机位](hair.png)　[全部发型](all.png)　[换脸型与发色](looks.png)　[捏脸预览](after/mirror1.jpg)　[街景近拍](after/close.jpg)　[常用距离](after/street.jpg)

对照页引用[上一轮图册](../simple-polish-20261221/index.html)的原图，温音和街景引用[温音定稿](../simple-polish-20261221/wenyin/index.html)。点击卡片查看对照，方向键切换，点击大图打开原始 JPG。编号按捏脸界面的顺序从 01 显示，资源索引仍从 0 开始。

## 本轮调整

- 210 份居民、店员和应聘者资料共用 54 套在用头模。按分缝和脸侧轮廓重做额发，23 款专属造型保留原有服饰、眼镜、耳环、挑染和发饰。温音沿用已确认的模型。普通角色继续共用发型，另有一款备用侧马尾眼镜头模。
- 捏脸的 36 款发型保留原有选项顺序、发色与存档字段。高双马尾适配温音的头发、蝴蝶结和发尾骨骼。双麻花辫垂到肩后，单麻花辫绕到肩前，泡泡辫保留分节。短发、直发、卷发和丸子头分别处理头顶、鬓边和发尾。寸头、平顶和制服帽保留简洁的轮廓。
- 发面统一使用柔和的反光，额前和后颈收窄轮廓壳。额发在装配共享网格时加入，沿用头部骨骼和头发材质。调整仅用于三维人物，未重画通讯录立绘。

## 复拍与范围

Unity 2022.3.6f1 播放模式，D3D11。肖像使用固定机位与光源，街景将五人放在店前道路，使用游戏正午光照，隐藏界面。六张捏脸预览取自角色创建界面使用的渲染纹理。

本轮归档 672 张，包含 210 人的正面与 58°、16 人的 45°、温音四个角度、36 款发型各五张、44 张五官及组合、六张捏脸预览和两张街景。换脸换色组每款选取一种搭配，共覆盖 12 种脸型、7 种发色。仅核对静态样片，未穷举服装、脸型、发色和动作的组合。

## 资源与生成

- `tools/sculpt_npc_population.py --kind heads` 读取居民及招聘角色目录，专属造型由 `tools/sculpt_romance_npcs.py` 生成。`tools/bake_creator_hair.py` 读取已定稿的温音头模，烘焙 `PlayerHairstyles.bytes`。
- 共享额发在 `Assets/Scripts/Game/Runtime/PlayerCharacterModel.Fringe.cs`，材质在 `Assets/Resources/Characters/PlayerPainted.shader`。
- [复拍脚本](../../../../../tools/character-art-capture/simple-style/SimpleStyleCapture.cs) 临时置于 `Assets/Editor`。环境变量 `PCSHOP_CHARACTER_SHOTS` 指向输出目录，`PCSHOP_EXTRA_HEADS` 指向移除脚本内 16 个固定角色之后的其余角色 ID，每行一个，UTF-8 编码。运行 `SimpleStyleCapture.Run`，完成后移出编辑器脚本。评审图在资源目录外。
