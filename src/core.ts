/** PICO 世界工坊的本体：依赖检查与安装、从模板生成世界、在 Unity 编辑器里试玩、配音切分、部署。DSH 工具和命令行共用。 */
import { spawn, execFile, execFileSync } from 'node:child_process'
import { cpSync, createWriteStream, existsSync, mkdirSync, readdirSync, readFileSync, renameSync, statSync, writeFileSync } from 'node:fs'
import { homedir } from 'node:os'
import { basename, dirname, isAbsolute, join, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'
import { promisify } from 'node:util'

const run = promisify(execFile)
export const PKG_ROOT = resolve(dirname(fileURLToPath(import.meta.url)), '..')
export const TEMPLATE = join(PKG_ROOT, 'template')
export const EXAMPLES = join(PKG_ROOT, 'examples')
export const UNITY_VERSION = '6000.3.29f1'
export const HOME = homedir()
/** 别人还在用的世界：从这里永远不往头显上覆盖它们。 */
export const PROTECTED_PACKAGES = ['com.cyberzen.llmworld']

export interface Options { worldsDir: string; dataDir: string }
export const defaults = (): Options => ({ worldsDir: join(HOME, 'PICO-Worlds'), dataDir: join(HOME, '.dsh', 'pico-lab') })

// ---------------------------------------------------------------- helpers

const PATH = [join(HOME, '.unity', 'bin'), '/opt/homebrew/bin', '/usr/local/bin', '/usr/bin', '/bin', '/usr/sbin', '/sbin'].join(':')
export const env = (extra: Record<string, string> = {}) => ({ ...process.env, PATH: `${PATH}:${process.env.PATH ?? ''}`, ...extra })

async function which(bin: string): Promise<string | undefined> {
  try { const { stdout } = await run('/usr/bin/which', [bin], { env: env() }); return stdout.trim() || undefined } catch { return undefined }
}
async function out(bin: string, args: string[], timeout = 20_000): Promise<string | undefined> {
  try { const { stdout, stderr } = await run(bin, args, { timeout, env: env(), maxBuffer: 16 << 20 }); return (stdout || stderr).trim() } catch (e: any) { return e?.stdout?.trim() || undefined }
}
const first = (s?: string) => s?.split('\n')[0]?.trim()

// ---------------------------------------------------------------- jobs (long-running commands)

export interface Job { id: string; title: string; cmd: string; cwd: string; log: string; state: 'running' | 'done' | 'failed'; code?: number; started: string; ended?: string; after?: () => any; result?: any }
const jobs = new Map<string, Job>()
let seq = 0

export function startJob(o: Options, title: string, cmd: string, cwd: string, after?: () => any): Job {
  const id = `${Date.now().toString(36)}${(++seq).toString(36)}`
  mkdirSync(join(o.dataDir, 'logs'), { recursive: true })
  const log = join(o.dataDir, 'logs', `${id}.log`)
  const j: Job = { id, title, cmd, cwd, log, state: 'running', started: new Date().toISOString(), after }
  const f = createWriteStream(log)
  f.write(`$ ${cmd}\n`)
  const p = spawn('/bin/zsh', ['-c', cmd], { cwd, env: env(), stdio: ['ignore', 'pipe', 'pipe'] })
  p.stdout.pipe(f, { end: false }); p.stderr.pipe(f, { end: false })
  p.on('close', code => {
    j.code = code ?? -1; j.state = code === 0 ? 'done' : 'failed'; j.ended = new Date().toISOString()
    try { if (j.after) j.result = j.after() } catch (e) { j.result = { error: (e as Error).message } }
    f.end()
  })
  jobs.set(id, j)
  return j
}

export function tail(path: string, lines = 40): string {
  try { const t = readFileSync(path, 'utf8').split('\n'); return t.slice(-lines).join('\n') } catch { return '' }
}

export async function waitJobs(ids: string[] | undefined, seconds = 0, lines = 40) {
  const list = (ids?.length ? ids.map(i => { const j = jobs.get(i); if (!j) throw new Error(`没有任务 ${i}（插件重启后旧任务只剩日志）`); return j }) : [...jobs.values()].slice(-10))
  const end = Date.now() + Math.min(seconds, 600) * 1000
  while (Date.now() < end && list.some(j => j.state === 'running')) await new Promise(r => setTimeout(r, 1000))
  return list.map(j => ({ id: j.id, title: j.title, state: j.state, code: j.code, started: j.started, ended: j.ended, log: j.log, output: tail(j.log, lines), result: j.result }))
}

// ---------------------------------------------------------------- dependencies

export interface Dep { id: string; name: string; ok: boolean; required: boolean; found?: string; why: string; install?: string; manual?: string; note?: string }

/** Unity 自带的 adb：装了 Android 模块就有。 */
const unityApp = (v = UNITY_VERSION) => `/Applications/Unity/Hub/Editor/${v}/Unity.app`
const unityAdb = () => join(unityApp(), 'Contents/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb')
export const pythonBin = (o: Options) => join(o.dataDir, 'py', 'bin', 'python3')
export const WHISPER_MODEL = join(HOME, '.dsh', 'live', 'models', 'ggml-large-v3-turbo-q5_0.bin')

export async function checkDeps(o: Options): Promise<{ ok: boolean; deps: Dep[]; next?: string }> {
  const deps: Dep[] = []
  const brew = await which('brew')
  deps.push({ id: 'brew', name: 'Homebrew', ok: !!brew, required: true, found: brew, why: '装 ffmpeg、adb、whisper 用的包管理器',
    manual: '在“终端”里运行（会要电脑开机密码，要你自己输）：/bin/bash -c "$(curl -fsSL https://raw.githubusercontent.com/Homebrew/install/HEAD/install.sh)"' })
  const git = await which('git')
  deps.push({ id: 'git', name: 'git', ok: !!git && !!(await out('git', ['--version'])), required: true, found: git, why: 'Unity 从 GitHub 取 PICO XR SDK', manual: '在“终端”里运行 xcode-select --install，按提示装命令行工具' })
  const unityCli = existsSync(join(HOME, '.unity', 'bin', 'unity')) ? join(HOME, '.unity', 'bin', 'unity') : await which('unity')
  deps.push({ id: 'unity-cli', name: 'Unity 命令行（unity）', ok: !!unityCli, required: true, found: unityCli, why: '安装编辑器、打开工程、在编辑器里编译、试玩、打包',
    install: 'curl -fsSL https://unity.com/install.sh | bash' })
  let editor: Dep = { id: 'unity-editor', name: `Unity 编辑器 ${UNITY_VERSION}（含 Android 模块）`, ok: false, required: true, why: '这套框架就是在这个版本上做的，PICO XR SDK 也按它测过',
    install: `unity install ${UNITY_VERSION} -m android --non-interactive`, note: '约 8 GB 下载；第一次用 Unity 还要用 Unity 账号登录并领取免费的个人版许可（unity license）' }
  if (unityCli) {
    const j = await out(unityCli, ['editors', '--installed', '--format', 'json', '--no-banner'])
    try {
      const it = (JSON.parse(j ?? '{}').data?.items ?? []).find((e: any) => e.version === UNITY_VERSION)
      if (it) {
        const android = (it.moduleNames ?? []).includes('Android')
        editor = { ...editor, ok: android, found: it.location, ...(android ? {} : { name: `Unity ${UNITY_VERSION} 的 Android 模块`, install: `unity install-modules -e ${UNITY_VERSION} -m android --non-interactive` }) }
      }
    } catch {}
  } else if (existsSync(unityApp())) editor = { ...editor, ok: existsSync(join(unityApp(), 'Contents/PlaybackEngines/AndroidPlayer')), found: unityApp() }
  deps.push(editor)
  if (unityCli && editor.ok) {
    const lic = await out(unityCli, ['license', '--no-banner', '--format', 'json'], 30_000)
    let has: boolean | undefined
    try { const d = JSON.parse(lic ?? ''); const items = d.data?.items ?? d.data ?? []; has = Array.isArray(items) ? items.length > 0 : undefined } catch {}
    if (has === false) deps.push({ id: 'unity-license', name: 'Unity 许可', ok: false, required: true, why: '没有许可编辑器打不开', manual: '打开 Unity Hub，用 Unity 账号登录，在“许可证”里领取免费的 Personal 许可；或在终端运行 unity license 按提示操作' })
  }
  const adb = (await which('adb')) ?? (existsSync(unityAdb()) ? unityAdb() : undefined)
  deps.push({ id: 'adb', name: 'adb', ok: !!adb, required: true, found: adb, why: '把世界装进头显、启动、看日志', install: 'brew install --cask android-platform-tools', note: '装了 Unity 的 Android 模块也自带一份' })
  const ffmpeg = await which('ffmpeg')
  deps.push({ id: 'ffmpeg', name: 'ffmpeg', ok: !!ffmpeg, required: true, found: ffmpeg, why: '旁白切分、响度统一到 -16 LUFS、格式转换', install: 'brew install ffmpeg' })
  const py = await which('python3')
  const venv = pythonBin(o)
  const numpy = existsSync(venv) && !!(await out(venv, ['-c', 'import numpy;print(numpy.__version__)']))
  deps.push({ id: 'python', name: 'Python 3', ok: !!py, required: true, found: py, why: '台词表、旁白切分和响度工具', install: 'brew install python' })
  deps.push({ id: 'numpy', name: 'Python numpy（插件自己的环境）', ok: numpy, required: true, found: numpy ? venv : undefined, why: '合成音效和环境声、测量音频',
    install: `python3 -m venv "${join(o.dataDir, 'py')}" && "${venv}" -m pip install --quiet numpy`, note: '装在插件自己的目录里，不动系统 Python' })
  const whisper = await which('whisper-cli')
  deps.push({ id: 'whisper', name: 'whisper.cpp（可选）', ok: !!whisper, required: false, found: whisper, why: '切分旁白后自动听一遍，核对念得对不对', install: 'brew install whisper-cpp' })
  deps.push({ id: 'whisper-model', name: 'whisper 模型（可选，约 550 MB）', ok: existsSync(WHISPER_MODEL), required: false, found: existsSync(WHISPER_MODEL) ? WHISPER_MODEL : undefined, why: '同上',
    install: `mkdir -p "${dirname(WHISPER_MODEL)}" && curl -fL -o "${WHISPER_MODEL}.part" https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-large-v3-turbo-q5_0.bin && mv "${WHISPER_MODEL}.part" "${WHISPER_MODEL}"` })
  const missing = deps.filter(d => d.required && !d.ok)
  return { ok: !missing.length, deps, ...(missing.length ? { next: `缺 ${missing.map(d => d.name).join('、')}。按顺序装：${missing.map(d => d.install ? `${d.id}（pico_world_setup action=install dep=${d.id}）` : `${d.id}（要用户自己做：${d.manual}）`).join('；')}` } : {}) }
}

export async function installDep(o: Options, id: string): Promise<Job> {
  const { deps } = await checkDeps(o)
  const d = deps.find(x => x.id === id)
  if (!d) throw new Error(`没有依赖 ${id}，可选：${deps.map(x => x.id).join('、')}`)
  if (d.ok) throw new Error(`${d.name} 已经装好了（${d.found ?? ''}）`)
  if (!d.install) throw new Error(`${d.name} 要用户自己装：${d.manual}`)
  if (['adb', 'ffmpeg', 'whisper', 'python'].includes(id) && !deps.find(x => x.id === 'brew')?.ok) throw new Error('先装 Homebrew（要用户自己在终端里装，会要开机密码）')
  return startJob(o, `安装 ${d.name}`, d.install, HOME)
}

// ---------------------------------------------------------------- worlds

export interface WorldInfo { slug: string; title: string; dir: string; packageId: string; from: string; created: string; voice?: string; audience?: string; pitch?: string }

export function resolveWorld(o: Options, w: string): string {
  const dir = isAbsolute(w) ? w : w.startsWith('~/') ? join(HOME, w.slice(2)) : join(o.worldsDir, w)
  if (!existsSync(join(dir, 'world.json'))) throw new Error(`${dir} 不是一个世界（没有 world.json）。pico_world_list 看有哪些`)
  return dir
}
export const readWorld = (dir: string): WorldInfo => ({ ...JSON.parse(readFileSync(join(dir, 'world.json'), 'utf8')), dir })

export function listWorlds(o: Options) {
  if (!existsSync(o.worldsDir)) return { worldsDir: o.worldsDir, worlds: [] }
  const worlds = readdirSync(o.worldsDir).map(n => join(o.worldsDir, n)).filter(d => existsSync(join(d, 'world.json'))).map(d => {
    const w = readWorld(d)
    return { ...w, opened: existsSync(join(d, 'Library')), apk: existsSync(join(d, 'Builds', `${w.slug}.apk`)) }
  })
  return { worldsDir: o.worldsDir, worlds }
}

export const EXAMPLE_IDS = ['starter', 'llm-lesson'] as const
export interface CreateArgs { title: string; slug: string; from?: (typeof EXAMPLE_IDS)[number]; audience?: string; pitch?: string; packageId?: string; company?: string; dir?: string }

export function createWorld(o: Options, a: CreateArgs) {
  const slug = String(a.slug ?? '').trim().toLowerCase()
  if (!/^[a-z][a-z0-9-]{1,39}$/.test(slug)) throw new Error('slug 用英文小写字母、数字和连字符，字母开头，2–40 个字符（如 photosynthesis、tang-poetry）')
  const title = String(a.title ?? '').trim()
  if (!title) throw new Error('要有课名 title')
  const from = a.from ?? 'starter'
  if (!EXAMPLE_IDS.includes(from)) throw new Error(`from 只能是 ${EXAMPLE_IDS.join(' / ')}`)
  const packageId = a.packageId ?? `com.picoworld.${slug.replace(/-/g, '')}`
  if (!/^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*){2,}$/.test(packageId)) throw new Error(`包名 ${packageId} 不合规（如 com.yourname.lesson）`)
  if (PROTECTED_PACKAGES.includes(packageId)) throw new Error(`包名 ${packageId} 是别的世界在用的，换一个`)
  const dir = a.dir ? resolve(a.dir) : join(o.worldsDir, slug)
  if (existsSync(dir) && readdirSync(dir).length) throw new Error(`${dir} 已经存在且不是空的`)
  mkdirSync(dir, { recursive: true })

  cpSync(join(TEMPLATE, 'unity'), dir, { recursive: true })
  // npm drops files named .gitignore from packages, so the template ships it as gitignore
  if (existsSync(join(dir, 'gitignore'))) renameSync(join(dir, 'gitignore'), join(dir, '.gitignore'))
  const course = join(dir, 'Assets/PicoWorld/Scripts/Course')
  mkdirSync(course, { recursive: true })
  const sub = (s: string) => s.replaceAll('__TITLE__', title).replaceAll('__AUDIENCE__', a.audience ?? '（写清楚：谁来上这堂课，他们已经知道什么）').replaceAll('__PITCH__', a.pitch ?? '（这堂课让人真正弄懂的那一件事）')
  if (from === 'starter') {
    for (const f of readdirSync(join(TEMPLATE, 'starter/Course'))) writeFileSync(join(course, f), sub(readFileSync(join(TEMPLATE, 'starter/Course', f), 'utf8')))
    for (const f of ['SCRIPT.md', 'WORLD.md']) writeFileSync(join(dir, f), sub(readFileSync(join(TEMPLATE, 'starter', f), 'utf8')))
  } else {
    const ex = join(EXAMPLES, from)
    cpSync(join(ex, 'Course'), course, { recursive: true })
    cpSync(join(ex, 'Narration'), join(dir, 'Assets/PicoWorld/Resources/Narration'), { recursive: true })
    cpSync(join(ex, 'audio-src'), join(dir, 'audio-src'), { recursive: true })
    cpSync(join(ex, 'SCRIPT.md'), join(dir, 'SCRIPT.md'))
    cpSync(join(ex, 'LESSON.md'), join(dir, 'WORLD.md'))
    if (existsSync(join(ex, 'ART.md'))) cpSync(join(ex, 'ART.md'), join(dir, 'ART.md'))
    const cs = join(course, 'Course.cs')
    writeFileSync(cs, readFileSync(cs, 'utf8').replace(/public const string Title = "[^"]*";/, `public const string Title = ${JSON.stringify(title)};`))
  }
  // Unity 工程设置：产品名、公司、包名
  const ps = join(dir, 'ProjectSettings/ProjectSettings.asset')
  const esc = (s: string) => `"${[...s].map(c => c.charCodeAt(0) < 128 ? c : `\\u${c.charCodeAt(0).toString(16).toUpperCase().padStart(4, '0')}`).join('').replace(/"/g, '\\"')}"`
  writeFileSync(ps, readFileSync(ps, 'utf8').replace('__PRODUCT_NAME__', esc(title)).replace('__COMPANY__', esc(a.company ?? 'PICO World')).replace('__PACKAGE_ID__', packageId))
  const info: Omit<WorldInfo, 'dir'> = { slug, title, packageId, from, created: new Date().toISOString(), ...(a.audience ? { audience: a.audience } : {}), ...(a.pitch ? { pitch: a.pitch } : {}) }
  writeFileSync(join(dir, 'world.json'), JSON.stringify(info, null, 2) + '\n')
  return { ...info, dir, next: '下一步：pico_world_open 在 Unity 里打开（第一次要下载 PICO XR SDK、导入资源，十来分钟），然后 pico_world_autoplay 自动试玩。写课先读世界里的 AUTHORING.md。' }
}

// ---------------------------------------------------------------- unity editor

export async function editorFor(dir: string): Promise<{ port: number; state: string; pid: number } | undefined> {
  const s = await out('unity', ['status', '--format', 'json', '--no-banner'], 20_000)
  try {
    const d = JSON.parse(s ?? '{}'); const items = d.data?.items ?? d.data ?? d.items ?? []
    const it = items.find((e: any) => resolve(e.project ?? e.projectPath ?? '') === resolve(dir))
    return it ? { port: it.port, state: it.state, pid: it.pid } : undefined
  } catch { return undefined }
}

export function openWorld(o: Options, dir: string): Job {
  // --until-ready：编辑器能接命令了才返回；第一次打开要从 GitHub 取 PICO XR SDK、导入全部资源
  return startJob(o, `在 Unity 里打开 ${basename(dir)}`, `unity open "${dir}" --build-target Android --until-ready --timeout 3600 --no-banner && echo "== ready" && unity status --no-banner`, dir,
    () => ({ sdk: sdkStatus(dir) }))
}

export function sdkStatus(dir: string) {
  const lock = join(dir, 'Packages', 'packages-lock.json')
  let version: string | undefined
  try { version = JSON.parse(readFileSync(lock, 'utf8')).dependencies?.['com.bytedance.pico.xr']?.hash } catch {}
  const cache = join(dir, 'Library', 'PackageCache')
  const inCache = existsSync(cache) && readdirSync(cache).some(n => n.startsWith('com.bytedance.pico.xr@'))
  return { ok: inCache, lockedCommit: version, note: inCache ? undefined : '还没取到 PICO XR SDK：工程第一次在 Unity 里打开时会从 GitHub（github.com/Pico-Developer/PICO-Unity-SDK）自动取。取不到多半是连不上 GitHub，检查网络或代理后重开工程。' }
}

export function autoplay(o: Options, dir: string, timeout = 900): Job {
  return startJob(o, `自动试玩 ${basename(dir)}`, `zsh tools/autoplay.sh ${Math.max(60, Math.min(3600, timeout))}`, dir, () => autoplayResult(dir))
}
export function autoplayResult(dir: string) {
  const d = join(dir, 'Builds', 'autoplay')
  const shots = existsSync(d) ? readdirSync(d).filter(n => n.endsWith('.png')).sort().map(n => join(d, n)) : []
  let report: any
  try { report = JSON.parse(readFileSync(join(d, 'report.json'), 'utf8')) } catch {}
  return report ? { finished: report.finished, seconds: Math.round(report.seconds), chapters: report.chapters, linesWithoutAudio: report.lines.filter((l: any) => !l.audio).map((l: any) => l.key), skippedWaits: report.skippedWaits, screenshots: shots } : { finished: false, screenshots: shots }
}

export function deploy(o: Options, dir: string, buildOnly = false, serial?: string): Job {
  const w = readWorld(dir)
  if (PROTECTED_PACKAGES.includes(w.packageId)) throw new Error(`包名 ${w.packageId} 受保护，不能从这里装进头显`)
  return startJob(o, `${buildOnly ? '打包' : '部署'} ${w.slug}`, `zsh tools/deploy.sh${buildOnly ? ' --build-only' : ''}${serial ? ` --serial ${JSON.stringify(serial)}` : ''}`, dir,
    () => ({ apk: existsSync(join(dir, 'Builds', `${w.slug}.apk`)) ? join(dir, 'Builds', `${w.slug}.apk`) : undefined }))
}

export async function devices() {
  const adb = (await which('adb')) ?? (existsSync(unityAdb()) ? unityAdb() : undefined)
  if (!adb) return { adb: undefined, devices: [] }
  const s = await out(adb, ['devices', '-l']) ?? ''
  return { adb, devices: s.split('\n').slice(1).filter(l => l.trim()).map(l => { const [serial, state] = l.trim().split(/\s+/); return { serial, state } }) }   // adb's model/product fields are left out on purpose
}

// ---------------------------------------------------------------- script and voice

async function py(o: Options, dir: string, args: string[], timeout = 120_000) {
  const bin = existsSync(pythonBin(o)) ? pythonBin(o) : 'python3'
  try {
    const { stdout, stderr } = await run(bin, args, { cwd: dir, timeout, env: env({ PYTHONDONTWRITEBYTECODE: '1', ...(existsSync(WHISPER_MODEL) ? { WHISPER_MODEL } : {}) }), maxBuffer: 32 << 20 })
    return { ok: true, stdout, stderr }
  } catch (e: any) { return { ok: false, stdout: e.stdout ?? '', stderr: e.stderr ?? e.message, code: e.code } }
}
const asJson = (s: string) => { try { return JSON.parse(s) } catch { return s.trim() } }

export async function checkWorld(o: Options, dir: string) {
  const r = await py(o, dir, ['tools/world.py', 'check'])
  return { world: readWorld(dir), check: asJson(r.stdout), ...(r.stderr.trim() ? { stderr: r.stderr.trim().slice(-2000) } : {}), sdk: sdkStatus(dir), editor: await editorFor(dir) }
}

export async function voicePrompts(o: Options, dir: string) {
  const r = await py(o, dir, ['tools/world.py', 'lines'])
  if (!r.ok) throw new Error(r.stderr.trim().slice(-1500))
  const res = asJson(r.stdout)
  const prompts = (res.prompts as string[]).map(p => {
    const id = /prompt_(\w+)\.txt$/.exec(p)?.[1] ?? ''
    return { chapter: /^\d+$/.test(id) ? Number(id) : id, file: p, prompt: readFileSync(p, 'utf8'), saveTakeAs: join(dir, 'audio-src', /^\d+$/.test(id) ? `ch${id}.wav` : `${id}.wav`) }
  })
  return { ...res, prompts }
}

export async function splitTake(o: Options, dir: string, take: string, chapter: number | string, cuts?: string) {
  const src = isAbsolute(take) ? take : join(dir, take)
  if (!existsSync(src)) throw new Error(`没有文件 ${src}`)
  let wav = src
  if (!/\.wav$/i.test(src)) { // 生成结果可能是 mp3：先转成 wav 放进 audio-src
    wav = join(dir, 'audio-src', /^\d+$/.test(String(chapter)) ? `ch${chapter}.wav` : `${chapter}.wav`)
    mkdirSync(dirname(wav), { recursive: true })
    await run('ffmpeg', ['-loglevel', 'error', '-y', '-i', src, '-ar', '44100', '-ac', '1', wav], { env: env() })
  }
  const r = await py(o, dir, ['tools/split_narration.py', wav, String(chapter), ...(cuts ? ['--cuts', cuts] : [])], 900_000)
  return { ok: r.ok, take: wav, output: (r.stdout + r.stderr).trim().slice(-6000), next: r.ok ? '看每句的分数：低于 0.8 的听一下或换个 cuts 重切；都好就 pico_world_autoplay 再跑一遍' : '停顿不够时用 cuts 手动给切点（秒，如 10.39-11.52,15.73-17.64）' }
}

export async function normalize(o: Options, dir: string) {
  const r = await py(o, dir, ['tools/normalize_narration.py'], 600_000)
  return { ok: r.ok, output: (r.stdout + r.stderr).trim().slice(-6000) }
}

export async function makeSfx(o: Options, dir: string) {
  if (!existsSync(pythonBin(o))) throw new Error('要先装 numpy：pico_world_setup action=install dep=numpy')
  const r = await py(o, dir, ['tools/make_sfx.py'], 300_000)
  return { ok: r.ok, output: (r.stdout + r.stderr).trim().slice(-3000) }
}

export function exists(p: string) { try { statSync(p); return true } catch { return false } }

export async function scriptStatus(o: Options, dir: string) {
  const r = await py(o, dir, ['tools/world.py', 'status'])
  return r.ok ? asJson(r.stdout) : { error: r.stderr.trim().slice(-800) }
}

/** Everything the page shows for one world. */
export async function worldView(o: Options, dir: string) {
  const [check, script, editor] = await Promise.all([py(o, dir, ['tools/world.py', 'check']).then(r => asJson(r.stdout)), scriptStatus(o, dir), editorFor(dir)])
  const w = readWorld(dir)
  const apk = join(dir, 'Builds', `${w.slug}.apk`)
  return { world: w, check, script, editor, sdk: sdkStatus(dir), autoplay: autoplayResult(dir), apk: existsSync(apk) ? { path: apk, at: statSync(apk).mtime.toISOString() } : undefined,
    running: [...jobs.values()].filter(j => j.cwd === dir && j.state === 'running').map(j => ({ id: j.id, title: j.title, started: j.started })),
    pitch: w.pitch ?? worldMdField(dir, '一句话'), locked: existsSync(join(dir, 'Library')) || !!editor }
}

export function narrationFile(dir: string, key: string): string | undefined {
  for (const ext of ['.wav', '.mp3', '.ogg']) { const p = join(dir, 'Assets/PicoWorld/Resources/Narration', key + ext); if (existsSync(p)) return p }
}

// ---------------------------------------------------------------- the page: one sentence in, a world out; details edited afterwards

const worldMdField = (dir: string, label: string): string | undefined => {
  try { const m = new RegExp(`^\\*\\*${label}\\*\\*：(.*)$`, 'm').exec(readFileSync(join(dir, 'WORLD.md'), 'utf8')); const v = m?.[1].trim(); return v && !v.startsWith('（') ? v : undefined } catch { return undefined }
}

/** 一句话里取出课名、对象、一句话：「给初中生讲光合作用，植物怎样把光变成糖」→ 光合作用 / 初中生 / 植物怎样把光变成糖。 */
export function parseIdea(text: string): { title: string; audience?: string; pitch?: string } {
  const t = String(text ?? '').replace(/\s+/g, ' ').trim().replace(/[。.！!？?，,；;、\s]+$/, '')
  if (!t) throw new Error('先写一句话：想让人走进去学什么')
  let rest = t, audience: string | undefined
  const who = /(?:给|面向|为)([^，,。；;：:\s]{1,12}?)(?:讲解|讲讲|讲一讲|讲|上一堂|上一节|上|介绍|解释|科普|看|学|做|准备|的)/.exec(t)
    ?? /让([^，,。；;：:\s]{1,12}?)(?:走进|理解|明白|学会|知道|看懂|弄懂|体验|了解|认识|感受|亲手)/.exec(t)
  if (who) { audience = who[1].replace(/^(一群|一些|我的|我们的)/, ''); rest = t.slice(who.index + who[0].length).replace(/^[\s，,：:]+/, '') || t }
  rest = rest.replace(/^(我想|想|帮我)?(做|搭|讲|来)?(一堂|一节|一个)?(关于|有关)/, '').replace(/^(一堂|一节)/, '')
  const parts = rest.split(/[，,。；;：:！!？?]|——|\s[-–—]\s/).map(x => x.trim()).filter(Boolean)
  let title = (parts[0] ?? rest).replace(/(的课程?|这堂课|课程)$/, '').trim() || rest
  if ([...title].length > 20) title = [...title].slice(0, 20).join('')
  const pitch = parts.slice(1).join('，') || (t !== title ? rest : undefined)
  return { title, ...(audience ? { audience } : {}), ...(pitch && pitch !== title ? { pitch } : {}) }
}

/** 课名 → 英文名（目录名）：汉字转拼音，其余留字母数字；重名时加序号。 */
export function suggestSlug(o: Options, title: string): string {
  let latin = ''
  try {
    latin = execFileSync('/usr/bin/osascript', ['-l', 'JavaScript', '-e', "function run(a){ObjC.import('Foundation');return $.NSString.stringWithString(a[0]).stringByApplyingTransformReverse('Any-Latin; Latin-ASCII',false).js}", title], { timeout: 5000, encoding: 'utf8' })
  } catch { latin = title }
  const words = latin.toLowerCase().replace(/[^a-z0-9]+/g, ' ').trim().split(' ').filter(Boolean)
  let slug = ''
  for (const w of words) { const n = slug ? `${slug}-${w}` : w; if (n.length > 28) break; slug = n }
  if (!/^[a-z]/.test(slug)) slug = slug ? `w-${slug}` : ''
  if (slug.length < 2) slug = `world-${Date.now().toString(36).slice(-5)}`
  let out = slug
  for (let i = 2; existsSync(join(o.worldsDir, out)); i++) out = `${slug}-${i}`
  return out
}

/** 页面上的新建：只要一句话（或点示例），其余自动得出。 */
export function createFromIdea(o: Options, a: { idea?: string; from?: (typeof EXAMPLE_IDS)[number] }) {
  if (a.from === 'llm-lesson' && !a.idea?.trim()) return createWorld(o, { title: '走进大模型', slug: suggestSlug(o, 'llm lesson'), from: 'llm-lesson' })
  const p = parseIdea(a.idea ?? '')
  return createWorld(o, { ...p, slug: suggestSlug(o, p.title), from: a.from ?? 'starter' })
}

/** 列表上的卡片：封面用最近一次试玩的截图。 */
export function worldCards(o: Options) {
  const { worldsDir, worlds } = listWorlds(o)
  return { worldsDir, worlds: worlds.map(w => {
    const d = join(w.dir, 'Builds', 'autoplay')
    const shots = existsSync(d) ? readdirSync(d).filter(n => n.endsWith('.png')).sort() : []
    const cover = shots.find(n => /_ghost\.png$/.test(n)) ?? shots.find(n => !/_title\d+\.png$/.test(n)) ?? shots[0]
    return { ...w, shots: shots.length, cover, pitch: w.pitch ?? worldMdField(w.dir, '一句话') }
  }).sort((a, b) => String(b.created).localeCompare(String(a.created))) }
}

export interface UpdateArgs { title?: string; audience?: string; pitch?: string; slug?: string; packageId?: string }
const edit = (p: string, f: (s: string) => string) => { if (!existsSync(p)) return; const s = readFileSync(p, 'utf8'), n = f(s); if (n !== s) writeFileSync(p, n) }
const unityEsc = (s: string) => `"${[...s].map(c => c.charCodeAt(0) < 128 ? c : `\\u${c.charCodeAt(0).toString(16).toUpperCase().padStart(4, '0')}`).join('').replace(/"/g, '\\"')}"`

/** 改世界的基本信息。课名、对象、一句话随时能改；英文名和包名牵动工程，只在还没在 Unity 里打开过时能改。 */
export function updateWorld(o: Options, dir: string, a: UpdateArgs) {
  const { dir: _d, ...w } = readWorld(dir)
  const old = { ...w }
  const text = (v: unknown, max: number) => String(v ?? '').replace(/[\r\n]+/g, ' ').trim().slice(0, max)
  if (a.title !== undefined) { const t = text(a.title, 40); if (!t) throw new Error('课名不能空着'); w.title = t }
  if (a.audience !== undefined) { const t = text(a.audience, 40); if (t) w.audience = t; else delete w.audience }
  if (a.pitch !== undefined) { const t = text(a.pitch, 120); if (t) w.pitch = t; else delete w.pitch }
  const slug = a.slug !== undefined ? String(a.slug).trim().toLowerCase() : w.slug
  let packageId = a.packageId !== undefined ? String(a.packageId).trim() : w.packageId
  if (slug !== w.slug && a.packageId === undefined && w.packageId === `com.picoworld.${w.slug.replace(/-/g, '')}`) packageId = `com.picoworld.${slug.replace(/-/g, '')}`
  let target = dir
  if (slug !== w.slug || packageId !== w.packageId) {
    if (existsSync(join(dir, 'Library'))) throw new Error('这个世界已经在 Unity 里打开过，英文名和包名不能再改')
    if ([...jobs.values()].some(j => j.cwd === dir && j.state === 'running')) throw new Error('有任务正在进行，等它结束再改')
    if (!/^[a-z][a-z0-9-]{1,39}$/.test(slug)) throw new Error('英文名用小写字母、数字和连字符，字母开头，2–40 个字符')
    if (!/^[a-z][a-z0-9_]*(\.[a-z][a-z0-9_]*){2,}$/.test(packageId)) throw new Error(`包名 ${packageId} 不合规（如 com.yourname.lesson）`)
    if (PROTECTED_PACKAGES.includes(packageId)) throw new Error(`包名 ${packageId} 是别的世界在用的，换一个`)
    if (slug !== w.slug) {
      if (basename(dir) !== w.slug) throw new Error('这个世界不在默认位置，英文名不能在这里改')
      target = join(dirname(dir), slug)
      if (existsSync(target)) throw new Error(`已经有一个叫 ${slug} 的世界`)
    }
  }
  if (w.title !== old.title) {
    edit(join(dir, 'Assets/PicoWorld/Scripts/Course/Course.cs'), s => s.replaceAll(JSON.stringify(old.title), JSON.stringify(w.title)))
    edit(join(dir, 'ProjectSettings/ProjectSettings.asset'), s => s.replace(/^( {2}productName: ).*$/m, (_m, k) => k + unityEsc(w.title)))
    edit(join(dir, 'WORLD.md'), s => s.replace(/^# .*$/m, l => l === `# ${old.title}` ? `# ${w.title}` : l))
    edit(join(dir, 'SCRIPT.md'), s => s.replace(/^# .*$/m, l => l === `# 旁白脚本 · ${old.title}` ? `# 旁白脚本 · ${w.title}` : l))
  }
  if (a.audience !== undefined && w.audience && w.audience !== old.audience) edit(join(dir, 'WORLD.md'), s => s.replace(/^(\*\*对象\*\*：).*$/m, (_m, k) => k + w.audience))
  if (a.pitch !== undefined && w.pitch && w.pitch !== old.pitch) edit(join(dir, 'WORLD.md'), s => s.replace(/^(\*\*一句话\*\*：).*$/m, (_m, k) => k + w.pitch))
  if (packageId !== w.packageId) { edit(join(dir, 'ProjectSettings/ProjectSettings.asset'), s => s.replace(/^( {4}Android: ).*$/m, (_m, k) => k + packageId)); w.packageId = packageId }
  w.slug = slug
  writeFileSync(join(dir, 'world.json'), JSON.stringify(w, null, 2) + '\n')
  if (target !== dir) renameSync(dir, target)
  return { ...w, dir: target }
}
