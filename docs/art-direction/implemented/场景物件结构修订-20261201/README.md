# 全身镜与场景物件模型修订

2026 年 12 月 1 日，主项目 main。

## 全身镜

[021 号原定稿](../../concept/全物件逐项概念图-20261129/单件图/021-全身镜.jpg) 中，镜板由两侧转轴承托，底部横脚之间留空。旧网格把镜面边缘、转轴和脚架糊在了一起。这次按部件重新建模，镜框做连续圆角和内侧压边，镜板微倾，背面封木板。两侧各用一对斜撑落在横脚上。镜面沿用定稿的浅色倒影纹样，单独设置表面光泽。

装修模式加载的资源为 `Assets/Resources/SceneProps/fitting_mirror.pcmodel`。模型沿用原资源标识与摆放尺寸，宽 0.70 米、高 1.79 米、深 0.25 米。下图将新旧模型按这一尺寸从相同角度绘制。图中光照来自离线预览，尚未在 Unity 装修界面复拍。

![从左到右为概念定稿、原模型正面、修订模型正面与背面](全身镜定稿与模型对照.jpg)

## 检查范围

沿用[物件图册](../全物件建模实机-20261130/README.md)的 195 个编号。173 件有独立模型，每件都读取了当前资源的几何与纹理，查看正背面。另外 20 件使用历史实拍对照，001 和 012 为已移除的旧家具。货架陈列和三档宠物代养区的场景效果以[二稿](../../concept/货架陈列与宠物代养区二稿-20261130)为准。

分册每格的第一张是逐项图册参考，后两张是当前模型正背面。有「历史实拍」字样的使用归档画面。各格为独立取景，不能据此比较不同物件的绝对尺寸。

- [001 至 040](物件检查-1.jpg)
- [041 至 080](物件检查-2.jpg)
- [081 至 120](物件检查-3.jpg)
- [121 至 160](物件检查-4.jpg)
- [161 至 195](物件检查-5.jpg)

## 已修改的资源

31 件重建了几何结构，包括镜框支架、饮水机的水桶和出水口、木箱板条、带盖礼盒，以及表盘、旋钮和机壳。其余 33 件保留原有贴图，局部平整凹凸、重算法线；其中 18 种鱼还调整了陈列朝向。下表列出全部修改。

| 编号 | 物件 | 资源标识 | 处理方式 |
| --- | --- | --- | --- |
| 021 | 全身镜 | `fitting_mirror` | 按部件重建 |
| 026 | 纸箱和塑料盆 | `junk` | 按部件重建 |
| 035 | 小地毯 | `rug` | 按部件重建 |
| 039 | 墙上海报 | `poster` | 按部件重建 |
| 041 | 门店绿植 | `shop_plant` | 按部件重建 |
| 043 | 饮水机 | `shop_dispenser` | 按部件重建 |
| 056 | 两瓶好酒 | `wine` | 按部件重建 |
| 057 | 两瓶白酒 | `baijiu` | 按部件重建 |
| 058 | 一箱饮料 | `drink` | 按部件重建 |
| 060 | 可乐（瓶） | `soda` | 按部件重建 |
| 061 | 一箱水果 | `fruit` | 按部件重建 |
| 062 | 家常臻选礼盒 | `visit_hamper` | 按部件重建 |
| 063 | 玫瑰花束 | `flower_rose` | 表面与法线 |
| 065 | 向日葵花束 | `flower_sun` | 表面与法线 |
| 066 | 绿植盆栽 | `flower_pot` | 表面与法线 |
| 072 | 鲫鱼 | `produce_fish_crucian` | 表面、法线与朝向 |
| 073 | 鲤鱼 | `produce_fish_carp` | 表面、法线与朝向 |
| 074 | 鲈鱼 | `produce_fish_bass` | 表面、法线与朝向 |
| 075 | 白条 | `produce_fish_white_stripe` | 表面、法线与朝向 |
| 076 | 麦穗鱼 | `produce_fish_topmouth_gudgeon` | 表面、法线与朝向 |
| 077 | 鳑鲏 | `produce_fish_bitterling` | 表面、法线与朝向 |
| 078 | 泥鳅 | `produce_fish_loach` | 表面、法线与朝向 |
| 079 | 黄颡鱼 | `produce_fish_yellow_catfish` | 表面、法线与朝向 |
| 080 | 鲶鱼 | `produce_fish_catfish` | 表面、法线与朝向 |
| 081 | 草鱼 | `produce_fish_grass_carp` | 表面、法线与朝向 |
| 082 | 青鱼 | `produce_fish_black_carp` | 表面、法线与朝向 |
| 084 | 鳙鱼 | `produce_fish_bighead_carp` | 表面、法线与朝向 |
| 086 | 鲴鱼 | `produce_fish_yellowtail` | 表面、法线与朝向 |
| 087 | 翘嘴 | `produce_fish_culter` | 表面、法线与朝向 |
| 088 | 鳜鱼 | `produce_fish_mandarin` | 表面、法线与朝向 |
| 089 | 黑鱼 | `produce_fish_snakehead` | 表面、法线与朝向 |
| 090 | 黄鳝 | `produce_fish_swamp_eel` | 表面、法线与朝向 |
| 091 | 养殖鲟鱼 | `produce_fish_farmed_sturgeon` | 表面、法线与朝向 |
| 094 | 薯条 | `fast_fries` | 按部件重建 |
| 095 | 可乐 | `fast_cola` | 按部件重建 |
| 097 | 汉堡炸鸡套餐（含可乐） | `fast_combo` | 按部件重建 |
| 098 | 晨湾·邮差小艇 | `model_harbor_skiff` | 表面与法线 |
| 099 | 晨湾·雾灯巡航船 | `model_harbor_beacon` | 表面与法线 |
| 100 | 晨湾·潮汐渡轮 | `model_harbor_tide` | 表面与法线 |
| 103 | 雨巷·夜巡灯手 | `model_rainbot_nightwatch` | 表面与法线 |
| 104 | 苔园·豆芽访客 | `model_garden_sprout` | 表面与法线 |
| 105 | 苔园·蘑菇旅人 | `model_garden_mushroom` | 表面与法线 |
| 107 | 星灯·口袋观测站 | `model_starlight_lamp` | 表面与法线 |
| 110 | 晨湾·远航旗舰 | `model_harbor_flagship` | 表面与法线 |
| 111 | 雨巷·钟楼工坊 | `model_rainbot_workshop` | 表面与法线 |
| 112 | 苔园·四季庭院 | `model_garden_conservatory` | 表面与法线 |
| 113 | 星灯·穹顶天文台 | `model_starlight_observatory` | 表面与法线 |
| 140 | 膨润土猫砂 | `pet_litter` | 按部件重建 |
| 144 | 牵引绳 | `pet_leash` | 按部件重建 |
| 154 | 厚垫宠物窝 | `pet_high_bed` | 按部件重建 |
| 155 | 自有拼装模型 | `model_starlight_company` | 按部件重建 |
| 175 | 老式手上链腕表 | `oldmarket_watch` | 按部件重建 |
| 176 | 木壳座钟 | `oldmarket_clock` | 按部件重建 |
| 177 | 银色怀表 | `oldmarket_pocket` | 按部件重建 |
| 178 | 便携旧收音机 | `oldmarket_radio` | 按部件重建 |
| 179 | 老式磁带随身听 | `oldmarket_cassette` | 按部件重建 |
| 182 | 民谣唱片套装 | `oldmarket_folk` | 按部件重建 |
| 183 | 首版唱片收藏盒 | `oldmarket_record` | 按部件重建 |
| 184 | 湖城旧街影集 | `oldmarket_book` | 按部件重建 |
| 185 | 旧款钢笔礼盒 | `oldmarket_pen` | 按部件重建 |
| 187 | 旧台灯 | `used_0` | 按部件重建 |
| 189 | 旧腕表 | `used_2` | 按部件重建 |
| 190 | 旧装饰摆件 | `used_3` | 表面与法线 |
| 194 | 二手高保真音响 | `used_7` | 按部件重建 |

## 资源维护

结构模型配方在 `tools/art/catalogue_structure.py`，可通过 `py -3.11 tools/art/build-prop-details.py 21` 单独重建全身镜。纹理网格的修订工具为 `tools/art/refine_catalogue_surfaces.py`，输入目录使用提交 `736e0761` 的原始 `Assets/Resources/SceneProps` 副本。
