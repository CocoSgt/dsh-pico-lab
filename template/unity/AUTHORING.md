# 怎么搭一个能走进去的世界

这个工程是一堂在 PICO 头显里上的互动课：一章一章往下走，旁白引导，每一章的关键一步由观众的手完成。框架（`Assets/PicoWorld/Scripts/Core`、`Editor/WorldSetup.cs`、`tools/`）对所有课都一样；**一堂新课 = 新的章节代码（`Assets/PicoWorld/Scripts/Course/`）+ 新的台词表（`SCRIPT.md`）+ 旁白录音**。

## 目录

| 位置 | 是什么 | 改不改 |
|---|---|---|
| `WORLD.md` | 课纲：对象、声音、每章的动作和要讲清的事 | 先写它 |
| `SCRIPT.md` | 台词表，每句旁白一行，唯一来源 | 写课时改 |
| `Assets/PicoWorld/Scripts/Course/Course.cs` | 课名、背景（Look、Scenery）、章节顺序、远景里的句子 | 写课时改 |
| `Assets/PicoWorld/Scripts/Course/Ch*.cs` | 每章一个类 | 写课时改 |
| `Assets/PicoWorld/Resources/Narration/<key>.wav` | 每句旁白一个文件，名字就是台词的 key | 生成后放进来 |
| `Assets/PicoWorld/Scripts/Core/` | 课程框架：Lesson、Art、手、可交互物、背景 | 一般不改 |
| `Assets/PicoWorld/Editor/WorldSetup.cs` | 一键搭场景：材质、天空、字体烘焙、字幕材质、手、星尘、辉光 | 一般不改 |
| `ART.md` | 美术规范（色板、字号、材质、动效、性能） | 照着用 |
| `tools/` | 自动试玩、部署、旁白切分和响度、音效、环境声 | 一般不改 |
| `world.json` | 课名、包名、旁白音色描述 | 生成时写好 |

## 一章怎么写

```csharp
public class Ch2Sort : Chapter            // 类名 Ch<序号><英文名>，英文名会出现在章节标题卡上
{
    public override string Title => "归类";   // 标题卡上的大字

    public override IEnumerator Play()      // 一个协程，读起来就像旁白脚本
    {
        // 1. 搭东西：都挂在 Root 下，章末整体淡出、销毁
        var tile = Art.Tile(Root, "猫", new Vector3(0, -0.07f, L.reach), 0.08f, 0.08f, 0.035f);
        yield return Art.Arrive(tile.transform);

        // 2. 讲
        yield return L.Say("c2_a", "意思相近的词，会被放到一起。");

        // 3. 等手：完成前不往下讲。提示分级：物件自己比划（越等幅度越大，L.Urge）→ 约 15 秒虚影手示范一次
        //    （cue）→ 25 秒才播一句邀请口吻的兜底提示（示）
        bool done = false;
        var g = tile.gameObject.AddComponent<Grabbable>();
        g.onRelease = _ => done = true;
        yield return L.WaitFor(() => done, "c2_hint", "这些词，可以各自放进它们该去的那一片。",
            cue: Cue.Drag(() => tile.transform.position, () => Root.TransformPoint(animalZone)));

        // 4. 接续
        yield return L.Say("c2_b", "你凭语感完成的归类，模型是从文本里自己学出来的。");
    }
}
```

写完把类名加进 `Course.cs` 的 `Order`。

**开场（序幕）**：类名以 `ChIntro` 开头的章节是序幕（或覆写 `public override bool Prelude => true`）：没有标题卡、不占章节编号，直接从暗处亮起。放在 `Order` 第一个。开场要短（十几秒）、直入主题：一句话点题，一个属于这个主题的画面，然后标题来到手边，推开它就进第一节。示例《走进大模型》的开场只有一句“今天，一起来看看大模型的原理。”，画面里一句诗被切词、变成数、算出下一个字，约十秒。

**不写起步课**：不要有“教你怎么用”的章节（碰一下方块、捏一下、搬一下的练习），旁白里也不教操作。观众会玩很多个世界，每个都先教一遍只会冗长。第一节就讲内容，交互靠下面“等手”的分级提示让人下意识就会。

### 能用的东西

- **位置**：每章开始时以观众的头为原点、面向前方（`L.Origin`、`L.Facing`）。本地坐标 x 右、y 上、z 前。要碰的东西放在 `L.reach`（0.38 米，伸手可及），只看的东西放在 `L.read`（0.85 米）。要碰的东西别低于原点下 16 厘米：字幕卡挂在那下面。
- **旁白**：`L.Say(key, 字幕)` 播 `Resources/Narration/<key>`，同时出字幕；没有录音时按字数等一段阅读时间，所以没配音也能先跑通。`L.SayAsync` 不等。
- **等手** `L.WaitFor(条件, hintKey, 提示, hintAfter = 25, cue)`：一开始什么都不说，物件自己比划；`L.Urge`（0..1，等 8 秒后开始涨）给“招手”的动作乘幅度；给了 `cue`（`Cue.Poke / Pinch / Drag / Push / Twist`，位置用函数给，因为物件会动）约 15 秒出一只虚影手示范一次，之后每 11 秒一次；25 秒才播语音提示，之后每 20 秒一次。所以提示语写成邀请（“这句话，碰一下就会散开。”），不写操作说明。
- **字幕**：一句旁白按 。！？； 自动拆成几屏，一屏一句；句号和分号不显示，问号叹号保留。字幕写书面形式，口播写念法（数字、英文念成汉字），两者不同时在 SCRIPT.md 第三栏写口播。
- **手**：`Hands.I.left / right`（指尖和指尖速度 `tipVelocity`、捏合和捏住多久、握拳 `grip`、指着 `pointing`、张开的手掌、手腕转角、手掌速度，`Buzz()` 手柄震一下），手部追踪优先，手柄扳机当捏。`Hands.I.Simulate(...)` 是自动试玩用的模拟手。`Reach.Nearest / Nearness` 算手离一个点多近。
- **可交互物**（`Core/Interactables.cs`）：
  - `Hover.On(go)`：所有物件统一的“靠近反馈”——手靠近时自身亮起、可以略微迎向指尖、到达时一声轻响（手柄轻震）。只回应，不招呼。
  - `Grabbable`：捏起来跟手、松开触发 `onRelease`；`throwable` 松手时带着手速滑出去再停（`onLand`，`leash` 限制最远）；另一只手在旁边捏住就能拉伸、扭转（`onTwoHands`）；`allowGrip` 握拳也能拿；`ReturnHome()`、`Fly()`。
  - `Touchable`：指尖进入触发 `onTouch`，停住触发 `onLongPress`（`holdTime`），在里面划动每帧 `onStroke`（带指尖速度，适合拂、弹）。
  - `Nudgeable.On(go)`：被指尖碰到会让开、再弹回。凡是“看着能碰、但不是推进课程那一步”的东西都挂上它，碰了有反应、不会出错。
  - `Dial`：捏住转腕，`value` 0..1。
- **画面**（`Core/Art.cs`，规范见 `ART.md`）：`Art.Tile` 字牌、`Art.Plate` 圆角底板、`Art.Label` 文字、`Art.Rule` 细光线、`Art.Stroke` 连线、`Art.Slab` 圆角块；颜色只用色板（`Art.Slate`、`Art.Paper`、`Art.Amber`、`Art.Azure`…），发光只给细的东西（`Art.Lit`）；动效 `Art.Arrive`、`Art.Leave`、`Art.Tween`、`Art.Breath`。`Burst.Spawn` 一小撮光尘，`Wobble` 被戳时弹一下。
- **音效**：`L.Sfx("snap" | "pop" | "whoosh" | "error" | "done", pitch, volume)`，文件在 `Resources/SFX`（`tools/make_sfx.py` 合成）。
- **背景**：每堂课专门做一个贴题的背景，不套模板、不默认夜空。先想这堂课发生在什么地方（四季→一片原野、一棵随季节变色的树、太阳的高低；光合作用→叶片里面；杠杆→工地），再在 `Course.cs` 用 `Look` 调天空、环境光、雾、漂浮的粒子，用 `Scenery` 搭远景（剪影、远处的大物件、光柱、太阳月亮），讲到哪一节背景可以跟着变。现成的 `Look.Nature / Blueprint / Chalkboard / Ocean / Night` 只是起点（`Look.Nature.With(l => …)` 在它上面改）。做法和完整例子见 ART.md。远景里的淡字来自 `Course.BackdropLines`；背景音乐是 `Resources/Audio/ambient.wav`（自带一段 -18 LUFS 的无缝循环，想换就覆盖它，或用 `tools/make_ambient.py` 合成）。

### 课的调性（这套框架默认的）

- 像科普纪录片：旁白只陈述、引导视线和动作，平静克制；不打招呼、不提问卖萌、不拍手庆祝、不卡通。
- 直入主题：开场一句话点题，第一节就讲内容；不设教操作的章节。
- 每一章的关键一步必须由手完成，**动作本身就是那个概念**（搬是归类，推是经过，拧是调参数）。不动手，旁白不往下讲。
- 一屏只有一处琥珀色：“现在看这里 / 现在碰这里”。
- 术语照讲，先用人话讲明白，再给名字。

## 流程

1. 写 `WORLD.md` 课纲（4–8 节，每节一个动作，写上这堂课发生在什么地方）、`SCRIPT.md` 台词表。
2. 写章节代码，`Course.cs` 排顺序，按课做背景（`Look`、`Scenery`）。
3. `python3 tools/world.py check`：台词表、代码、录音三方核对（key 重复、字幕不一致、缺录音）。
4. `tools/autoplay.sh`：在打开的 Unity 编辑器里自动试玩整堂课（等手的地方用模拟手靠近、虚影手示范，再自动跳过；3 倍速，静音；有 cue 的等待多截 `_near`、`_ghost` 两张），每句旁白截一张图到 `Builds/autoplay/`，最后给出 `report.json` 和控制台错误。**看截图**：字幕有没有压住要碰的东西、东西是不是在伸手范围、一屏是不是只有一处琥珀。
5. 配音：`python3 tools/world.py lines` 生成 `audio-src/lines.json` 和每章一份 Seed Audio 1.5 提示词（`audio-src/prompt_<章>.txt`）。每章一次生成整段（句间留两秒），第一章定下音色后，截一句做 `audio-src/voice_ref.wav`，后面每章都带它当参考音频，全程一个声音。生成会花积分，先问作者。
6. 切分：`python3 tools/split_narration.py audio-src/ch<N>.wav <N>` 按停顿切成每句一个文件，用 whisper 核对念得对不对，并统一到 -16 LUFS（`tools/normalize_narration.py`）。
7. `tools/deploy.sh`：编译 → 搭场景 → 打包 → 装进头显 → 启动。头显要开发者模式、USB 连上、`adb devices` 能看到；每次启动在头显里确认一下安全边界。

## 坑

- 字体是一张静态图集，只含脚本里出现过的字（WorldSetup 每次扫描 `Scripts/` 重烤）。字幕、标签里用到的字必须写在脚本里，从外部文件读进来的字会显示成方块。
- 字幕材质、底板材质是 WorldSetup 生成的 Resources 资源；改了 Shader 后重跑 WorldSetup。
- 改完代码先 `unity recompile`；编辑器正在 Play 时别改代码。
