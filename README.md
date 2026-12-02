# PICO Lab · PICO 世界工坊（dsh-pico-lab）

DeepSeek Harness 插件：在对话里一句话搭出一个**能走进去的世界**——在 PICO 头显里上的一堂十分钟互动课，然后装进头显。

一堂课一章一章往下走：纪录片式的旁白引导视线，每一章的关键一步由你的手完成（碰、捏、搬、推、拧），动作本身就是那个概念。框架、部署、自动试玩、字体烘焙、旁白切分和响度统一都是现成的；**一堂新课 = 新的章节代码 + 新的台词表 + 旁白录音**。

自带完整示例《走进大模型》：开场 + 11 章，给大学文科生讲大模型是怎么工作的（语料、切词、向量、方向、位置、注意力、层、输出、生成、训练、全景），59 句旁白都已配好（含开场 2 句）。

## 装

DSH 里 **插件 → 安装第三方插件**，填 `dsh-pico-lab`，重启 DSH。装好后直接在对话里说：

> 帮我做一堂能在 PICO 头显里上的互动课，讲光合作用，给初中生。

Agent 会：查依赖、缺什么引导装什么 → 从模板生成 Unity 工程 → 在 Unity 里打开 → 写章节和台词 → 自动试玩、看截图、改 → 配音（先问你，花积分）→ 装进头显。

也可以不用对话：侧栏点 **PICO Lab**——

- **第一屏只有一句话**：“你想让人走进去学什么？”打一句，比如“给初中生讲光合作用”，回车就生成世界，并马上交给 Agent 按这句话写整堂课：直入主题，没有“教你怎么用”的起步章节；背景按这堂课专门做（比如四季是一片原野和一棵随季节变色的树）。课名、给谁上、英文名都从这句话里自动取，生成后在侧栏 **属性** 里能改。环境缺东西时只占一行（“这台电脑还差 1 样 · 一键补齐”），点“查看”才看明细。
- **世界页围着一个循环转**：戴上头显看 → 回来在页面里说哪里要改 → Agent 改 → 自动装回头显 → 再戴上看。
  - **中间就是和 Agent 的对话**（这个世界自己的一段 DSH 会话，第一次发消息时创建，记在 `world.json` 里，工作目录就是世界目录）。不用复制粘贴到别处；Agent 要做花钱或动设备的事，会在这里等你点“同意”。右上角“在完整对话里打开”可以去 DSH 的对话页看同一段对话。
  - **标题下面一条横向进度**：准备 Unity → 写课 → 配音 → 试玩自检 → 头显。它自己往下走：建好世界自动打开 Unity（第一次要下载 SDK、导入资源），打开好了自动在电脑上把课走一遍；课改过、停手 40 秒后自动再走一遍；走通了自动打包，正好连着一台头显就装进去并启动，没连头显就只打出安装包。哪一步出了问题才变红，点开看原因、重试，或“让 Agent 看看”（把日志发进对话）。配音从不自动做。
  - **头显状态一直在进度条右端**：连着几台、什么时候装的、装的是哪一版。点开有“改完自动装进头显”的开关（默认开）、“现在装”“只打包”“在访达中显示”。还没写的课不会往头显里装；受保护的包名永远不装。
  - **右边可收起的侧栏是辅助**：**预演**（把电脑上试玩的画面按顺序放一遍，有录音的同时放录音，可暂停、拖进度、按章跳；还没画面的句子先放字幕和旁白）、**课程**（每章每句旁白，点一句预演就跳过去）、**属性**（课名、给谁上、一句话、英文名、包名、安装包另存到哪）。
  - 示例《走进大模型》随包带了前三章的试玩画面（`examples/llm-lesson/preview`），一打开就能在预演里看；真的试玩过之后换成你自己的。

写课本身（章节代码和台词）由 Agent 来做，在页面里的对话或 DSH 的对话里说都行。

需要 DSH 0.2.2 以上、macOS（Apple 芯片），一台 PICO 头显（开发者模式，USB 连电脑）。

## 依赖（插件会逐项检查，能装的问过你再装）

| 依赖 | 用来 | 怎么装 |
|---|---|---|
| Homebrew | 装下面几样 | 要你自己在终端里装（会要开机密码） |
| git | Unity 从 GitHub 取 PICO XR SDK | `xcode-select --install`（你自己点） |
| Unity 命令行 `unity` | 装编辑器、打开工程、编译、试玩、打包 | 插件代装：`curl -fsSL https://unity.com/install.sh \| bash` |
| Unity 编辑器 6000.3.29f1 + Android 模块 | 这套框架就在这个版本上做的 | 插件代装：`unity install 6000.3.29f1 -m android`（约 8 GB）；第一次要用 Unity 账号登录、领取免费的个人版许可（你自己） |
| PICO XR SDK | 头显、手部追踪 | 工程第一次打开时 Unity 自动从 GitHub 取；取不到会提示你检查网络 |
| adb | 装进头显 | 插件代装：`brew install --cask android-platform-tools`（Unity 的 Android 模块也自带） |
| ffmpeg | 旁白切分、响度 | 插件代装：`brew install ffmpeg` |
| Python 3 + numpy | 台词表、音效合成、音频测量 | numpy 装在插件自己的目录里，不动系统 Python |
| whisper.cpp + 模型（可选） | 切完旁白自动听一遍核对 | 插件代装：`brew install whisper-cpp`，模型约 550 MB |

## 配音

旁白用字节 Seed Audio 1.5（经 LibTV，花 LibLib 积分）。插件按台词表给每章写好一段提示词（纪录片旁白、同一个参考音色、句间两秒停顿）；有 DSH 创作台插件（`creation_generate`）时 Agent 用它生成，**花积分前一定先问你**；没有就请你在 LibTV 网页上生成、把文件给它。整章音频回来后自动按停顿切成每句一个文件、用 whisper 核对、统一到 -16 LUFS。没有配音时课也能跑：字幕按字数停留。

## 工具

| 工具 | 做什么 |
|---|---|
| `pico_world_setup` | 查依赖 / 装一个依赖 |
| `pico_world_create` | 从模板生成世界（`starter` 只有开场骨架、背景按课名猜主题，`llm-lesson` 完整示例） |
| `pico_world_list` | 已有的世界和连着的头显 |
| `pico_world_check` | 台词表、代码、录音三方核对；SDK、编辑器状态 |
| `pico_world_open` | 在 Unity 里打开 |
| `pico_world_autoplay` | 编辑器里自动试玩整堂课，出报告和每句一张截图 |
| `pico_world_voice` | 配音提示词 / 切分整章旁白 / 响度统一 / 重新合成音效 |
| `pico_world_deploy` | 打 APK、装进头显、启动 |
| `pico_world_jobs` | 看后台任务（安装、打开、试玩、打包） |

命令行（给 Claude Code / Codex 用）：`pico-lab <工具> '<JSON>'`（或 `node bin/cli.mjs`），如 `node bin/cli.mjs create '{"title":"光合作用","slug":"photosynthesis"}'`。

## 世界长什么样

每个世界是一个独立的 Unity 工程（默认在 `~/PICO-Worlds/<slug>`）。写课先读工程里的 `AUTHORING.md`（框架用法、课的调性、流程）和 `ART.md`（美术规范）。

```
WORLD.md          课纲
SCRIPT.md         台词表（每句旁白一行，唯一来源）
world.json        课名、包名
Assets/PicoWorld/Scripts/Course/   Course.cs（章节顺序）+ 每章一个类
Assets/PicoWorld/Scripts/Core/     框架：Lesson、Art、手、可交互物、背景
Assets/PicoWorld/Editor/WorldSetup.cs   一键搭场景
tools/            autoplay.sh、deploy.sh、world.py、split_narration.py、normalize_narration.py、make_sfx.py …
```

## 开发

```bash
pnpm install && pnpm build && npm test
```

测试用独立的 DSH：`DSH_HOME=~/.dsh-pico-world-test dsh pw-headless "…"`，不要在 `~/.dsh` 上起第二个 DSH。`scripts/extract-template.py` 是当初从《走进大模型》工程抽模板的一次性脚本，模板之后手改过，重跑要 `--force`。

字体、示例音色等第三方素材见 `NOTICE.md`。

## 许可

[PolyForm Noncommercial 1.0.0](LICENSE.md)：除商业用途外，可以随意使用、修改、分享。
