import { useCallback, useEffect, useRef, useState, useSyncExternalStore, type ReactNode } from 'react'
import { CSS } from './styles.ts'

export const inject = ['slots']
const ID = 'pico-lab', NAME = 'PICO Lab'
let panel: { select(id: string | null): void; active(): string | null } | undefined
let here = false
const subs = new Set<() => void>()
const setHere = (v: boolean) => { here = v; for (const f of subs) f() }
const useHere = () => useSyncExternalStore(f => { subs.add(f); return () => subs.delete(f) }, () => here)

async function get(route: string): Promise<any> { const r = await fetch(`/pico-lab/api/${route}`, { cache: 'no-store' }), j = await r.json().catch(() => ({})); if (!r.ok || j.error) throw new Error(j.error ?? '出错了'); return j }
async function post(route: string, body: unknown): Promise<any> { const r = await fetch(`/pico-lab/api/${route}`, { method: 'POST', headers: { 'content-type': 'application/json', 'x-pico-lab': '1' }, body: JSON.stringify(body) }), j = await r.json().catch(() => ({})); if (!r.ok || j.error) throw new Error(j.error ?? '出错了'); return j }
const file = (slug: string, k: 'shot' | 'line', v: string) => `/pico-lab/file?slug=${encodeURIComponent(slug)}&${k}=${encodeURIComponent(v)}`

const I = ({ d, s = 16 }: { d: string; s?: number }) => <svg viewBox="0 0 16 16" width={s} height={s} fill="none" stroke="currentColor" strokeWidth="1.4" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d={d} /></svg>
const D = {
  plus: 'M8 3v10M3 8h10', check: 'm3.500 8.500 3 3 6-7', x: 'm4 4 8 8M12 4l-8 8', play: 'M5 3.500v9l7-4.500z', stop: 'M4.500 4.500h7v7h-7z', copy: 'M5.500 5.500h7v7h-7zM3.500 10.500v-7h7',
  open: 'M2.500 5v7.500h11V6.500H8L6.500 5zM2.500 5V3.500h4L8 5', box: 'M8 2l5.500 3v6L8 14l-5.500-3V5zM2.500 5 8 8l5.500-3M8 8v6', send: 'M8 13V3.500M3.800 7.500 8 3.300l4.200 4.200',
  wrench: 'M10 2.500a3 3 0 0 0-2.700 4.300L2.800 11.300l1.900 1.900 4.500-4.500A3 3 0 0 0 13.500 6l-1.800 1.800-1.700-.3-.3-1.700L11.500 4A3 3 0 0 0 10 2.500z', left: 'M10 3 5 8l5 5', right: 'm6 3 5 5-5 5', refresh: 'M13 8a5 5 0 1 1-1.500-3.500M13 2.500V5h-2.500',
  folder: 'M2.500 4.500h4l1.500 1.500h5.500v6.500h-11z', mic: 'M8 2.500a2 2 0 0 1 2 2V8a2 2 0 0 1-4 0V4.500a2 2 0 0 1 2-2zM4.500 7.500a3.500 3.500 0 0 0 7 0M8 11v2.500',
}
const Mark = () => <svg viewBox="0 0 20 20" width="20" height="20" fill="none" stroke="currentColor" strokeWidth="1.5" strokeLinejoin="round" aria-hidden="true"><rect x="2.500" y="6" width="15" height="8" rx="4" /><circle cx="7" cy="10" r="1.300" /><circle cx="13" cy="10" r="1.300" /></svg>
const when = (iso?: string) => iso ? new Date(iso).toLocaleString('zh-CN', { month: 'numeric', day: 'numeric', hour: '2-digit', minute: '2-digit' }) : ''
const shotName = (p: string) => { const n = p.split('/').pop()!.replace(/^\d+_/, '').replace(/\.png$/, ''); const t = /^title(\d+)$/.exec(n); return t ? `第 ${Number(t[1]) + 1} 章标题` : n.replace(/_near$/, ' · 手靠近').replace(/_ghost$/, ' · 虚影手').replace(/_(\d+)$/, ' · 第 $1 句后') }

function useEscape(close: () => void, live = true) { const f = useRef(close); f.current = close; useEffect(() => { if (!live) return; const k = (e: KeyboardEvent) => { if (e.key === 'Escape') { e.stopPropagation(); f.current() } }; addEventListener('keydown', k, true); return () => removeEventListener('keydown', k, true) }, [live]) }
function Copy({ text, label = '复制' }: { text: string; label?: string }) {
  const [ok, setOk] = useState(false)
  return <button className="text" onClick={() => { void navigator.clipboard.writeText(text).then(() => { setOk(true); setTimeout(() => setOk(false), 1500) }) }}><I d={ok ? D.check : D.copy} s={14} />{ok ? '已复制' : label}</button>
}
/** A button that asks once more in place before doing something big. */
function Sure({ children, ask, run, cls = 'line', disabled, tip }: { children: ReactNode; ask?: string; run(): void; cls?: string; disabled?: boolean; tip?: string }) {
  const [armed, setArmed] = useState(false)
  if (armed && ask) return <span className="sure"><span>{ask}</span><button className="text" onClick={() => setArmed(false)}>算了</button><button className="solid" autoFocus onClick={() => { setArmed(false); run() }}>确定</button></span>
  return <button className={cls} disabled={disabled} data-tip={tip} onClick={() => ask ? setArmed(true) : run()}>{children}</button>
}

// ---------------------------------------------------------------- jobs

function JobLog({ ids, onDone }: { ids: string[]; onDone(): void }) {
  const [jobs, setJobs] = useState<any[]>([]), pre = useRef<HTMLPreElement>(null), done = useRef(false)
  useEffect(() => {
    done.current = false
    let live = true
    const tick = async () => { try { const r = await get(`jobs?ids=${ids.join(',')}&lines=80`); if (!live) return; setJobs(r.jobs); if (r.jobs.every((j: any) => j.state !== 'running') && !done.current) { done.current = true; onDone() } } catch {} }
    void tick(); const t = setInterval(() => void tick(), 1500); return () => { live = false; clearInterval(t) }
  }, [ids.join()])
  useEffect(() => { const p = pre.current; if (p) p.scrollTop = p.scrollHeight }, [jobs])
  return <>{jobs.map(j => <div key={j.id} className={`job ${j.state}`}>
    <div className="row"><b>{j.title}</b><span className="grow" /><span className="state">{j.state === 'running' ? <><i className="spin" />进行中</> : j.state === 'done' ? '完成' : `没成功（${j.code}）`}</span></div>
    <pre ref={pre}>{j.output.split('\n').filter((l: string) => !l.startsWith('$ ')).join('\n')}</pre>
  </div>)}</>
}

// ---------------------------------------------------------------- environment

function Env({ s, reload }: { s: any; reload(fresh?: boolean): Promise<void> }) {
  const [jobs, setJobs] = useState<string[]>([]), [err, setErr] = useState('')
  const install = (dep: string) => post('install', { dep }).then(r => setJobs(x => [...x, r.job]), e => setErr(e.message))
  const big: Record<string, string> = { 'unity-editor': '会下载约 8 GB，装 Unity 编辑器和 Android 模块，要一阵子。确定？', 'unity-cli': '会从 unity.com 下载安装 Unity 命令行。确定？', 'whisper-model': '会下载约 550 MB 的模型。确定？' }
  return <section className="card">
    <div className="row"><h2>准备环境</h2><span className="grow" /><button className="text" onClick={() => void reload(true)}><I d={D.refresh} s={14} />重新检查</button></div>
    <p className="mut">{s.deps.ok ? '这台电脑能搭世界了。' : '缺的东西按顺序装上就行。能代装的点“安装”；标着“要你自己做”的，照着说明在终端里做。'}</p>
    {err && <p className="err" role="alert">{err}</p>}
    <ul className="deps">{s.deps.deps.map((d: any) => <li key={d.id} className={d.ok ? 'ok' : d.required ? 'miss' : 'opt'}>
      <span className="dot">{d.ok ? <I d={D.check} s={13} /> : null}</span>
      <div className="grow"><b>{d.name}</b><small>{d.ok ? d.found : d.why}{!d.ok && d.note ? `。${d.note}` : ''}</small>
        {!d.ok && !d.install && d.manual && <div className="manual"><span>要你自己做：{d.manual}</span><Copy text={d.manual.replace(/^.*?：/, '')} label="复制命令" /></div>}</div>
      {!d.ok && d.install && <Sure cls="line small" ask={big[d.id]} run={() => void install(d.id)}>安装</Sure>}
      {!d.ok && !d.required && !d.install && <span className="mut small">可选</span>}
    </li>)}</ul>
    {jobs.length > 0 && <JobLog ids={jobs} onDone={() => void reload(true)} />}
  </section>
}

// ---------------------------------------------------------------- create

function Create({ created, first }: { created(slug: string): void; first?: boolean }) {
  const [f, setF] = useState({ title: '', slug: '', audience: '', pitch: '', from: 'starter' }), [err, setErr] = useState(''), [busy, setBusy] = useState(false)
  const set = (k: string) => (e: any) => setF({ ...f, [k]: e.target.value })
  const ok = f.title.trim() && /^[a-z][a-z0-9-]{1,39}$/.test(f.slug)
  const go = async () => { setBusy(true); setErr(''); try { const w = await post('create', { ...f, audience: f.audience || undefined, pitch: f.pitch || undefined }); created(w.slug) } catch (e: any) { setErr(e.message) } finally { setBusy(false) } }
  return <section className={first ? 'hero' : 'card'}>
    {first ? <><h1>搭一个能走进去的世界</h1><p className="mut center">在 PICO 头显里上的一堂十分钟互动课：旁白引导，每一步都由你的手完成。</p></> : <h2>新建世界</h2>}
    <div className="form">
      <label><span>课名</span><input value={f.title} onChange={set('title')} placeholder="光合作用" autoFocus /></label>
      <label><span>英文名</span><input value={f.slug} onChange={e => setF({ ...f, slug: e.target.value.toLowerCase().replace(/[^a-z0-9-]/g, '') })} placeholder="photosynthesis" /><small>当目录名和包名，小写字母、数字、连字符</small></label>
      <label><span>给谁上</span><input value={f.audience} onChange={set('audience')} placeholder="初中生" /></label>
      <label><span>一句话</span><input value={f.pitch} onChange={set('pitch')} placeholder="植物怎样把光变成糖" /></label>
      <div className="lab"><span>从哪开始</span><div className="seg">{[['starter', '起步课（两章：碰、搬）'], ['llm-lesson', '完整示例《走进大模型》']].map(([k, v]) => <button key={k} className={f.from === k ? 'on' : ''} aria-pressed={f.from === k} onClick={() => setF({ ...f, from: k })}>{v}</button>)}</div></div>
    </div>
    {err && <p className="err" role="alert">{err}</p>}
    <div className="acts"><button className="solid" disabled={!ok || busy} onClick={() => void go()}>{busy ? <i className="spin" /> : <I d={D.plus} />}生成世界</button></div>
  </section>
}

// ---------------------------------------------------------------- world

function Shots({ slug, shots }: { slug: string; shots: string[] }) {
  const [at, setAt] = useState<number>()
  useEscape(() => setAt(undefined), at !== undefined)
  useEffect(() => { if (at === undefined) return; const k = (e: KeyboardEvent) => { if (e.key === 'ArrowRight') setAt(a => Math.min(shots.length - 1, (a ?? 0) + 1)); if (e.key === 'ArrowLeft') setAt(a => Math.max(0, (a ?? 0) - 1)) }; addEventListener('keydown', k); return () => removeEventListener('keydown', k) }, [at, shots.length])
  const name = (p: string) => p.split('/').pop()!
  return <>
    <div className="shots">{shots.map((p, i) => <button key={p} onClick={() => setAt(i)} aria-label={shotName(p)}><img src={file(slug, 'shot', name(p))} alt="" loading="lazy" /><span>{shotName(p)}</span></button>)}</div>
    {at !== undefined && <div className="lightbox" role="dialog" aria-modal="true" aria-label="试玩截图" onClick={e => e.target === e.currentTarget && setAt(undefined)}>
      <img src={file(slug, 'shot', name(shots[at]))} alt={shotName(shots[at])} />
      <div className="lb-bar"><button className="icon" aria-label="上一张" disabled={at === 0} onClick={() => setAt(at - 1)}><I d={D.left} /></button><span>{shotName(shots[at])}　{at + 1} / {shots.length}</span><button className="icon" aria-label="下一张" disabled={at === shots.length - 1} onClick={() => setAt(at + 1)}><I d={D.right} /></button><button className="icon" aria-label="关闭" onClick={() => setAt(undefined)}><I d={D.x} /></button></div>
    </div>}
  </>
}

function Lines({ slug, script, missing }: { slug: string; script: any; missing: string[] }) {
  const [playing, setPlaying] = useState<string>(), audio = useRef<HTMLAudioElement | null>(null)
  const play = (key: string) => { audio.current?.pause(); if (playing === key) { setPlaying(undefined); return } const a = new Audio(file(slug, 'line', key)); a.onended = () => setPlaying(undefined); void a.play(); audio.current = a; setPlaying(key) }
  useEffect(() => () => audio.current?.pause(), [])
  const KIND: Record<string, string> = { 讲: '讲', 示: '提示', 续: '接续' }
  return <div className="lines">{(script?.chapters ?? []).map((c: any) => <div key={String(c.chapter)}>
    <h3>{c.chapter === 'intro' ? '开场' : `第 ${c.chapter + 1} 章`}　{c.title}</h3>
    {c.lines.map((l: any) => <div key={l.key} className={`line-row ${l.audio ? '' : 'mute'}`}>
      {l.audio ? <button className="icon small" aria-label={`播放 ${l.key}`} onClick={() => play(l.key)}><I d={playing === l.key ? D.stop : D.play} s={13} /></button> : <span className="icon small" data-tip="还没有录音"><I d={D.mic} s={13} /></span>}
      <span className={`kind k-${l.kind}`}>{KIND[l.kind] ?? l.kind}</span><span className="grow">{l.subtitle}</span><code>{l.key}</code>
    </div>)}
  </div>)}{missing.length > 0 && <p className="mut small">{missing.length} 句还没有录音：没录音时字幕按字数停留，课照样能跑。</p>}</div>
}

function World({ slug, s, back }: { slug: string; s: any; back(): void }) {
  const [v, setV] = useState<any>(), [err, setErr] = useState(''), [jobs, setJobs] = useState<string[]>([]), [tab, setTab] = useState<'play' | 'lines' | 'write'>('play'), [prompts, setPrompts] = useState<any>()
  const load = useCallback(async () => { try { setV(await get(`world?slug=${encodeURIComponent(slug)}`)); setErr('') } catch (e: any) { setErr(e.message) } }, [slug])
  useEffect(() => { setV(undefined); setJobs([]); setPrompts(undefined); void load(); const t = setInterval(() => { if (!document.hidden) void load() }, 5000); return () => clearInterval(t) }, [load])
  useEffect(() => { if (v?.running?.length) setJobs(x => [...new Set([...x, ...v.running.map((r: any) => r.id)])]) }, [v?.running?.map((r: any) => r.id).join()])
  const act = (route: string, body: any = {}) => post(route, { slug, ...body }).then(r => { if (r.job) setJobs(x => [...x, r.job]); void load() }, e => setErr(e.message))
  if (!v) return <section className="card">{err ? <p className="err">{err}</p> : <p className="mut"><i className="spin" /> 读取中…</p>}</section>
  const w = v.world, open = !!v.editor, busy = v.running.length > 0, lines = (v.script?.chapters ?? []).flatMap((c: any) => c.lines), voiced = lines.filter((l: any) => l.audio).length
  const heads = (s.headsets ?? []).filter((d: any) => d.state === 'device'), ap = v.autoplay, problems = v.check?.problems ?? []
  const missingDeps = !s.deps.ok
  const writePrompt = `用 PICO 世界工坊继续写世界「${w.title}」（${w.slug}）。先读世界目录 ${w.dir} 里的 AUTHORING.md 和 ART.md，再按 WORLD.md 的课纲改写 SCRIPT.md 和 Assets/PicoWorld/Scripts/Course/ 里的章节，改完用 pico_world_check 核对、pico_world_autoplay 自动试玩，看截图把问题改掉。`
  return <>
    <section className="card">
      <div className="row"><button className="icon narrow-only" aria-label="返回" onClick={back}><I d={D.left} /></button><h1 className="title">{w.title}</h1><span className="grow" /><button className="text" onClick={() => void post('reveal', { slug })}><I d={D.folder} s={14} />在访达中显示</button></div>
      <p className="mut small">{w.audience ? `给${w.audience}　·　` : ''}{w.packageId}　·　{w.from === 'llm-lesson' ? '来自示例《走进大模型》' : '来自起步课'}</p>
      <div className="chips">
        <span className={`chip ${open ? 'good' : ''}`}>{open ? 'Unity 编辑器开着' : 'Unity 编辑器没开'}</span>
        <span className={`chip ${v.sdk.ok ? 'good' : ''}`} data-tip={v.sdk.note}>{v.sdk.ok ? 'PICO XR SDK 已取到' : 'PICO XR SDK 待取（第一次打开时自动下载）'}</span>
        <span className={`chip ${voiced === lines.length && lines.length ? 'good' : ''}`}>旁白 {voiced} / {lines.length} 有录音</span>
        <span className={`chip ${problems.length ? 'warn' : 'good'}`}>{problems.length ? `台词表有 ${problems.length} 处对不上` : '台词表和代码一致'}</span>
        <span className={`chip ${heads.length ? 'good' : ''}`}>{heads.length ? `连着 ${heads.length} 台头显` : '没连头显'}</span>
        {v.apk && <span className="chip">APK {when(v.apk.at)}</span>}
      </div>
      <div className="acts">
        <Sure cls="solid" disabled={open || busy || missingDeps} tip={missingDeps ? '先把环境准备好' : open ? '已经开着' : undefined} ask={v.sdk.ok ? undefined : '第一次打开要从 GitHub 下载 PICO XR SDK、导入资源，十来分钟。打开吗？'} run={() => void act('open')}><I d={D.open} />在 Unity 里打开</Sure>
        <button className="line" disabled={!open || busy} data-tip={!open ? '先在 Unity 里打开' : '编译、搭场景、整堂课自动走一遍：等手的地方模拟手靠近、虚影手示范后跳过；3 倍速、静音，每句旁白截一张图'} onClick={() => void act('autoplay')}><I d={D.play} />自动试玩</button>
        <button className="line" disabled={!open || busy} data-tip={!open ? '先在 Unity 里打开' : '编译、搭场景、打出 APK，不装'} onClick={() => void act('deploy', { buildOnly: true })}><I d={D.box} />打包 APK</button>
        {heads.length > 1 ? heads.map((d: any) => <Sure key={d.serial} disabled={!open || busy} ask={`装进 ${d.serial} 并启动？`} run={() => void act('deploy', { serial: d.serial })}><I d={D.send} />装进 {d.serial.slice(-4)}</Sure>)
          : <Sure disabled={!open || busy || !heads.length} tip={!heads.length ? '头显打开开发者模式、USB 连上电脑、在头显里允许 USB 调试' : !open ? '先在 Unity 里打开' : undefined} ask="打包后装进头显并启动？装好后在头显里确认一下安全边界。" run={() => void act('deploy')}><I d={D.send} />装进头显</Sure>}
      </div>
      {err && <p className="err" role="alert">{err}</p>}
      {jobs.length > 0 && <JobLog ids={jobs} onDone={() => void load()} />}
    </section>
    <nav className="tabs">{([['play', '试玩'], ['lines', `台词 ${lines.length}`], ['write', '写课和配音']] as const).map(([k, t]) => <button key={k} className={tab === k ? 'on' : ''} aria-pressed={tab === k} onClick={() => setTab(k)}>{t}</button>)}</nav>
    {tab === 'play' && <section className="card">
      {!ap.screenshots.length ? <p className="mut">还没试玩过。点上面的“自动试玩”，编辑器里会把整堂课走一遍，截图会出现在这里。</p> : <>
        <p className="mut small">{ap.finished ? `走完了：${ap.chapters?.length ?? 0} 章，游戏时间 ${ap.seconds} 秒（3 倍速）` : '上次没走完：看上面的日志，多半是某一章报错了'}{ap.linesWithoutAudio?.length ? `；${ap.linesWithoutAudio.length} 句没有录音` : ''}</p>
        {ap.chapters?.length > 0 && <div className="chips">{ap.chapters.map((c: any) => <span key={c.index} className="chip">{c.title}</span>)}</div>}
        <Shots slug={slug} shots={ap.screenshots} />
      </>}
    </section>}
    {tab === 'lines' && <section className="card">
      {problems.length > 0 && <ul className="problems">{problems.map((p: string, i: number) => <li key={i}>{p}</li>)}</ul>}
      <Lines slug={slug} script={v.script} missing={v.check?.missingNarration ?? []} />
    </section>}
    {tab === 'write' && <section className="card">
      <h2>写课</h2>
      <p className="mut">课的内容是代码和台词表，交给对话里的 Agent 写最顺手：把下面这段发给它。它会读框架说明、改章节和台词，再自动试玩、看截图改问题。</p>
      <div className="quote"><p>{writePrompt}</p><Copy text={writePrompt} /></div>
      <h2>配音</h2>
      <p className="mut">旁白用 Seed Audio 1.5，每章一次生成整段，全程用同一个参考音色。生成要花 LibLib 积分：在对话里让 Agent 生成，它会先问你。先在这里看看每章的提示词（不花钱）：</p>
      <div className="acts"><button className="line" onClick={() => void post('prompts', { slug }).then(setPrompts, e => setErr(e.message))}><I d={D.mic} />生成配音提示词</button></div>
      {prompts && <>{prompts.note && <p className="mut small">{prompts.note}</p>}{prompts.prompts.map((p: any) => <div key={String(p.chapter)} className="quote"><b>{p.chapter === 'intro' ? '开场' : `第 ${p.chapter + 1} 章`}</b><pre>{p.prompt}</pre><Copy text={p.prompt} /></div>)}</>}
    </section>}
  </>
}

// ---------------------------------------------------------------- app

function App() {
  const [s, setS] = useState<any>(), [view, setView] = useState<string>(() => localStorage.getItem('pico-lab.view') ?? ''), [err, setErr] = useState('')
  const load = useCallback(async (fresh = false) => { try { setS(await get(`state${fresh ? '?fresh=1' : ''}`)); setErr('') } catch (e: any) { setErr(e.message) } }, [])
  useEffect(() => { void load(); const t = setInterval(() => { if (!document.hidden) void load() }, 5000); return () => clearInterval(t) }, [load])
  useEffect(() => { localStorage.setItem('pico-lab.view', view) }, [view])
  if (!s) return <div className="plb"><div className="plb-main">{err ? <p className="err">{err}</p> : <p className="mut"><i className="spin" /></p>}</div></div>
  const worlds = s.worlds as any[], cur = worlds.find(w => w.slug === view) ? view : view === 'env' || view === 'new' ? view : worlds[0]?.slug ?? (s.deps.ok ? 'new' : 'env')
  const missing = s.deps.deps.filter((d: any) => d.required && !d.ok).length
  if (!worlds.length && cur !== 'env') return <div className="plb"><div className="plb-main solo">{missing > 0 && <Env s={s} reload={load} />}<Create first created={slug => { setView(slug); void load() }} /></div></div>
  return <div className={`plb ${cur ? 'picked' : ''}`}>
    <aside className="plb-side">
      <div className="brand"><Mark /><b>{NAME}</b></div>
      <button className={`nav ${cur === 'env' ? 'on' : ''}`} onClick={() => setView('env')}><I d={D.wrench} s={14} /><span className="grow">准备环境</span>{missing ? <em className="warn">缺 {missing}</em> : <em><I d={D.check} s={12} /></em>}</button>
      <button className={`nav ${cur === 'new' ? 'on' : ''}`} onClick={() => setView('new')}><I d={D.plus} s={14} /><span className="grow">新建世界</span></button>
      <h4>世界</h4>
      {worlds.map(w => <button key={w.slug} className={`nav world ${cur === w.slug ? 'on' : ''}`} onClick={() => setView(w.slug)}><span className="grow"><b>{w.title}</b><small>{w.slug}{w.apk ? ' · 有 APK' : ''}</small></span></button>)}
      <p className="mut tiny">世界放在 {s.worldsDir}</p>
    </aside>
    <main className="plb-main">
      {err && <p className="err">{err}</p>}
      {cur === 'env' ? <Env s={s} reload={load} /> : cur === 'new' ? <Create created={slug => { setView(slug); void load() }} /> : <World key={cur} slug={cur} s={s} back={() => setView('')} />}
    </main>
  </div>
}

function Button(p: { wide?: boolean }) { const h = useHere(); return <button className={`plb-side-btn ${p.wide ? 'wide' : 'rail'} ${h ? 'here' : ''}`} title={NAME} onClick={() => panel ? panel.select(ID) : setHere(!here)}><Mark />{p.wide && <span>{NAME}</span>}</button> }
function Overlay() { const h = useHere(); return !panel && h ? <div className="plb-over"><App /></div> : null }
export function apply(ctx: any): void {
  ctx.effect(() => { const el = document.createElement('style'); el.textContent = CSS; document.head.append(el); return () => el.remove() }, 'dsh-pico-lab: styles')
  ctx.slots.inject('sidebar.footer.action', () => ctx.slots.register({ name: 'sidebar.footer.action', id: 'dsh-pico-lab', order: 56, label: () => NAME, inject: () => ({}) }, Button))
  ctx.slots.inject('shell.overlay', () => ctx.slots.register({ name: 'shell.overlay', id: 'dsh-pico-lab.page', order: 56, label: () => NAME, inject: () => ({}) }, Overlay))
  ctx.inject(['layout'], (c: any) => {
    c.effect(() => { panel = { select: id => c.layout.selectPanel(id), active: () => c.layout.panelInfo.getSnapshot().activePanelId }; const sync = () => setHere(panel?.active() === ID), off = c.layout.panelInfo.subscribe(sync); sync(); return () => { off(); panel = undefined } }, 'dsh-pico-lab: panel')
    c.slots.inject('main', () => c.slots.register({ name: 'main', key: ID, inject: () => ({}) }, App))
  })
}
