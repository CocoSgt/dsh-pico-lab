import { useCallback, useEffect, useMemo, useRef, useState, useSyncExternalStore, type ReactNode } from 'react'
import { createPortal } from 'react-dom'
import { CSS } from './styles.ts'

export const inject = ['slots']
declare const __PLB_VERSION__: string
const ID = 'pico-lab', NAME = 'PICO Lab'
let panel: { select(id: string | null): void; active(): string | null } | undefined
let here = false
const subs = new Set<() => void>()
const setHere = (v: boolean) => { here = v; for (const f of subs) f() }
const useHere = () => useSyncExternalStore(f => { subs.add(f); return () => subs.delete(f) }, () => here)

async function get(route: string): Promise<any> { const r = await fetch(`/pico-lab/api/${route}`, { cache: 'no-store' }), j = await r.json().catch(() => ({})); if (!r.ok || j.error) throw new Error(j.error ?? '出错了'); return j }
async function post(route: string, body: unknown): Promise<any> { const r = await fetch(`/pico-lab/api/${route}`, { method: 'POST', headers: { 'content-type': 'application/json', 'x-pico-lab': '1' }, body: JSON.stringify(body) }), j = await r.json().catch(() => ({})); if (!r.ok || j.error) throw new Error(j.error ?? '出错了'); return j }
const file = (slug: string, k: 'shot' | 'line', v: string) => `/pico-lab/file?slug=${encodeURIComponent(slug)}&${k}=${encodeURIComponent(v)}`
const store = { get: (k: string) => { try { return localStorage.getItem(`pico-lab.${k}`) ?? '' } catch { return '' } }, set: (k: string, v: string) => { try { localStorage.setItem(`pico-lab.${k}`, v) } catch {} } }

const I = ({ d, s = 16 }: { d: string; s?: number }) => <svg viewBox="0 0 16 16" width={s} height={s} fill="none" stroke="currentColor" strokeWidth="1.4" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d={d} /></svg>
const D = {
  plus: 'M8 3v10M3 8h10', check: 'm3.5 8.5 3 3 6-7', x: 'm4 4 8 8M12 4l-8 8', play: 'M5 3.5v9l7-4.5z', stop: 'M4.5 4.5h7v7h-7z', copy: 'M5.5 5.5h7v7h-7zM3.5 10.5v-7h7',
  open: 'M2.5 5v7.5h11V6.5H8L6.5 5zM2.5 5V3.5h4L8 5', box: 'M8 2l5.5 3v6L8 14l-5.5-3V5zM2.5 5 8 8l5.5-3M8 8v6', send: 'M8 13V3.5M3.8 7.5 8 3.3l4.200 4.200',
  left: 'M10 3 5 8l5 5', right: 'm6 3 5 5-5 5', down: 'm3.5 6 4.5 4.5L12.500 6', refresh: 'M13 8a5 5 0 1 1-1.5-3.5M13 2.5V5h-2.5',
  folder: 'M2.5 4.5h4L8 6h5.5v6.5h-11z', mic: 'M8 2.5a2 2 0 0 1 2 2V8a2 2 0 0 1-4 0V4.5a2 2 0 0 1 2-2zM4.5 7.5a3.500 3.500 0 0 0 7 0M8 11v2.500',
  pen: 'M3 13l.6-2.900 7.200-7.200 2.300 2.300-7.200 7.200zM9.700 4l2.300 2.300', sliders: 'M2.5 5h6M11.500 5h2M2.5 11h2M7.500 11h6M10 3.500v3M6 9.500v3', grid: 'M2.5 2.5h4.500v4.500H2.500zM9 2.500h4.500v4.500H9zM2.500 9h4.500v4.500H2.500zM9 9h4.500v4.500H9z',
  expand: 'M9.500 2.500h4v4M6.500 13.500h-4v-4M13.500 2.500 9 7M2.500 13.500 7 9', log: 'M3 4h10M3 8h10M3 12h6', arrow: 'M3 8h10M9 4l4 4-4 4', laptop: 'M3.500 3.500h9v6.500h-9zM1.500 12.500h13', headset: 'M2 6.500h12v4.500a1 1 0 0 1-1 1h-2.500L9 10.500H7L5.500 12H3a1 1 0 0 1-1-1z',
}
const Mark = () => <svg viewBox="0 0 20 20" width="20" height="20" fill="none" stroke="currentColor" strokeWidth="1.5" strokeLinejoin="round" aria-hidden="true"><rect x="2.5" y="6" width="15" height="8" rx="4" /><circle cx="7" cy="10" r="1.3" /><circle cx="13" cy="10" r="1.3" /></svg>
const when = (iso?: string) => iso ? new Date(iso).toLocaleString('zh-CN', { month: 'numeric', day: 'numeric', hour: '2-digit', minute: '2-digit' }) : ''
const clock = (ms: number) => { const s = Math.max(0, Math.floor(ms / 1000)); return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}` }
const chapterName = (c: number | string) => c === 'intro' ? '开场' : `第 ${Number(c) + 1} 章`

function useEscape(close: () => void, live = true) { const f = useRef(close); f.current = close; useEffect(() => { if (!live) return; const k = (e: KeyboardEvent) => { if (e.key === 'Escape') { e.stopPropagation(); f.current() } }; addEventListener('keydown', k, true); return () => removeEventListener('keydown', k, true) }, [live]) }
function useOutside(ref: { current: HTMLElement | null }, close: () => void, live: boolean) { useEffect(() => { if (!live) return; const d = (e: PointerEvent) => { if (ref.current && !ref.current.contains(e.target as Node)) close() }; addEventListener('pointerdown', d, true); return () => removeEventListener('pointerdown', d, true) }, [live]) }
function useNow(live: boolean) { const [, set] = useState(0); useEffect(() => { if (!live) return; const t = setInterval(() => set(x => x + 1), 1000); return () => clearInterval(t) }, [live]); return Date.now() }

function Copy({ text, label = '复制', cls = 'text', done }: { text: string; label?: string; cls?: string; done?(): void }) {
  const [ok, setOk] = useState(false)
  return <button className={cls} onClick={() => { void navigator.clipboard.writeText(text).then(() => { setOk(true); done?.(); setTimeout(() => setOk(false), 1800) }) }}><I d={ok ? D.check : D.copy} s={14} />{ok ? '已复制' : label}</button>
}
/** A button that asks once more in place before doing something big. */
function Sure({ children, ask, run, cls = 'line', disabled, tip }: { children: ReactNode; ask?: string; run(): void; cls?: string; disabled?: boolean; tip?: string }) {
  const [armed, setArmed] = useState(false)
  if (armed && ask) return <span className="sure"><span>{ask}</span><span className="sure-b"><button className="text" onClick={() => setArmed(false)}>取消</button><button className="solid small" autoFocus onClick={() => { setArmed(false); run() }}>确定</button></span></span>
  return <button className={cls} disabled={disabled} data-tip={tip} onClick={() => ask ? setArmed(true) : run()}>{children}</button>
}
function Sheet({ title, close, children, wide }: { title: ReactNode; close(): void; children: ReactNode; wide?: boolean }) {
  useEscape(close)
  return <div className="sheet-wrap" onPointerDown={e => e.target === e.currentTarget && close()}><div className={`sheet ${wide ? 'wide' : ''}`} role="dialog" aria-modal="true">
    <div className="sheet-head"><h2>{title}</h2><span className="grow" /><button className="icon" aria-label="关闭" onClick={close}><I d={D.x} /></button></div>
    <div className="sheet-body">{children}</div>
  </div></div>
}
const logText = (o?: string) => (o ?? '').split('\n').filter(l => !l.startsWith('$ ')).join('\n').trim()
const lastLine = (o?: string) => logText(o).split('\n').filter(l => l.trim()).pop()?.trim().slice(0, 140) ?? ''

/** Poll a set of jobs until all of them have ended. */
function useJobs(ids: string[], onDone: () => void) {
  const [jobs, setJobs] = useState<any[]>([]), key = ids.join(), fin = useRef(''), cb = useRef(onDone); cb.current = onDone
  useEffect(() => {
    if (!ids.length) { setJobs([]); return }
    let live = true, t: any
    const tick = async () => {
      try { const r = await get(`jobs?ids=${key}&lines=120`); if (!live) return; setJobs(r.jobs); if (r.jobs.every((j: any) => j.state !== 'running')) { if (fin.current !== key) { fin.current = key; cb.current() } return } } catch {}
      t = setTimeout(() => void tick(), 1500)
    }
    void tick(); return () => { live = false; clearTimeout(t) }
  }, [key])
  return jobs
}

// ---------------------------------------------------------------- environment: one line unless something is missing

const BIG: Record<string, string> = { 'unity-editor': 'Unity 编辑器约 8 GB', 'unity-cli': 'Unity 命令行从 unity.com 下载', 'whisper-model': '模型约 550 MB' }
/** Installs missing things one after another; lives at the top so progress shows wherever you are. */
function useInstaller(s: any, reload: (fresh?: boolean) => Promise<void>) {
  const [queue, setQueue] = useState<string[]>([]), [job, setJob] = useState<string>(), [err, setErr] = useState(''), [failed, setFailed] = useState<any>()
  const jobs = useJobs(job ? [job] : [], () => {})
  const cur = jobs[0]
  useEffect(() => {
    if (!cur || cur.id !== job || cur.state === 'running') return
    if (cur.state === 'failed') { setFailed(cur); setQueue([]); setJob(undefined); void reload(true); return }
    void reload(true).then(() => { setJob(undefined); setQueue(q => q.slice(1)) })
  }, [cur?.state, cur?.id])
  useEffect(() => { if (job || !queue.length) return; let live = true; post('install', { dep: queue[0] }).then(r => { if (live) setJob(r.job) }, e => { if (live) { setErr(e.message); setQueue(q => q.slice(1)) } }); return () => { live = false } }, [queue.join(), job])
  const deps = (s?.deps?.deps ?? []) as any[]
  return {
    busy: !!job || queue.length > 0, current: deps.find(d => d.id === queue[0]), job: cur, err, failed,
    start: (ids: string[]) => { setErr(''); setFailed(undefined); setQueue(q => [...new Set([...q, ...ids])]) },
  }
}
type Installer = ReturnType<typeof useInstaller>
const envOf = (s: any) => {
  const deps = s.deps.deps as any[], need = deps.filter(d => d.required && !d.ok)
  return { deps, need, auto: need.filter(d => d.install), manual: need.filter(d => !d.install), opt: deps.filter(d => !d.required && !d.ok), ready: deps.filter(d => d.ok) }
}
const fixAsk = (auto: any[]) => { const big = auto.filter(d => BIG[d.id]); return big.length ? `会安装 ${auto.map(d => d.name).join('、')}。${big.map(d => BIG[d.id]).join('，')}，要一段时间。` : undefined }

function EnvSheet({ s, inst, reload, close }: { s: any; inst: Installer; reload(fresh?: boolean): Promise<void>; close(): void }) {
  const e = envOf(s), [all, setAll] = useState(false), [log, setLog] = useState(false), [checking, setChecking] = useState(false)
  const row = (d: any) => <li key={d.id} className={d.ok ? 'ok' : d.required ? 'miss' : 'opt'}>
    <span className="dot">{d.ok ? <I d={D.check} s={12} /> : inst.current?.id === d.id ? <i className="spin" /> : null}</span>
    <div className="grow"><b>{d.name}</b><small>{d.ok ? d.found : `${d.why}${d.note ? `。${d.note}` : ''}`}</small>
      {!d.ok && !d.install && d.manual && <div className="manual"><span>{d.manual}</span><Copy text={d.manual.replace(/^.*?：/, '')} label="复制命令" /></div>}</div>
    {!d.ok && d.install && (inst.current?.id === d.id ? <span className="mut small">安装中</span> : <Sure cls="line small" disabled={inst.busy} ask={BIG[d.id] ? `${BIG[d.id]}。现在安装？` : undefined} run={() => inst.start([d.id])}>安装</Sure>)}
  </li>
  return <Sheet title="这台电脑" close={close}>
    <div className="env-top">
      <p className="env-sum">{e.need.length ? <>还差 <b>{e.need.length}</b> 样才能搭世界</> : <><span className="okdot"><I d={D.check} s={12} /></span>可以搭世界了</>}</p>
      <span className="grow" />
      {e.auto.length > 0 && <Sure cls="solid" disabled={inst.busy} ask={fixAsk(e.auto)} run={() => inst.start(e.auto.map(d => d.id))}>{inst.busy ? <><i className="spin" />正在安装</> : <>一键补齐</>}</Sure>}
      <button className="text" disabled={checking} onClick={() => { setChecking(true); void reload(true).finally(() => setChecking(false)) }}>{checking ? <i className="spin" /> : <I d={D.refresh} s={14} />}重新检查</button>
    </div>
    {inst.err && <p className="err" role="alert">{inst.err}</p>}
    {(inst.job?.state === 'running' || inst.failed) && <div className={`runline ${inst.failed ? 'bad' : ''}`}>
      <div className="row"><span className="grow">{inst.failed ? `${inst.failed.title}没有成功` : <>{inst.job.title}<small>{lastLine(inst.job.output)}</small></>}</span><button className="text" onClick={() => setLog(!log)}><I d={D.log} s={14} />{log ? '收起日志' : '日志'}</button></div>
      {log && <pre>{logText((inst.failed ?? inst.job).output)}</pre>}
    </div>}
    {e.need.length > 0 && <ul className="deps">{e.need.map(row)}</ul>}
    {e.opt.length > 0 && <><h3>可选</h3><ul className="deps">{e.opt.map(row)}</ul></>}
    <button className="fold" aria-expanded={all} onClick={() => setAll(!all)}><I d={all ? D.down : D.right} s={13} />已就绪 {e.ready.length} 样</button>
    {all && <ul className="deps">{e.ready.map(row)}</ul>}
  </Sheet>
}

/** The line under the start box. Nothing when everything is ready. */
function EnvLine({ s, inst, open }: { s: any; inst: Installer; open(): void }) {
  const e = envOf(s)
  if (!e.need.length && !inst.busy) return null
  return <div className="envline">
    <span className="lead">{inst.busy ? <i className="spin" /> : <I d={D.laptop} s={15} />}</span>
    <span className="grow">{inst.busy ? <>正在安装 {inst.current?.name ?? ''}<small>{lastLine(inst.job?.output)}</small></> : <>这台电脑还差 {e.need.length} 样<small>{e.need.map(d => d.name).join('、')}</small></>}</span>
    {!inst.busy && e.auto.length > 0 && <Sure cls="line small" ask={fixAsk(e.auto)} run={() => inst.start(e.auto.map(d => d.id))}>一键补齐</Sure>}
    <button className="text" onClick={open}>查看</button>
  </div>
}

// ---------------------------------------------------------------- home: one sentence

const IDEAS = ['给初中生讲光合作用，植物怎样把光变成糖', '让小学生理解月相为什么会变', '让大家理解为什么会有四季']
function Start({ created, solo }: { created(slug: string): void; solo: boolean }) {
  const [idea, setIdea] = useState(''), [busy, setBusy] = useState<string>(), [err, setErr] = useState(''), ta = useRef<HTMLTextAreaElement>(null)
  const go = async (body: any, tag: string) => { if (busy) return; setBusy(tag); setErr(''); try { const w = await post('create', body); created(w.slug) } catch (e: any) { setErr(e.message); setBusy(undefined) } }
  useEffect(() => { const t = ta.current; if (t) { t.style.height = '0'; t.style.height = `${t.scrollHeight}px` } }, [idea])
  useEffect(() => { ta.current?.focus() }, [])
  const ok = idea.trim().length > 0
  return <section className={`start ${solo ? 'solo' : ''}`}>
    <h1>你想让人走进去学什么？</h1>
    <p className="sub">写一句话，生成一堂在 PICO 头显里上的十分钟互动课。</p>
    <div className={`ask ${busy === 'idea' ? 'busy' : ''}`}>
      <textarea ref={ta} rows={1} value={idea} disabled={!!busy} placeholder="给初中生讲光合作用，植物怎样把光变成糖" aria-label="想让人走进去学什么"
        onChange={e => setIdea(e.target.value.replace(/\n/g, ''))}
        onKeyDown={e => { if (e.key === 'Enter' && !e.nativeEvent.isComposing) { e.preventDefault(); if (ok) void go({ idea }, 'idea') } }} />
      <button className="go" disabled={!ok || !!busy} aria-label="生成世界" data-tip="生成世界（回车）" onClick={() => void go({ idea }, 'idea')}>{busy === 'idea' ? <i className="spin" /> : <I d={D.arrow} s={18} />}</button>
    </div>
    {err ? <p className="err center" role="alert">{err}</p> : <p className="hint">{busy === 'idea' ? '正在生成世界…' : '回车生成。课名、英文名等会自动填好，之后随时能改。'}</p>}
    {!idea && <div className="ideas">{IDEAS.map(t => <button key={t} disabled={!!busy} onClick={() => { setIdea(t); ta.current?.focus() }}>{t}</button>)}
      <button disabled={!!busy} className="ex" data-tip="11 章的完整示例，旁白都已录好，可以直接试玩" onClick={() => void go({ from: 'llm-lesson' }, 'ex')}>{busy === 'ex' ? <i className="spin" /> : <I d={D.box} s={14} />}打开示例《走进大模型》</button></div>}
  </section>
}

function Cover({ w }: { w: any }) { return w.cover ? <img src={file(w.slug, 'shot', w.cover)} alt="" loading="lazy" /> : <span className="blank"><b>{w.title}</b></span> }
function Gallery({ worlds, pick, dir }: { worlds: any[]; pick(slug: string): void; dir: string }) {
  return <section className="gallery">
    <div className="row"><h2>世界</h2><span className="count">{worlds.length}</span><span className="grow" /><span className="where" data-tip="世界（Unity 工程）放在这里">{dir}</span></div>
    <div className="cards">{worlds.map((w, i) => <button key={w.slug} className="wcard" style={{ animationDelay: `${Math.min(i, 8) * 40}ms` }} onClick={() => pick(w.slug)}>
      <span className="thumb"><Cover w={w} />{w.apk && <em>已打包</em>}</span>
      <b>{w.title}</b>
      <small>{[w.audience && `给${w.audience}`, w.shots ? `试玩过 · ${w.shots} 张画面` : w.opened ? '还没试玩' : '还没在 Unity 里打开'].filter(Boolean).join('　·　')}</small>
    </button>)}</div>
  </section>
}

// ---------------------------------------------------------------- world: the stage

interface Shot { name: string; chapter?: number | string; key?: string; tag: string; text: string }
function readShots(paths: string[], script: any): Shot[] {
  const chapters = (script?.chapters ?? []) as any[], lines = chapters.flatMap(c => c.lines.map((l: any) => ({ ...l, chapter: c.chapter }))).sort((a, b) => b.key.length - a.key.length)
  return paths.map(p => {
    const name = p.split('/').pop()!, n = name.replace(/^\d+_/, '').replace(/\.png$/, ''), t = /^title(\d+)$/.exec(n)
    if (t) { const c = chapters.find(c => c.chapter === Number(t[1])); return { name, chapter: Number(t[1]), tag: '章节标题', text: c?.title ?? chapterName(Number(t[1])) } }
    const l = lines.find(l => n === l.key || n.startsWith(`${l.key}_`)), rest = l ? n.slice(l.key.length + 1) : n
    const tag = rest === 'near' ? '手靠近' : rest === 'ghost' ? '虚影手示范' : /^\d+$/.test(rest) ? '说完之后' : l ? (l.kind === '示' ? '等你动手' : '旁白') : ''
    return { name, chapter: l?.chapter, key: l?.key, tag, text: l?.subtitle ?? n }
  })
}

function Stage({ w, shots, at, setAt, job, last, dismiss }: { w: any; shots: Shot[]; at: number; setAt(i: number): void; job?: any; last?: any; dismiss(): void }) {
  const [zoom, setZoom] = useState(false), [log, setLog] = useState(false), strip = useRef<HTMLDivElement>(null), now = useNow(!!job)
  const cur = shots[at], move = (d: number) => setAt(Math.max(0, Math.min(shots.length - 1, at + d)))
  useEscape(() => setZoom(false), zoom)
  useEffect(() => { const k = (e: KeyboardEvent) => { if ((e.target as HTMLElement)?.closest?.('input,textarea')) return; if (e.key === 'ArrowRight') move(1); if (e.key === 'ArrowLeft') move(-1) }; addEventListener('keydown', k); return () => removeEventListener('keydown', k) })
  useEffect(() => { strip.current?.querySelector('.on')?.scrollIntoView({ block: 'nearest', inline: 'center', behavior: 'smooth' }) }, [at])
  useEffect(() => { if (!job) setLog(false) }, [!!job])
  const failed = !job && last?.state === 'failed'
  const first = job && /打开/.test(job.title) && !w.sdk.ok
  return <div className={`stagebox ${zoom ? 'zoom' : ''}`}>
    <div className={`stage ${cur ? '' : 'empty'}`}>
      {cur ? <img key={cur.name} src={file(w.world.slug, 'shot', cur.name)} alt={cur.text} onClick={() => setZoom(!zoom)} />
        : <div className="titlecard"><small>{w.world.audience ? `给${w.world.audience}` : '十分钟互动课'}</small><b>{w.world.title}</b>{w.pitch && <span>{w.pitch}</span>}</div>}
      {cur && !job && <>
        <div className="st-top"><span className="pill">{cur.chapter !== undefined ? chapterName(cur.chapter) : '试玩'}{cur.tag ? ` · ${cur.tag}` : ''}</span><span className="grow" /><span className="pill num">{at + 1} / {shots.length}</span><button className="glass" aria-label={zoom ? '退出全屏' : '放大'} data-tip={zoom ? '退出（Esc）' : '放大看'} onClick={() => setZoom(!zoom)}><I d={zoom ? D.x : D.expand} /></button></div>
        {cur.key && <p className="caption" key={cur.name}>{cur.text}</p>}
        <button className="glass nav prev" aria-label="上一张" disabled={at === 0} onClick={() => move(-1)}><I d={D.left} s={18} /></button>
        <button className="glass nav next" aria-label="下一张" disabled={at === shots.length - 1} onClick={() => move(1)}><I d={D.right} s={18} /></button>
      </>}
      {!cur && !job && !failed && <p className="st-note">试玩之后，每一句旁白的画面会出现在这里</p>}
      {(job || failed) && <div className={`st-job ${cur ? 'over' : ''} ${failed ? 'bad' : ''}`}>
        {log ? <pre>{logText((job ?? last).output) || '还没有输出'}</pre> : <div className="st-jobmid">
          {job ? <span className="ring" /> : <span className="badmark"><I d={D.x} s={18} /></span>}
          <b>{job ? job.title.replace(/ \S+$/, '') : `${last.title.replace(/ \S+$/, '')}没有成功`}</b>
          <span>{job ? <>已用 {clock(now - new Date(job.started).getTime())}{first ? '　·　第一次要下载 PICO XR SDK 并导入资源，约 10–16 分钟' : ''}</> : '看一下日志，多半能看出是哪一步出的问题'}</span>
          {job && <small>{lastLine(job.output)}</small>}
        </div>}
        <div className="st-jobbar"><button className="glass text-b" onClick={() => setLog(!log)}><I d={D.log} s={14} />{log ? '收起日志' : '日志'}</button>{failed && <button className="glass text-b" onClick={dismiss}><I d={D.x} s={14} />知道了</button>}</div>
        {job && <i className="bar" />}
      </div>}
    </div>
    {shots.length > 0 && <div className="strip" ref={strip}>{shots.map((s, i) => <button key={s.name} className={`${i === at ? 'on' : ''} ${i > 0 && s.chapter !== shots[i - 1].chapter ? 'gap' : ''}`} aria-label={s.text} onClick={() => setAt(i)}><img src={file(w.world.slug, 'shot', s.name)} alt="" loading="lazy" /></button>)}</div>}
  </div>
}

// ---------------------------------------------------------------- world: chapters

function Chapters({ w, shots, at, setAt }: { w: any; shots: Shot[]; at: number; setAt(i: number): void }) {
  const [playing, setPlaying] = useState<string>(), audio = useRef<HTMLAudioElement | null>(null), slug = w.world.slug
  const play = (key: string) => { audio.current?.pause(); if (playing === key) { setPlaying(undefined); return } const a = new Audio(file(slug, 'line', key)); a.onended = () => setPlaying(undefined); void a.play(); audio.current = a; setPlaying(key) }
  useEffect(() => () => audio.current?.pause(), [])
  const chapters = (w.script?.chapters ?? []) as any[], problems = (w.check?.problems ?? []) as string[]
  const lines = chapters.flatMap(c => c.lines), voiced = lines.filter((l: any) => l.audio).length
  const KIND: Record<string, string> = { 讲: '讲', 示: '动手', 续: '接着讲' }, TIP: Record<string, string> = { 讲: '旁白', 示: '停下来等观众动手，这句是提示', 续: '动手之后接着讲' }
  if (w.script?.error) return <section className="chapters"><p className="err">{w.script.error}</p></section>
  return <section className="chapters">
    <div className="row"><h2>课程</h2><span className="mut small">{chapters.length} 章　·　{lines.length} 句旁白　·　{voiced === lines.length && lines.length ? '都有录音' : `${voiced} 句有录音`}</span></div>
    {problems.length > 0 && <ul className="problems"><li><b>台词表和代码有 {problems.length} 处对不上</b></li>{problems.map((p, i) => <li key={i}>{p}</li>)}</ul>}
    <div className="chlist">{chapters.map((c, ci) => {
      const ti = shots.findIndex(s => s.chapter === c.chapter && !s.key)
      return <div key={String(c.chapter)} className="ch">
        <button className="ch-head" disabled={ti < 0} onClick={() => setAt(ti)}><span className="no">{c.chapter === 'intro' ? '序' : String(ci + (chapters[0]?.chapter === 'intro' ? 0 : 1)).padStart(2, '0')}</span><b>{c.title}</b><small>{c.lines.length} 句</small></button>
        <div className="ch-lines">{c.lines.map((l: any) => {
          const mine = shots.map((s, i) => ({ s, i })).filter(x => x.s.key === l.key), on = shots[at]?.key === l.key
          return <div key={l.key} className={`ln ${on ? 'on' : ''} ${l.audio ? '' : 'mute'}`}>
            {l.audio ? <button className="icon small" aria-label={`播放 ${l.key}`} data-tip={playing === l.key ? '停止' : '听这一句'} onClick={() => play(l.key)}><I d={playing === l.key ? D.stop : D.play} s={13} /></button> : <span className="icon small off" data-tip="还没有录音，上课时字幕按字数停留"><I d={D.mic} s={13} /></span>}
            <span className={`kind k-${l.kind}`} data-tip={TIP[l.kind]}>{KIND[l.kind] ?? l.kind}</span>
            <button className="tx" disabled={!mine.length} onClick={() => mine.length && setAt(mine[0].i)}>{l.subtitle}</button>
            <span className="minis">{mine.slice(0, 3).map(x => <button key={x.s.name} className={x.i === at ? 'on' : ''} aria-label={x.s.tag} data-tip={x.s.tag} onClick={() => setAt(x.i)}><img src={file(slug, 'shot', x.s.name)} alt="" loading="lazy" /></button>)}</span>
          </div>
        })}</div>
      </div>
    })}</div>
  </section>
}

// ---------------------------------------------------------------- world: the flow, only the next step is loud

type StepId = 'open' | 'play' | 'write' | 'voice' | 'ship'
function Flow({ w, s, job, act, envOpen, err }: { w: any; s: any; job?: any; act(route: string, body?: any): void; envOpen(): void; err: string }) {
  const slug = w.world.slug, [pick, setPick] = useState<StepId>(), [wrote, setWrote] = useState(() => store.get(`wrote.${slug}`) === '1'), [prompts, setPrompts] = useState<any>(), [perr, setPerr] = useState(''), [ploading, setPloading] = useState(false)
  const root = useRef<HTMLElement>(null)
  const open = !!w.editor, busy = !!job, ap = w.autoplay, lines = (w.script?.chapters ?? []).flatMap((c: any) => c.lines), voiced = lines.filter((l: any) => l.audio).length
  const heads = (s.headsets ?? []).filter((d: any) => d.state === 'device'), needEnv = !s.deps.ok
  const played = !!ap.finished, voicedAll = lines.length > 0 && voiced === lines.length
  const running: StepId | undefined = !job ? undefined : /打开/.test(job.title) ? 'open' : /试玩/.test(job.title) ? 'play' : 'ship'
  const next: StepId = running ?? (!played ? (open ? 'play' : 'open') : !wrote && !voicedAll ? 'write' : !voicedAll ? 'voice' : open ? 'ship' : 'open')
  const cur = pick ?? next
  useEffect(() => { setPick(undefined) }, [next])
  const writePrompt = `用 PICO Lab 继续写世界「${w.world.title}」（${slug}）。先读世界目录 ${w.world.dir} 里的 AUTHORING.md 和 ART.md，再按 WORLD.md 的课纲改写 SCRIPT.md 和 Assets/PicoWorld/Scripts/Course/ 里的章节，改完用 pico_world_check 核对、pico_world_autoplay 自动试玩，看截图把问题改掉。`
  const voicePrompt = `给世界「${w.world.title}」（${slug}）配音：用 pico_world_voice 生成每章的提示词，先告诉我要生成几段、大约花多少积分，我同意后再用 Seed Audio 1.5 生成，切成每句一个文件并核对。`
  const needOpen = !open ? '先在 Unity 里打开' : undefined
  const cls = (id: StepId) => next === id ? 'solid' : 'line'
  const steps: { id: StepId; icon: string; name: string; done: boolean; state: string; body: ReactNode }[] = [
    { id: 'open', icon: D.open, name: '在 Unity 里打开', done: open, state: open ? '编辑器开着' : w.sdk.ok ? '编辑器没开' : '还没打开过',
      body: <><p>{open ? '编辑器已经开着，可以试玩和打包。' : w.sdk.ok ? '试玩和打包都在 Unity 编辑器里进行，打开大约一分钟。' : '第一次打开会下载 PICO XR SDK 并导入资源，约 10–16 分钟，之后每次一分钟左右。'}</p>
        {needEnv && !open ? <div className="acts"><button className={cls('open')} onClick={envOpen}><I d={D.laptop} />先补齐环境</button></div>
          : running === 'open' ? <p className="fact">正在打开，进度显示在画面上。</p>
          : !open && <div className="acts"><button className={cls('open')} disabled={busy} onClick={() => act('open')}><I d={D.open} />在 Unity 里打开</button></div>}</> },
    { id: 'play', icon: D.play, name: '自动试玩', done: played, state: played ? `走完 ${ap.chapters?.length ?? 0} 章` : ap.screenshots.length ? '上次没走完' : '还没试玩',
      body: <><p>在编辑器里把整堂课自动走一遍：需要动手的地方模拟手靠近，再由虚影手示范后继续。3 倍速、静音，每句旁白留一张画面。</p>
        {ap.screenshots.length > 0 && <p className="fact">{played ? `上次走完用了 ${ap.seconds} 秒（3 倍速）` : '上次没有走完，多半是某一章报错了'}{ap.skippedWaits?.length ? `，${ap.skippedWaits.length} 处动手由虚影手代做` : ''}</p>}
        {!open && <p className="fact">要先在 Unity 里打开这个世界。</p>}
        <div className="acts"><button className={cls('play')} disabled={!open || busy} data-tip={needOpen} onClick={() => act('autoplay')}><I d={D.play} />{ap.screenshots.length ? '再试玩一遍' : '自动试玩'}</button></div></> },
    { id: 'write', icon: D.pen, name: '写课', done: wrote, state: wrote ? '已交给 Agent' : w.world.from === 'llm-lesson' ? '示例已写好' : '现在是起步课的内容',
      body: <><p>课的内容是章节代码和台词表，由对话里的 Agent 来写。把这段话发给它，它会改章节和台词，再自动试玩、看画面改问题。</p>
        <blockquote><span>{writePrompt}</span></blockquote>
        <div className="acts"><Copy cls={cls('write')} text={writePrompt} label="复制，发给 Agent" done={() => { store.set(`wrote.${slug}`, '1'); setWrote(true) }} /></div></> },
    { id: 'voice', icon: D.mic, name: '配音', done: voicedAll, state: lines.length ? `${voiced} / ${lines.length} 句` : '没有台词',
      body: <><p>旁白用 Seed Audio 1.5，每章生成一整段，全程同一个音色。生成要花 LibLib 积分，由对话里的 Agent 来做，它会先问你。</p>
        {perr && <p className="err">{perr}</p>}
        <div className="acts"><Copy cls={cls('voice')} text={voicePrompt} label="复制，发给 Agent" /><button className="text" disabled={ploading} data-tip="只生成文字，不花积分" onClick={() => { setPloading(true); setPerr(''); void post('prompts', { slug }).then(setPrompts, e => setPerr(e.message)).finally(() => setPloading(false)) }}>{ploading ? <i className="spin" /> : <I d={D.log} s={14} />}看每章提示词</button></div></> },
    { id: 'ship', icon: D.headset, name: '装进头显', done: false, state: heads.length ? `连着 ${heads.length} 台头显` : w.apk ? `已打包 ${when(w.apk.at)}` : '没连头显',
      body: <><p>{heads.length ? '打包成 APK，装进头显并启动。装好后在头显里确认一下安全边界。' : '头显打开开发者模式，用 USB 连上电脑，并在头显里允许 USB 调试，这里就能看到它。'}</p>
        {w.apk && <p className="fact">上次打包 {when(w.apk.at)}<button className="text" onClick={() => void post('reveal', { slug, path: `Builds/${slug}.apk` })}><I d={D.folder} s={14} />在访达中显示</button></p>}
        {!open && heads.length > 0 && <p className="fact">要先在 Unity 里打开这个世界。</p>}
        <div className="acts">{heads.length > 1 ? heads.map((d: any) => <Sure key={d.serial} cls={cls('ship')} disabled={!open || busy} tip={needOpen} ask={`打包后装进 ${d.serial} 并启动？`} run={() => act('deploy', { serial: d.serial })}><I d={D.send} />装进 {d.serial.slice(-4)}</Sure>)
          : <Sure cls={cls('ship')} disabled={!open || busy || !heads.length} tip={needOpen ?? (!heads.length ? '还没连上头显' : undefined)} ask="打包后装进头显并启动？" run={() => act('deploy')}><I d={D.send} />装进头显</Sure>}
          <button className="text" disabled={!open || busy} data-tip={needOpen ?? '只打出 APK，不安装'} onClick={() => act('deploy', { buildOnly: true })}><I d={D.box} s={14} />只打包</button></div></> },
  ]
  return <div className="flow" ref={root as any}>
    <ol>{steps.map((st, i) => {
      const on = cur === st.id, run = running === st.id
      return <li key={st.id} className={`${on ? 'on' : ''} ${st.done ? 'done' : ''} ${next === st.id ? 'next' : ''}`}>
        <button className="st-head" aria-expanded={on} onClick={() => setPick(st.id)}>
          <span className="bead">{run ? <i className="spin" /> : st.done ? <I d={D.check} s={12} /> : i + 1}</span>
          <b>{st.name}</b><span className="grow" /><small>{run ? '进行中' : st.state}</small>
        </button>
        <div className="st-body"><div>{st.body}{on && err && <p className="err" role="alert">{err}</p>}</div></div>
      </li>
    })}</ol>
    {prompts && createPortal(<Sheet wide title="每章的配音提示词" close={() => setPrompts(undefined)}>
      {prompts.note && <p className="mut small">{prompts.note}</p>}
      {prompts.prompts.map((p: any) => <div key={String(p.chapter)} className="quote"><div className="row"><b>{chapterName(p.chapter)}</b><span className="grow" /><Copy text={p.prompt} /></div><pre>{p.prompt}</pre></div>)}
    </Sheet>, root.current?.closest('.plb') ?? document.body)}
  </div>
}

// ---------------------------------------------------------------- world: details, edited after the fact

function Field({ label, value, save, area, lock, mono, hint }: { label: string; value: string; save(v: string): Promise<void>; area?: boolean; lock?: string; mono?: boolean; hint?: string }) {
  const [v, setV] = useState(value), [state, setState] = useState<'' | 'saving' | 'saved'>(''), [err, setErr] = useState('')
  useEffect(() => { setV(value) }, [value])
  const commit = async () => { if (v.trim() === value) { setV(value); return } setState('saving'); setErr(''); try { await save(v.trim()); setState('saved'); setTimeout(() => setState(''), 1600) } catch (e: any) { setErr(e.message); setState('') } }
  const p = { value: v, disabled: !!lock, className: mono ? 'mono' : '', onChange: (e: any) => setV(e.target.value), onBlur: () => void commit(), onKeyDown: (e: any) => { if (e.key === 'Enter' && !e.nativeEvent.isComposing) { e.preventDefault(); e.currentTarget.blur() } if (e.key === 'Escape') { e.stopPropagation(); setV(value); setErr('') } } }
  return <label className="field" data-tip={lock}><span>{label}{state === 'saved' && <em><I d={D.check} s={11} />已保存</em>}{state === 'saving' && <em><i className="spin" /></em>}</span>
    {area ? <textarea rows={3} {...p} /> : <input {...p} />}{err ? <small className="bad">{err}</small> : hint && <small>{hint}</small>}</label>
}
function Props({ w, changed }: { w: any; changed(slug: string): void }) {
  const info = w.world, save = (k: string) => async (v: string) => { const r = await post('update', { slug: info.slug, set: { [k]: v } }); changed(r.slug) }
  const lock = w.locked ? '已经在 Unity 里打开过，改它会让工程对不上' : undefined
  return <div className="props">
    <Field label="课名" value={info.title} save={save('title')} hint={w.editor ? '改了之后 Unity 会重新编译一次' : undefined} />
    <Field label="给谁上" value={info.audience ?? ''} save={save('audience')} />
    <Field label="一句话" value={w.pitch ?? ''} save={save('pitch')} area hint="这堂课让人真正弄懂的那一件事" />
    <Field label="英文名" value={info.slug} save={save('slug')} mono lock={lock} hint={lock ? undefined : '工程目录的名字：小写字母、数字、连字符'} />
    <Field label="包名" value={info.packageId} save={save('packageId')} mono lock={lock} hint={lock ? undefined : '头显里用它区分应用'} />
    <dl>
      <dt>模板</dt><dd>{info.from === 'llm-lesson' ? '示例《走进大模型》' : '起步课（两章：碰、搬）'}</dd>
      <dt>创建</dt><dd>{when(info.created)}</dd>
      <dt>位置</dt><dd className="path">{info.dir}</dd>
    </dl>
    <button className="line small" onClick={() => void post('reveal', { slug: info.slug })}><I d={D.folder} s={14} />在访达中显示</button>
  </div>
}

type Tab = 'flow' | 'course' | 'props'
function World({ slug, s, envOpen, side, setSide, renamed }: { slug: string; s: any; envOpen(): void; side: boolean; setSide(v: boolean): void; renamed(slug: string): void }) {
  const [tab, setTabRaw] = useState<Tab>(() => (store.get('tab') as Tab) || 'flow')
  const setTab = (t: Tab) => { setTabRaw(t); store.set('tab', t); setSide(true) }
  const [w, setW] = useState<any>(), [err, setErr] = useState(''), [aerr, setAerr] = useState(''), [ids, setIds] = useState<string[]>([]), [at, setAt] = useState(0), [seen, setSeen] = useState('')
  const load = useCallback(async () => { try { setW(await get(`world?slug=${encodeURIComponent(slug)}`)); setErr('') } catch (e: any) { setErr(e.message) } }, [slug])
  useEffect(() => { void load(); const t = setInterval(() => { if (!document.hidden) void load() }, 5000); return () => clearInterval(t) }, [load])
  const runKey = w?.running?.map((r: any) => r.id).join() ?? ''
  useEffect(() => { if (runKey) setIds(x => [...new Set([...x, ...runKey.split(',')])]) }, [runKey])
  const jobs = useJobs(ids, () => void load())
  const job = jobs.find(j => j.state === 'running') ?? (w?.running?.[0] && !jobs.length ? { ...w.running[0], state: 'running', output: '' } : undefined)
  const last = jobs.length ? jobs[jobs.length - 1] : undefined
  const shots = useMemo(() => w ? readShots(w.autoplay.screenshots, w.script) : [], [w?.autoplay.screenshots.join(), w?.script])
  useEffect(() => { if (!shots.length) return; const i = shots.findIndex(x => /ghost/.test(x.name)); setAt(a => seen === slug ? Math.min(a, shots.length - 1) : Math.max(0, i)); setSeen(slug) }, [shots.length, slug])
  const act = (route: string, body: any = {}) => { setAerr(''); void post(route, { slug, ...body }).then(r => { if (r.job) setIds([r.job]); void load() }, e => setAerr(e.message)) }
  useEffect(() => { if (aerr) setTab('flow') }, [aerr])
  if (!w) return <div className="loading">{err ? <p className="err">{err}</p> : <i className="spin" />}</div>
  const lines = (w.script?.chapters ?? []).flatMap((c: any) => c.lines).length
  const tabs: { id: Tab; name: string; n?: string }[] = [{ id: 'flow', name: '流程' }, { id: 'course', name: '课程', n: lines ? `${lines} 句` : undefined }, { id: 'props', name: '属性' }]
  return <div className={`world ${side ? 'with-side' : ''}`}>
    <div className="wmain">
      <header className="whead"><h1>{w.world.title}</h1><p>{[w.world.audience && `给${w.world.audience}`, w.pitch].filter(Boolean).join('　·　') || '十分钟互动课'}</p></header>
      {err && <p className="err">{err}</p>}
      <Stage w={w} shots={shots} at={at} setAt={setAt} job={job} last={last} dismiss={() => setIds([])} />
    </div>
    {side && <aside className="side" aria-label="侧栏">
      <nav className="side-tabs" role="tablist">
        {tabs.map(t => <button key={t.id} role="tab" aria-selected={tab === t.id} className={tab === t.id ? 'on' : ''} onClick={() => setTab(t.id)}>{t.name}{t.n && <small>{t.n}</small>}</button>)}
        <span className="grow" /><button className="icon" aria-label="收起侧栏" data-tip="收起" onClick={() => setSide(false)}><I d={D.right} /></button>
      </nav>
      <div className="side-body">
        {tab === 'flow' && <Flow w={w} s={s} job={job} act={act} envOpen={envOpen} err={aerr} />}
        {tab === 'course' && <Chapters w={w} shots={shots} at={at} setAt={setAt} />}
        {tab === 'props' && <Props w={w} changed={n => { if (n !== slug) renamed(n); else void load() }} />}
      </div>
    </aside>}
  </div>
}

// ---------------------------------------------------------------- app

function Switcher({ worlds, cur, pick, home }: { worlds: any[]; cur: any; pick(slug: string): void; home(): void }) {
  const [open, setOpen] = useState(false), ref = useRef<HTMLDivElement>(null)
  useOutside(ref, () => setOpen(false), open); useEscape(() => setOpen(false), open)
  return <div className="switch" ref={ref}>
    <button className="crumb" aria-expanded={open} aria-haspopup="menu" onClick={() => setOpen(!open)}><b>{cur.title}</b><I d={D.down} s={13} /></button>
    {open && <div className="menu" role="menu">
      {worlds.map(w => <button key={w.slug} role="menuitem" className={w.slug === cur.slug ? 'on' : ''} onClick={() => { setOpen(false); pick(w.slug) }}><span className="mthumb"><Cover w={w} /></span><span className="grow"><b>{w.title}</b><small>{w.slug}</small></span>{w.slug === cur.slug && <I d={D.check} s={14} />}</button>)}
      <hr />
      <button role="menuitem" onClick={() => { setOpen(false); home() }}><span className="mthumb plus"><I d={D.plus} s={14} /></span><span className="grow"><b>新建世界</b></span></button>
    </div>}
  </div>
}

function App() {
  const [s, setS] = useState<any>(), [view, setView] = useState<string>(() => store.get('view')), [err, setErr] = useState(''), [env, setEnv] = useState(false), [side, setSide] = useState(() => store.get('side') !== '0')
  const load = useCallback(async (fresh = false) => { try { setS(await get(`state${fresh ? '?fresh=1' : ''}`)); setErr('') } catch (e: any) { setErr(e.message) } }, [])
  useEffect(() => { void load(); const t = setInterval(() => { if (!document.hidden) void load() }, 5000); return () => clearInterval(t) }, [load])
  useEffect(() => { store.set('view', view) }, [view])
  useEffect(() => { store.set('side', side ? '1' : '0') }, [side])
  const inst = useInstaller(s, load)
  if (!s) return <div className="plb"><div className="loading">{err ? <p className="err">{err}</p> : <i className="spin" />}</div></div>
  if (s.version !== __PLB_VERSION__) return <div className="plb"><div className="loading"><div className="stale"><b>PICO Lab 刚更新过</b><p>页面已经是 {__PLB_VERSION__}，后台还是 {s.version ?? '旧版'}。完全退出 DSH（⌘Q）再打开就好。</p></div></div></div>
  const worlds = s.worlds as any[], cur = worlds.find(w => w.slug === view), e = envOf(s)
  const go = (slug: string) => { setView(slug); void load() }
  return <div className="plb">
    <header className="top">
      <button className="brand" onClick={() => setView('')} data-tip={cur ? '回到全部世界' : undefined}><Mark /><b>{NAME}</b></button>
      {cur && <><span className="sep">/</span><Switcher worlds={worlds} cur={cur} pick={go} home={() => setView('')} /></>}
      <span className="grow" />
      {(cur || !e.need.length) && <button className={`envpill ${e.need.length ? 'need' : ''}`} onClick={() => setEnv(true)} data-tip={e.need.length ? '查看缺什么' : '这台电脑需要的东西都已装好'}>{inst.busy ? <i className="spin" /> : e.need.length ? <i className="dotw" /> : <I d={D.check} s={13} />}{inst.busy ? '正在安装' : e.need.length ? `环境还差 ${e.need.length} 样` : '环境就绪'}</button>}
      {cur && <button className={`text ${side ? 'on' : ''}`} aria-pressed={side} data-tip={side ? '收起侧栏' : '流程、课程、属性'} onClick={() => setSide(!side)}><I d={D.sliders} s={15} />侧栏</button>}
      {cur && <button className="text" onClick={() => setView('')}><I d={D.plus} s={14} />新建</button>}
    </header>
    <main className="page" key={cur?.slug ?? 'home'}>
      {err && <p className="err">{err}</p>}
      {cur ? <World key={cur.slug} slug={cur.slug} s={s} envOpen={() => setEnv(true)} side={side} setSide={setSide} renamed={go} />
        : <div className={`home ${worlds.length ? '' : 'solo'}`}>
          <Start created={go} solo={!worlds.length} />
          <EnvLine s={s} inst={inst} open={() => setEnv(true)} />
          {worlds.length > 0 && <Gallery worlds={worlds} pick={go} dir={s.worldsDir} />}
        </div>}
    </main>
    {env && <EnvSheet s={s} inst={inst} reload={load} close={() => setEnv(false)} />}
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
