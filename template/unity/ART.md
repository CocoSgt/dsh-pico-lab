# 美术方向 · 这套课

一句话：**夜里的一间阅览室——深墨蓝的空间，石墨色的字牌，纸白的字，一盏琥珀色的灯。**

观众是大学文科生，调性是科普纪录片。画面要像一本排得很好的书被搬进了空间里：字是主角，形体安静，颜色很少，光只落在此刻该看的那一处。不卡通、不霓虹、不“科技感粒子”。

代码入口：`Assets/PicoWorld/Scripts/Core/Art.cs`（色板、字号、材质、字牌、底板、线、动效）。各章不自己发明颜色和材质。

---

## 1. 三条总规则

1. **字永远清楚。** 字不发光，字的底不发光。高亮从不靠“把整块提亮”，而是靠底色偏向强调色（颜料，不发光）加一条细光线。
2. **一屏只有一处琥珀。** 琥珀色只表示“现在看这里 / 现在碰这里 / 这是被选中的那个”。它出现在第二处，第一处就要退掉。
3. **颜色有固定含义，全片不换。** 见下表。没有含义的东西一律石墨色（Slate）加纸白字。

## 2. 色板与语义

| 名称 | `Art.` | sRGB | 含义 / 用在哪 |
|---|---|---|---|
| 夜墨 | `Void` | 5,7,13 | 背景、字幕底板、转场暗幕 |
| 石墨 | `Slate` | 43,52,73 | 所有字牌、面板、器物的本体 |
| 亮石墨 | `SlateHi` | 66,79,105 | 悬停 / 抬起的字牌，次要柱体 |
| 线灰 | `Line` | 84,99,133 | 细线：边框、坐标轴、网格、结构连线 |
| 纸白 | `Paper` | 219,214,201 | 主文字（刻意低于辉光阈值） |
| 雾灰 | `Mist` | 153,166,189 | 次级文字：数值、轴标、章节英文 |
| 暗灰 | `Dim` | 102,113,138 | 三级文字：“示意”、脚注、未激活项 |
| **琥珀** | `Amber` | 255,179,84 | **焦点**：要看的、要碰的、被选中的、你的手造成的结果 |
| 天青 | `Azure` | 110,168,255 | **模型自己的数据**：向量、权重、概率、流动 |
| 玉绿 | `Jade` | 92,199,166 | 正确、收敛、损失变小；分类色之一 |
| 朱砂 | `Vermilion` | 230,102,79 | 错误、损失、猜错的词。少用 |
| 藤紫 | `Violet` | 163,143,240 | 第二数据序列：负值、另一组注意力头、第三个分类 |

三种用法，只有这三种：

- **颜料** `Art.Ink(c)` / `Art.Tinted(c)`：不发光。文字、填充、字牌底色。`Tinted` 是把强调色混进石墨，得到“带这个颜色的深色面”。
- **光** `Art.Lit(c)`：最亮通道推到 1.0，会被 Bloom 拾起。**只给细的东西**：字牌下的细线、连线、小圆点、指针。面积超过一枚指甲盖的面不许用。
- 需要分三类（第 2 章）：天青 / 玉绿 / 藤紫，同明度。需要正负（向量条）：正 = 天青，负 = 藤紫。需要对错：玉绿 / 朱砂。

## 3. 材质

| 用途 | 做法 |
|---|---|
| 实体（字牌、柱、球、旋钮、开关） | `Art.Solid(c)`：URP Lit，哑光、无高光、无反射；自带 80% 自发光，所以转身时颜色不变，形体靠顶光和三色环境光读出来（正面约为所给颜色的 85%，顶面约 110%）。自发光一律经 `Art.Emit` 换算：工程是线性色彩空间，`_EmissionColor` 不会自动从 sRGB 转换，直接塞色板值会让所有实体亮两三倍、发灰（上一版“字牌偏浅、字不够清楚”的原因） |
| 圆角实体 | `Art.Slab(...)`：圆角板网格（按尺寸缓存），取代默认 Cube。字牌圆角 = 短边 14% |
| 平面卡片 | `Art.Plate(...)`：一张 Quad，圆角和细边在 shader 里算（`Shaders/Plate.shader`）。字幕底板、读数底板、面板、分类区域都用它 |
| 细线、光条 | `Art.Flat(c)`（URP Unlit）或 `Art.Rule(...)`、`Art.Stroke(...)`（LineRenderer，圆头）。不透明的 Stroke 颜色在材质里（URP Unlit 不读顶点色），要淡出的用加色版 |
| 会淡出的线、柔光 | `Art.Additive(c)`（粒子加色材质），靠 alpha 淡出 |
| 半透明面 | 平的半透明面用 `Art.Plate`（不受光、alpha 是真的；叠在别的透明物前面时关掉 `_ZWrite`）。`Art.Glass(c, alpha)` 只留给需要受光的立体玻璃：alpha ≤ 0.2，同一视线上最多叠三层 |

不用的东西：默认 Cube 的直角、高光反射、整面自发光、彩虹配色、粒子庆祝。

## 4. 字

只有一个字体（Noto Sans SC Medium）。层级靠字号、颜色、字距，不靠粗细。TextMeshPro 世界文字 `fontSize 1 ≈ 10 cm`。

| 层级 | 常量 | 字号 | 距离 | 颜色 |
|---|---|---|---|---|
| 章节标题 | — | 0.80 | 1.15 m | 纸白，字距 +10 |
| 章节序号 / 英文 | — | 0.24 | 1.15 m | 雾灰，字距 +18，全大写 |
| 字幕 | — | 0.32 | 1.1 m | 纸白，夜墨底板，每行最多约 28 字 |
| 场景主句（公式、整句诗） | `Art.ReadTitle` | 0.42 | 0.85 m | 纸白 |
| 阅读距离的标签 | `Art.ReadBody` | 0.26 | 0.85 m | 纸白 / 雾灰 |
| 阅读距离的注脚、“示意” | `Art.ReadSmall` | 0.20 | 0.85 m | 暗灰 → 雾灰 |
| 字牌上的字 | `Art.TileChar` | 0.28 | 0.38 m | 纸白 |
| 手边的数值、百分比 | `Art.ReachBody` | 0.13 | 0.38 m | 雾灰；焦点项用琥珀颜料 |
| 手边最小字（编号、刻度） | `Art.ReachSmall` | 0.095 | 0.38 m | 雾灰 |

- 下限：任何汉字不小于 1.3° 视角。拿不准用 `Art.SizeAt(距离, 角度)`。
- 文字颜色一律经过 `Art.Ink`（`WorldKit.Text` 和 `Art.Label` 已自动处理），最亮通道不超过 0.86，所以字不会被 Bloom 洗白。**不要再写 `Color.white`。**
- 数字读数压在复杂形体上时，用 `Art.Chip(...)`（字 + 贴身小底板），不要靠描边硬撑。
- 排版：同一组标签左对齐或居中统一；数值和单位之间留半个字；“（示意）”永远是最小一级、暗灰。

## 5. 光与辉光

- 渲染目标是 LDR（移动端没开 HDR），Bloom 只看得见“比 0.95 更亮”的像素。于是规则很简单：**纸白 0.86 不起辉，`Art.Lit` 的 1.0 起辉。** Bloom 阈值 0.95、强度 1.6、散射 0.45、4 级迭代。
- 起辉的只有：字牌下的状态细线、注意力连线、位移箭头、指针、小光点、章节标题下的琥珀短线。
- 场景只有一盏正上方的方向光（不投影）和三色环境光（天 / 地平 / 地）。布局跟着观众朝向转，光照不能跟着变，所以不用斜光。
- 高亮的三级强度（字牌用 `Tile.Tint` / `Tile.Rule` / `Tile.Focus`）：
  1. 提示可碰：底色向琥珀偏 20–35%，随 `Art.Breath()` 缓慢呼吸（约 2.4 秒一次）。不闪。
  2. 手靠近：再亮一点（Grabbable 自带，把本体自发光乘到 2 倍；只在有手靠近时写，以靠近那一刻的颜色为基准，所以静止时章节可以随意给它染色）。
  3. 选中 / 完成：`Focus(Art.Amber, 1)`，底色全偏 + 细光线亮起。
- 退场用 `Tile.Dim`：非主角字牌退到 25% 字、近背景色的底，让主角自己显出来，而不是把主角提亮。

## 6. 背景与空间

**背景为每堂课专门设计（§6.1）。** 下面写的是《走进大模型》的背景：现成的 Night（夜空）。每堂新课都按自己的题材做一个，层次和规矩与这里相同。

**背景是“夜里的语料”。** 大模型的宇宙就是它读过的文字，所以阅览室窗外的夜空不是星星，是极远处的句子。第 0 章从身边流过的那条字的河，退远以后就是这片天。背景只有质感，没有内容：全部压暗、低对比，任何一处都不超过前景标签亮度的三分之一，不起辉。

从远到近（`Shaders/Sky.shader`、`Core/Backdrop.cs`、`WorldSetup.BuildStars / BuildHaze`）：

| 层 | 是什么 | 怎么动 | 成本 |
|---|---|---|---|
| 天底 | 三段渐变：天顶近黑的靛蓝，地平线略亮一档，脚下再暗下去，带抖动防色带。给空间一个上下 | 不动 | — |
| 雾带 | 一条斜跨天空、断断续续的冷色雾带，里面有暗缝，最浓处透一点暖色（那盏灯的余光）。是“字的河”远到看不清字的样子。烘成 256² 立方体贴图（`LLMHaze.cubemap`，程序生成） | 绕竖轴整体缓转，0.2°/秒 | 每像素一次采样 |
| 远点 | 雾带里密、别处疏的小光点，冷色为主，少数暖色 | 跟雾带一起转；每个点按自己的节奏慢慢呼吸，不闪 | 着色器里每像素一个格子，无循环 |
| 远处的句子 | 三圈极淡的句子（6 m / 9 m / 13 m，共 36 行，用的就是第 0 章那些句子，不新增字形）。字约 0.6–0.95°，不为了读 | 三圈各自缓转（0.45 / −0.30 / 0.20 °/秒），近圈和远圈相对滑动，这是景深的来源；每隔几秒有一句慢慢亮起再沉下去（5 秒一次起伏，最多到静止亮度的 2.4 倍） | 36 个 TMP，约 700 个字 |
| 微尘 | 3–11 m 之间约 260 粒小点，真有远近 | 每粒每秒漂几厘米，半分钟里淡入淡出一次 | 一个粒子系统 |

规矩：
- 背景的运动只有“缓转、漂、呼吸”三种，都慢到要盯着看才发现；没有快闪、没有流星、没有朝观众来或离观众去的运动（防晕）。
- 背景里不出现琥珀；暖色只在雾带最浓处有一点，饱和度很低。
- 调强弱只动这堂课 `Look` 的 `haze`、`stars`、`turn`、`motifAmount`（`WorldSetup` 把它们写进 `WorldSky.mat`），和 `Backdrop.Rings` 里的 alpha。
- 三个固定的深度层，全片不变：
  - **手边层**（`L.Reach`，约 0.38 m，略低于视线）：要碰的东西。距离不动。
  - **阅读层**（`L.ReadAt`，约 0.85 m，略高于视线）：只读的标题、图注、图表。
  - **字幕层**（1.1 m，卡片**顶边**固定在视线下方 24°，第二行往下长）：字幕，带底板，画在最上层。
- 手边层的东西不往下长过本章原点下方 16 cm（约 23°，再往下就是字幕）。需要更多空间就往两侧和上方长。字幕画在最上层，一旦盖住更近的物体，头显里就是“远的东西挡住近的东西”，眼睛会不舒服，所以靠错开，不靠透明。
- 例外只有一处：第 9 章的损失地形必须又低又宽，从地形出现起字幕改挂在地形上方（`L.SubtitleDrop = 0.17f`，每章开始自动复位）。其他章不要用这个开关。

### 6.1 背景为每堂课专门设计

背景是这堂课所在的地方：讲四季，就站在一片原野上，看一棵树一季一季地变；讲杠杆，就站在一张巨大的工程图里；讲鲸鱼，就浮在海里。**每做一堂新课，都要给它专门做一个背景，不是从现成的几种里挑一个。** 现成的五种（Night / Nature / Blueprint / Chalkboard / Ocean）只是起点和参考。

所有背景共用同一套三层结构（天空 → 远景层 → 中景微粒）和 §6 的规矩：偏暗、低对比、远景不超过前景标签亮度的三分之一、不起辉、不出现琥珀、只有“缓转、漂、呼吸”三种运动。守住这些，前景的纸白字、琥珀高亮、石墨字牌在什么背景上都一样清楚，章节代码不用为背景改颜色。

**做法，三步：**

1. **先想一个场景。** 从课的题材出发，问“这门课的东西平时待在哪儿”：一句话写下来，比如“黄昏的原野中间一棵大树，天上有太阳走过的弧线，远处有山”。再想它要不要随课变：讲到冬天原野变白，讲到夜里月亮升起。
2. **用 `Look` 调天空、光、雾和粒子**（`Course.cs`）。从最接近的现成样子复制一份再改：
   ```csharp
   public static readonly Look Look = Look.Nature.With(l => { l.horizon = new Color(0.12f, 0.11f, 0.12f); l.motes = Motes.None; });
   ```
   也可以完全 `new Look { … }`。`Look` 的字段（全部 sRGB，见 `Core/Theme.cs`）：
   - 天空：`zenith` / `horizon` / `nadir` 三段渐变，`exponent` 过渡快慢；`cool` / `warm` 雾带颜色、`haze` 雾带浓淡、`stars` 远点多少、`turn` 缓转速度；`motif` 天空母题（`None`、`Ridge` 远山加近处地面、`Grid` 经纬网格、`Shafts` 水面微光加光带），`motifA` / `motifB` 母题的两种颜色（Ridge：远山 / 近处地面），`motifAmount` 强弱，`sun` Ridge 的低处余光方向。
   - 光：`ambientSky` / `ambientEquator` / `ambientGround` 三色环境光，`light` 顶光颜色，`fog` / `fogStart` / `fogEnd` 线性雾（雾色 = `horizon`，从 10 m 以外才开始）。
   - 中景：`motes`（`None`、`Dust`、`Fireflies`、`Chalk`、`Snow`）和 `moteA` / `moteB` 颜色、`moteMax` 数量、`moteSize`、`moteLife`、`moteRise` 上升速度（负数是下落）、`moteWander` 飘动。要随课变的粒子在 Scenery 里用 `Vista.Motes` 自己做，这里写 `Motes.None`。
   - 远景：`far` 现成的远景层（`Sentences`、`Land`、`Drawings`、`Boards`、`Deep`），只用自己的写 `Far.None`。
   这些在搭场景（`WorldSetup.Run`）时写进场景，改完要重新搭场景。没有 `Look` 只有旧写法 `Theme` 的课，按 `Look.Of(Theme)` 处理；两个都没有就是 Night。
3. **用 `Scenery` 搭远景**（`Scripts/Course/Scenery.cs`）。写一个 `public static class Scenery`，里面 `public static void Build(Transform root)` 在开场时调用一次（在现成远景层之后），可选的 `public static void OnChapter(int index)` 在每章开始、画面还暗着时调用（`index` 是 `Course.Order` 里的序号，开场是 0）。用 `Core/Vista.cs` 里的积木拼，不用自己写网格代码：

| 积木 | 做什么 |
|---|---|
| `Vista.Silhouette(距离, 高度轮廓, 颜色)` | 一圈剪影。轮廓：`Vista.Hills`（缓丘）、`Vista.Mountains`（山）、`Vista.Trees`（树线，成片的圆冠和尖杉，中间有空地）、`Vista.Skyline`（楼群）；`Vista.Max` 取几种的高者，`Vista.Only` 只留一段方位 |
| `Vista.Tree(方位, 距离, 高, 树冠色, 树干色)` | 一棵大树（树冠、树干两块剪影，树冠能单独变色） |
| `Vista.Panel(方位, 距离, 宽, 高, 颜色, 离地)` | 远处的大平面或板子：黑板、墙、幕布 |
| `new Vista.Cutout(Vista.BoardAt(...))` | 一块平面上的实心形状：`Circle`、`Rect`、`Polygon`，合成一个网格（房子、风车、石碑） |
| `new Vista.Drawing()` | 线图：`Add`、`Poly`、`Arc`、`Circle`、`Rect`、`Wobbly`（粉笔手画）、`Dimension`（尺寸线），合成一个网格 |
| `Vista.Words(字, 板, x, y, 视角, 颜色, 透明度, 距离)` | 远处的淡字（粉笔字、招牌、尺寸）。字必须是脚本里写出来的字符串 |
| `Vista.Disc(方位, 仰角, 距离, 视角, 颜色, 光晕)` | 发光圆盘：太阳、月亮、行星（不受雾影响） |
| `Vista.SkyPath(朝向, 最高仰角, 距离, 线色)` + `Vista.DiscOnPath` / `MoveOnPath` / `SetPeak` | 天上的一道弧线（太阳的路径），盘子放在弧上、沿弧移动，整条弧升高降低 |
| `Vista.Shaft(方位, 距离, 宽, 高, 颜色, 透明度)` | 一道斜落的柔光（水里、窗户、林间），自己轻摆和呼吸。最多几道 |
| `Vista.Motes(new MoteStyle { … })` + `Vista.Restyle` | 一片粒子（花粉、萤火、落叶、雪、海雪），运行中可以换颜色、大小、上升速度、飘动、闪烁 |
| `Vista.Turn` / `Sway` / `Breathe` / `Tween` | 缓慢循环：转、摆、呼吸，或在几秒里从 0 走到 1 |
| `Vista.Tint(物体, 颜色, 秒)` | 把一个物体（含子物体）几秒内渐变到新颜色 |
| `Vista.SkyColor("_MotifB", 颜色)` / `SkyFloat` / `Ambient` | 运行中改天空颜色、天空数值、环境光和雾色 |

位置：一切都围着观众。`Vista.Root` 在开场时观众头的位置；方位是从开场时的正前方顺时针的角度（0 前、90 右、180 后），仰角是地平线以上的角度，高度是离地米数（地面在 `Vista.Ground`，眼睛下方约 1.6 m）。东西放在 8–80 m 外：更近就和课抢地方（课在 1.1 m 以内）。

**完整例子：《为什么会有四季》**

`Course.cs`：

```csharp
public static readonly Look Look = Look.Nature.With(l =>
{
    l.far = Far.None;                                  // no ready-made tree line: Scenery builds the field
    l.motes = Motes.None;                              // the motes change with the season (Scenery)
    l.zenith = new Color(0.035f, 0.050f, 0.100f);
    l.horizon = new Color(0.120f, 0.110f, 0.120f);
    l.motifB = new Color(0.065f, 0.095f, 0.050f);      // the near ground of the Ridge sky: spring grass
    l.nadir = new Color(0.040f, 0.060f, 0.035f);
    l.stars = 0.15f;
    l.fogStart = 45f; l.fogEnd = 260f;
});

public static readonly string[] Order = { "ChIntro", "Ch1Spring", "Ch2Summer", "Ch3Autumn", "Ch4Winter" };
```

`Scenery.cs`：

```csharp
using UnityEngine;

namespace PicoWorld
{
    /// <summary>
    /// This lesson's own far layer (ART.md §6.1): a field with one big tree, mountains far off, a tree line, and
    /// the sun on its day arc. As each chapter starts, the season turns: the crown goes spring green → deep
    /// summer green → autumn gold → winter white, the ground and the far range follow, the sun's arc rises
    /// and sinks, and the motes change from pollen to fireflies to falling leaves to snow.
    /// </summary>
    public static class Scenery
    {
        static readonly MoteStyle Pollen = new MoteStyle
        {
            a = new Color(0.80f, 0.82f, 0.55f, 0.45f), b = new Color(0.85f, 0.80f, 0.70f, 0.30f),
            max = 220, size = new Vector2(0.008f, 0.020f), rise = 0.006f, wander = 0.03f,
        };
        static readonly MoteStyle Fireflies = Pollen.With(s =>
        {
            s.a = new Color(0.78f, 0.86f, 0.42f, 0.70f); s.b = new Color(0.70f, 0.80f, 0.40f, 0.45f);
            s.size = new Vector2(0.010f, 0.026f); s.rise = 0.004f; s.wander = 0.05f; s.blink = true;
        });
        static readonly MoteStyle Leaves = Pollen.With(s =>
        {
            s.a = new Color(0.62f, 0.38f, 0.16f, 0.60f); s.b = new Color(0.55f, 0.30f, 0.12f, 0.50f);
            s.size = new Vector2(0.020f, 0.045f); s.rise = -0.03f; s.wander = 0.03f;
        });
        static readonly MoteStyle Snow = Pollen.With(s =>
        {
            s.a = new Color(0.80f, 0.82f, 0.86f, 0.55f); s.b = new Color(0.70f, 0.74f, 0.80f, 0.40f);
            s.size = new Vector2(0.010f, 0.030f); s.rise = -0.06f; s.wander = 0.02f;
        });

        // spring, summer, autumn, winter: crown, ground, far range, the sun's highest point (degrees), motes
        static readonly (Color crown, Color ground, Color range, float peak, MoteStyle motes)[] Seasons =
        {
            (new Color(0.22f, 0.33f, 0.15f), new Color(0.065f, 0.095f, 0.050f), new Color(0.070f, 0.085f, 0.090f), 50f, Pollen),
            (new Color(0.07f, 0.19f, 0.09f), new Color(0.040f, 0.080f, 0.040f), new Color(0.050f, 0.080f, 0.070f), 72f, Fireflies),
            (new Color(0.38f, 0.24f, 0.08f), new Color(0.100f, 0.085f, 0.045f), new Color(0.090f, 0.075f, 0.060f), 50f, Leaves),
            (new Color(0.30f, 0.31f, 0.34f), new Color(0.150f, 0.160f, 0.180f), new Color(0.170f, 0.180f, 0.200f), 28f, Snow),
        };

        static Renderer s_Range, s_Crown;
        static Transform s_Path;
        static ParticleSystem s_Motes;

        public static void Build(Transform root)
        {
            var spring = Seasons[0];
            s_Range = Vista.Silhouette(90f, Vista.Mountains(5f, 16f, seed: 3), spring.range);
            Vista.Silhouette(45f, Vista.Trees(45f, 3f, 6f, cover: 0.3f), new Color(0.025f, 0.035f, 0.030f));
            (s_Crown, _) = Vista.Tree(25f, 28f, 10f, spring.crown, new Color(0.05f, 0.04f, 0.035f));
            s_Path = Vista.SkyPath(-15f, spring.peak, 40f, new Color(0.16f, 0.13f, 0.10f), 0.08f);
            Vista.DiscOnPath(s_Path, 0.42f, 3.5f, new Color(0.52f, 0.42f, 0.28f), 0.10f);
            s_Motes = Vista.Motes(spring.motes);
        }

        public static void OnChapter(int index)
        {
            var s = Seasons[Mathf.Clamp(index - 1, 0, 3)];   // the opening (0) and Ch1Spring (1) are spring
            Vista.Tint(s_Crown, s.crown);
            Vista.Tint(s_Range, s.range);
            Vista.SkyColor("_MotifB", s.ground);             // the near ground of the Ridge sky
            Vista.SkyColor("_Nadir", s.ground * 0.65f);
            Vista.SetPeak(s_Path, s.peak);
            Vista.Restyle(s_Motes, s.motes);
        }
    }
}
```

规矩：
- **暗。** 大块形状的颜色在 sRGB 0.3 以下，远处的小亮点（太阳、萤火）不超过 0.6；天空、远景、雾都不做成白底或亮底——字牌和纸白字是按暗背景配的。冬天的“白”是灰白（约 0.15–0.3），不是纸白。
- **远。** 远景放在 8 m 以外，雾从 10 m 以外才开始；中景粒子在 3–11 m。前景的空间留给课。
- **慢。** 只有转、漂、呼吸和几秒的渐变；`OnChapter` 里的变化在章节标题的暗幕下开始，2–3 秒走完，不闪、不跳、不朝观众冲过来。
- **省。** 每个剪影、线图、形状是一个静态网格和一个不透明 Unlit 材质；透明的只有发光圆盘的光晕、光柱、远处的字和粒子。整片背景控制在十来个网格、≤ 6 道光柱、≤ 300 粒粒子以内。

**五种现成的样子**（`Look.Night` / `Look.Nature` / `Look.Blueprint` / `Look.Chalkboard` / `Look.Ocean`，也写作 `Look.Of(Theme.Nature)`；新世界的 `Course.cs` 先按课名猜一个填上，写课时一定要按这堂课改）：

| 样子 | 是什么样 | 天空（`Sky.shader` 母题） | 现成远景层（`far`） | 中景微粒 |
|---|---|---|---|---|
| **Night** 夜空 | §6 写的夜里的语料。《走进大模型》 | 靛蓝渐变、雾带、远点 | `Sentences`：三圈极淡的句子缓转（`BackdropLines`） | 微尘约 260 粒 |
| **Nature** 自然 | 天刚黑的原野：一侧地平线留着暗暖的余光，远山压在地平线上，40 m 外一圈树线，有成片的林子也有空地 | `Ridge`：暖色余光 + 两道山脊，地平线下是暗草地 | `Land`：树线（圆冠和尖顶杉混着） | 萤火和草籽约 200 粒，贴着地面 |
| **Blueprint** 蓝图 | 深蓝底的工程图：天穹 5° 一格的细网格，身边立着几张巨大的线图（圆盘、立面、齿轮、桁架、剖面）带尺寸线，脚下 7 m 深处一张极坐标网格（半径 24 m 为止，再远线比像素还细，头显没开 MSAA 会闪） | `Grid`：经纬细网格 + 地平线 | `Drawings`：14 m 一圈五张线图和脚下网格，反向缓转 | 无 |
| **Chalkboard** 黑板 | 暗着灯的教室：10 m 外 8 块 7×3.3 m 的墨绿黑板几乎围成四面墙，板上留着粉笔字（`BackdropLines`）和划线、圆、箭头、坐标草图 | 无母题：深灰绿渐变 | `Boards` | 粉笔灰约 220 粒，缓缓下沉 |
| **Ocean** 深海 | 浮在海里：头顶水面慢慢透光，几道宽而软的光柱斜落，远处岩石和海草的暗影 | `Shafts`：水面微光 + 斜落光带 | `Deep`：34 m 远岩、19 m 近岩和海草，6 道光柱 | 上浮的海雪约 300 粒 |

`BackdropLines` 只有 `Sentences` 和 `Boards` 两种现成远景层会用（远处的句子圈、黑板上的粉笔字），要写成这门课里的词句。

## 7. 字幕、章节标题、转场（已在 `Lesson.cs` 落地）

- **字幕**：纸白字 + 夜墨圆角底板（不透明度 90%，线灰细边），底板随每句自动贴合、从顶边往下挂；ZTest Always，画在所有物体之上。宽 0.92 m，长句自动折成两行。超时才出现的动作提示（示），底板边线变琥珀——“该你动手了”。
- **章节标题**：暗幕上先出一行小字 `03  DIRECTIONS`，再出大字标题，下面一条琥珀短线自己画出来；停 1.5 秒，淡出。
- **转场**：章末字淡出，暗幕合上（0.7 秒）；标题在暗幕上出现；新一章随暗幕拉开（0.8 秒）。不再有“整体缩小后突然消失”。章节播放期间暗幕关闭，不占透明层。

## 8. 动效原则

1. **来得稳，走得快。** 出现 0.35–0.6 秒，淡入的同时上移约 1.2 cm 落位，ease-out；消失 0.25–0.4 秒。`Art.Arrive` / `Art.Leave`。
2. **不弹。** `EaseOutBack` 的过冲已压到几乎看不出；`Wobble` 改成一下轻让，不抖。
3. **一次只动一件事。** 多个物体依次出现，间隔 0.06–0.12 秒，不同时炸开。
4. **动作有因果。** 前景的物体只因为手、或因为旁白正在讲的那件事而动。自己动的只有背景（§6），而且慢到不引人看。
5. **等待时只有呼吸。** 等观众动手的物体用 `Art.Breath()` 做琥珀偏色的慢呼吸，不闪烁、不跳动。
6. **光尘是标点，不是烟花。** `Burst.Spawn` 已全局收敛成 3–18 粒细尘，只在“切开 / 合上 / 落位”这类瞬间用，一次交互最多一处。

## 9. 每章一句视觉概念

| # | 章 | 概念 | 关键色 |
|---|---|---|---|
| 0 | 语料 | **文字的河。** 远近不同、明暗不同的纸白句子缓缓流过，像深夜里一条字的河；被抽出的那一句是唯一带琥珀的。 | 雾灰 / 暗灰的流，一句琥珀 |
| 1 | 切词 | **活字。** 一句话裂成一排石墨活字牌，整齐、等高、只有字；合并时两块之间亮起一条琥珀线，编号像铅字的号码压在牌下。 | 石墨 + 琥珀 |
| 2 | 向量 | **抽屉里的一串刻度。** 编号拉开成一根天青 / 藤紫的刻度条（正负）；三个分类区是三块带细边的暗色台面，各有一个颜色。 | 天青 / 藤紫；三类 = 天青、玉绿、藤紫 |
| 3 | 方向 | **星图。** 词是星图上的点，细线坐标轴；“男→女”是一根琥珀箭头，被你拿起来搭到“国王”上，终点落下“王后”。 | 线灰的图，琥珀的箭 |
| 4 | 位置 | **座次牌。** 三块字牌各坐在带序号的底座上；对调时字牌走弧线换位，底座不动；位置编码是底座上亮起的一排天青细条。 | 石墨 + 天青 |
| 5 | 注意力 | **视线。** 一排石墨字牌，“她”是唯一的琥珀牌（等手时呼吸）；指对了，“小红”偏玉绿。捏住“她”，牌上方拉出琥珀弧线，粗细 = 权重，百分比压在牌下，没被看的词按权重退暗。多头 = 三种颜色、三种高度的三组弧线，图例在阅读层。 | 琥珀（指代）、天青（远近）、藤紫（语法）；答对 = 玉绿 |
| 6 | 层 | **一叠玻璃底片。** 向量穿过一片片极淡的玻璃片，每过一片，天青刻度条变一次；片数读数在侧面。玻璃要淡，最多同时看见三四片的边。 | 天青，玻璃 = 线灰边 |
| 7 | 输出 | **天平上的候选。** 五根概率柱，石墨柱身、顶端一条天青光边，数值在柱顶；被取下的“霜”变琥珀；温度旋钮是一个哑光圆盘加一根琥珀指针。 | 天青柱，琥珀选中 |
| 8 | 生成 | **一字一字排版。** 句尾的光标是一条琥珀竖线，等手时呼吸；每捏一次，一道天青细线从左到右扫过整行（整句送回模型），三枚候选带着天青小柱出现在光标上方，选中的变琥珀、落进行尾，冷却成略偏天青的石墨（模型写的字），光标后移。 | 石墨 + 琥珀光标；天青 = 读入与概率 |
| 9 | 训练 | **地形图。** 损失曲面是线灰等高线网格，高处偏朱砂、低处偏玉绿；小球是唯一的琥珀点；“损失”读数随下降从朱砂走向玉绿。 | 朱砂 → 玉绿，琥珀小球 |
| 10 | 全景 | **一条装配线的总览图。** 前面每章的器物缩成五个小站（活字、正负刻度条、三片玻璃加视线、概率柱、一块字牌），一根线灰导轨串起来；旁白念到哪一站，哪一站才从暗处显出来。开关的圆头等手时是唯一的琥珀；扳下后圆头回到石墨，一粒琥珀光沿导轨一遍遍走，经过时站下的短线亮一下，每走一遍上方的句子多一个词元。 | 石墨站点，琥珀流；开关接通 = 天青 |

## 10. 性能约束（美术必须遵守）

- 不加实时灯；不投影（`Art.NoShadows` 已在所有工厂方法里做了）。
- 背景（§6.1）：远景是十来个以内的静态网格（各一个不透明 Unlit 材质）加少量远处 TMP；天空母题是 shader_feature，每个世界只编一个变体；雾是线性雾，从 10 m 以外开始；运行中变色只改材质颜色，不重建网格。
- 透明：同一视线上最多三层；大面积半透明面 alpha ≤ 0.2；字幕底板和转场暗幕是仅有的两个画在最上层的面，暗幕只在转场时存在。
- 粒子：背景微粒同屏 ≤ 300 粒（Night 约 260、Nature 约 200、Chalkboard 约 220、Ocean 约 300、Blueprint 0；课自己的 `Vista.Motes` 也算在内），飘动用低质量 Noise；`Burst` 每次 ≤ 18 粒；章节自己的粒子系统同屏不超过 150 粒。
- 每个 `Art.Solid` / `Art.Flat` 调用都会新建一个材质：成排相同的东西共用一个材质（`sharedMaterial`），只有需要单独变色的才单独建。
- 后处理只有 Bloom（4 级、低质量滤波）。不加景深、色差、暗角。

## 11. `Art` 速查

```csharp
// 颜色
Art.Paper / Mist / Dim            // 文字三级
Art.Slate / SlateHi / Line / Void // 本体、细线、背景
Art.Amber / Azure / Jade / Vermilion / Violet
Art.Lit(c)        // 当“光”用：只给细的东西，会起辉
Art.Ink(c)        // 当“颜料”用：不起辉
Art.Tinted(c, k)  // 强调色混进石墨，做填充色
Art.A(c, alpha)

// 材质
Art.Solid(c)  Art.Flat(c)  Art.Additive(c)  Art.Glass(c, alpha)  Art.Paint(mat, c)

// 构件（都已去掉碰撞体和阴影）
Tile  t = Art.Tile(parent, "床", pos, w, h, d);          // 字牌：t.body / t.label / t.Tint / t.Rule / t.Focus / t.Dim
Renderer r = Art.Slab(parent, pos, w, h, d, Art.Slate);   // 圆角板
Renderer r = Art.Prim(PrimitiveType.Sphere, parent, pos, size, Art.Solid(Art.Slate));
Plate p = Art.Plate(parent, pos, w, h, radius, fill, border);   // 圆角卡片：p.Size / Fill / Border / Alpha
Art.Rule(parent, pos, length, thickness, Art.Lit(Art.Amber));    // 细线
LineRenderer l = Art.Stroke(parent, width, color, additive);      // 曲线
TextMeshPro  x = Art.Label("文字", parent, pos, Art.ReadBody, Art.Mist);
Chip c = Art.Chip("0.78", parent, pos, Art.ReachBody);           // 带底板的读数：c.Set / c.SetAlpha

// 动效
Art.Arrive(tr)  Art.Leave(tr)  Art.Tween(dur, k => …)  Art.EaseOut / EaseIn  Art.Breath()
```

## 12. 自测方法与这一轮定下的事

- 编辑器自动试玩时相机下俯 9°（头显视场比编辑器宽得多，这样截图能同时看到手边层和字幕），每句旁白和每张章节标题各存一张图。要看互动中途的画面：进入 play 后把 `LLMWorld.Lesson.AutoShotEvery` 设成秒数，会按间隔连续截图。
- 自动试玩会跳过互动。要看“做完之后”的画面，在 play 中用 `unity command script eval` 通过反射调用章节里的私有方法（例如第 6 章 `Push`、第 7 章 `Fill`、第 2 章 `Snap`、第 10 章 `ThrowLever`），不改章节代码。
- 字牌是深石墨（约 37,45,62），字是纸白，对比约 11:1。任何“把字牌提亮”的需求都先想 `Tile.Tint` / `Tile.Rule`。
- 一屏一处琥珀在各章的落点：0 被抽出的句子；1 合并中的“明月”；2 编号；3 位移箭头；4 对调后的整句；5 “她”；6 “推我”细线；7 空位 → 选中的字 → 旋钮指针；8 光标 ↔ 选中的候选；9 小球；10 开关圆头 → 导轨上的光点。
