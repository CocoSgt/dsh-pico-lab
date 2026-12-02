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
const file = (slug: string, k: 'shot' | 'line' | 'preview', v: string) => `/pico-lab/file?slug=${encodeURIComponent(slug)}&${k}=${encodeURIComponent(v)}`
const store = { get: (k: string) => { try { return localStorage.getItem(`pico-lab.${k}`) ?? '' } catch { return '' } }, set: (k: string, v: string) => { try { localStorage.setItem(`pico-lab.${k}`, v) } catch {} } }

const I = ({ d, s = 16 }: { d: string; s?: number }) => <svg viewBox="0 0 16 16" width={s} height={s} fill="none" stroke="currentColor" strokeWidth="1.4" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true"><path d={d} /></svg>
const D = {
  plus: 'M8 3v10M3 8h10', check: 'm3.5 8.5 3 3 6-7', x: 'm4 4 8 8M12 4l-8 8', play: 'M5 3.5v9l7-4.5z', stop: 'M4.5 4.5h7v7h-7z', copy: 'M5.5 5.5h7v7h-7zM3.5 10.5v-7h7',
  open: 'M2.5 5v7.5h11V6.5H8L6.5 5zM2.5 5V3.5h4L8 5', box: 'M8 2l5.5 3v6L8 14l-5.5-3V5zM2.5 5 8 8l5.5-3M8 8v6', send: 'M8 13V3.5M3.8 7.5 8 3.3l4.200 4.200',
  left: 'M10 3 5 8l5 5', right: 'm6 3 5 5-5 5', down: 'm3.5 6 4.5 4.5L12.500 6', refresh: 'M13 8a5 5 0 1 1-1.5-3.5M13 2.5V5h-2.5',
  folder: 'M2.5 4.5h4L8 6h5.5v6.5h-11z', mic: 'M8 2.5a2 2 0 0 1 2 2V8a2 2 0 0 1-4 0V4.5a2 2 0 0 1 2-2zM4.5 7.5a3.500 3.500 0 0 0 7 0M8 11v2.500',
  pen: 'M3 13l.6-2.900 7.200-7.200 2.300 2.300-7.200 7.200zM9.700 4l2.300 2.300', sliders: 'M2.5 5h6M11.500 5h2M2.5 11h2M7.500 11h6M10 3.500v3M6 9.500v3', grid: 'M2.5 2.5h4.500v4.500H2.500zM9 2.500h4.500v4.500H9zM2.500 9h4.500v4.500H2.500zM9 9h4.500v4.500H9z',
  pause: 'M5.5 3.5v9M10.5 3.5v9', prev: 'M11.5 3.5v9L5 8zM4 3.5v9', next: 'M4.5 3.5v9L11 8zM12 3.5v9', sound: 'M2.5 6.5H5l3.5-3v9L5 9.5H2.5zM11 6a3 3 0 0 1 0 4M12.5 4a5.500 5.500 0 0 1 0 8', mute: 'M2.5 6.5H5l3.5-3v9L5 9.5H2.5zM11 6.500l3 3M14 6.500l-3 3',
  gear: 'M8 5.500a2.500 2.500 0 1 0 0 5 2.500 2.500 0 0 0 0-5zM8 1.500v2M8 12.500v2M1.500 8h2M12.500 8h2M3.400 3.400l1.400 1.400M11.200 11.200l1.400 1.400M3.400 12.600l1.400-1.400M11.200 4.800l1.400-1.400', chat: 'M2.500 3.500h11V11H7l-2.500 2.500V11h-2z', out: 'M6.500 3.500h-3v9h9v-3M9.500 2.500h4v4M13.500 2.500 8 8',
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

function Cover({ w }: { w: any }) { return w.cover ? <img src={file(w.slug, w.coverFrom === 'preview' ? 'preview' : 'shot', w.cover)} alt="" loading="lazy" /> : <span className="blank"><b>{w.title}</b></span> }
function Gallery({ worlds, pick, dir }: { worlds: any[]; pick(slug: string): void; dir: string }) {
  return <section className="gallery">
    <div className="row"><h2>世界</h2><span className="count">{worlds.length}</span></div>
    <div className="cards">{worlds.map((w, i) => <button key={w.slug} className="wcard" style={{ animationDelay: `${Math.min(i, 8) * 40}ms` }} onClick={() => pick(w.slug)}>
      <span className="thumb"><Cover w={w} />{w.apk && <em>已打包</em>}</span>
      <b>{w.title}</b>
      <small>{[w.audience && `给${w.audience}`, w.shots ? `试玩过 · ${w.shots} 张画面` : '还没试玩'].filter(Boolean).join('　·　')}</small>
    </button>)}</div>
  </section>
}

// ---------------------------------------------------------------- world: the lesson as a timeline you can play

/** One beat of the preview: a chapter title or one picture of one narration line. Lines that have no picture yet still play (text and voice). */
interface Item { chapter: number | string; chTitle: string; key?: string; kind?: string; text: string; tag: string; shot?: string; from: 'shot' | 'preview'; audio?: boolean; lead?: boolean; title?: boolean; dur: number }
const clean = (t: unknown) => String(t ?? '').replace(/（[^）]*）/g, '').trim()
const short = (t: unknown, c: number | string) => { const x = clean(t).split(' · ')[0].trim(); return x === chapterName(c) ? '' : x }
const stem = (n: string) => n.replace(/^\d+_/, '').replace(/\.\w+$/, '')
function timeline(w: any): { items: Item[]; from: 'shot' | 'preview' | 'none'; frames: number } {
  const real = ((w.autoplay?.screenshots ?? []) as string[]).map(p => p.split('/').pop()!), names = real.length ? real : ((w.preview ?? []) as string[]), from = real.length ? 'shot' as const : 'preview' as const
  const chapters = (w.script?.chapters ?? []) as any[], keys = chapters.flatMap(c => c.lines.map((l: any) => l.key as string)).sort((a, b) => b.length - a.length)
  const byKey = new Map<string, string[]>(), titles = new Map<number, string>()
  for (const n of names) { const s = stem(n), t = /^title(\d+)$/.exec(s); if (t) { titles.set(Number(t[1]), n); continue } const k = keys.find(k => s === k || s.startsWith(`${k}_`)); if (k) byKey.set(k, [...(byKey.get(k) ?? []), n]) }
  const items: Item[] = []
  if (!chapters.length) for (const n of names) items.push({ chapter: 0, chTitle: '', text: stem(n), tag: '', shot: n, from, dur: 1.6 })
  for (const c of chapters) {
    const base = { chapter: c.chapter, chTitle: short(c.title, c.chapter), from }
    if (c.chapter !== 'intro') items.push({ ...base, title: true, text: clean(c.title), tag: '章节标题', shot: titles.get(c.chapter), dur: 2.2 })
    for (const l of c.lines) {
      const len = [...String(l.subtitle ?? '')].length, dur = l.audio ? Math.max(2, len / 4.2 + .8) : Math.max(2.6, len * .21), line = { ...base, key: l.key, kind: l.kind, text: l.subtitle, audio: !!l.audio }
      const shots = byKey.get(l.key) ?? []
      if (!shots.length) items.push({ ...line, shot: undefined, lead: true, tag: l.kind === '示' ? '等你动手' : '旁白', dur })
      shots.forEach((n, j) => { const rest = stem(n).slice(l.key.length + 1); items.push({ ...line, shot: n, lead: j === 0, dur: j === 0 ? dur : 1.5, tag: rest === 'near' ? '手靠近' : rest === 'ghost' ? '虚影手示范' : /^\d+$/.test(rest) ? '说完之后' : l.kind === '示' ? '等你动手' : '旁白' }) })
    }
  }
  return { items, from: names.length ? from : 'none', frames: items.filter(i => i.shot).length }
}
const shotUrl = (slug: string, it: Item) => file(slug, it.from === 'preview' ? 'preview' : 'shot', it.shot!)

/** Plays the timeline: pictures in order, the recorded voice where there is one, the subtitle's reading time where there is not. */
function usePlayer(items: Item[], slug: string) {
  const [at, setAt] = useState(0), [playing, setPlaying] = useState(false), [el, setEl] = useState(0), [muted, setMutedRaw] = useState(() => store.get('muted') === '1'), [touched, setTouched] = useState(false)
  const r = useRef({ at: 0, el: 0, items, muted, tried: -1 }); r.current.items = items; r.current.muted = muted
  const audio = useRef<HTMLAudioElement | null>(null)
  const hush = () => { audio.current?.pause(); audio.current = null }
  const go = useCallback((i: number, user = true) => { const n = Math.max(0, Math.min(r.current.items.length - 1, i)); hush(); r.current.at = n; r.current.el = 0; r.current.tried = -1; setAt(n); setEl(0); if (user) setTouched(true) }, [])
  const voice = () => {
    const s = r.current, it = s.items[s.at]; s.tried = s.at
    if (!it?.lead || !it.audio || !it.key || s.muted) return
    const a = new Audio(file(slug, 'line', it.key)); audio.current = a
    a.onerror = () => { if (audio.current === a) audio.current = null }
    void a.play().catch(() => { if (audio.current === a) audio.current = null })
  }
  useEffect(() => {
    if (!playing) { audio.current?.pause(); return }
    if (audio.current && r.current.tried === r.current.at) void audio.current.play().catch(() => {}); else voice()
    const id = setInterval(() => {
      const s = r.current, it = s.items[s.at]; if (!it) { setPlaying(false); return }
      if (s.tried !== s.at) voice()
      const a = audio.current; let done: boolean
      if (a) { s.el = a.currentTime; done = a.ended } else { s.el += .2; done = s.el >= it.dur }
      if (done) { hush(); if (s.at >= s.items.length - 1) { setPlaying(false); return } s.at += 1; s.el = 0; setAt(s.at); voice() }
      setEl(s.el)
    }, 200)
    return () => clearInterval(id)
  }, [playing, slug])
  useEffect(() => hush, [])
  useEffect(() => { if (at > items.length - 1) go(items.length - 1, false) }, [items.length])
  const starts = useMemo(() => { let t = 0; return items.map(i => { const s = t; t += i.dur; return s }) }, [items]), total = items.reduce((t, i) => t + i.dur, 0)
  return {
    at, el, playing, muted, touched, total, starts, pos: (starts[at] ?? 0) + Math.min(el, items[at]?.dur ?? 0), go,
    toggle: () => { setTouched(true); if (!playing && at >= items.length - 1 && items.length > 1) go(0); setPlaying(p => !p) }, pause: () => setPlaying(false),
    setMuted: (m: boolean) => { store.set('muted', m ? '1' : '0'); setMutedRaw(m); hush(); r.current.tried = -1 },
    seek: (t: number) => { let i = 0; while (i < items.length - 1 && starts[i + 1] <= t) i++; go(i) },
    chapter: (d: number) => { const cur = items[at]?.chapter, firsts = items.map((x, i) => i === 0 || x.chapter !== items[i - 1].chapter ? i : -1).filter(i => i >= 0), mine = firsts.filter(i => i <= at).pop() ?? 0; go(d > 0 ? firsts.find(i => i > at) ?? items.length - 1 : at > mine || cur === undefined ? mine : firsts.filter(i => i < mine).pop() ?? 0) },
  }
}
type Player = ReturnType<typeof usePlayer>

/** What the flow is doing right now, in words for the stage and the progress line. */
interface Phase { state: 'run' | 'bad' | 'env' | 'soon'; kind: 'open' | 'play' | 'deploy'; title: string; sub: string; line?: string; started?: string }

function Stage({ w, tl, p, phase, live, acts }: { w: any; tl: ReturnType<typeof timeline>; p: Player; phase?: Phase; live: boolean; acts: { log(): void; retry(): void; env(): void; fix(): void } }) {
  const [zoom, setZoom] = useState(false), bar = useRef<HTMLDivElement>(null), now = useNow(phase?.state === 'run'), slug = w.world.slug
  const items = tl.items, it = items[p.at]
  useEscape(() => setZoom(false), zoom)
  useEffect(() => { const k = (e: KeyboardEvent) => { if ((e.target as HTMLElement)?.closest?.('input,textarea,button,[role=slider]')) return; if (e.key === 'ArrowRight') p.go(p.at + 1); if (e.key === 'ArrowLeft') p.go(p.at - 1); if (e.key === ' ') { e.preventDefault(); p.toggle() } }; addEventListener('keydown', k); return () => removeEventListener('keydown', k) })
  // while nothing has been played, the stage says what is happening instead of showing an empty lesson
  const waiting = !!phase && tl.from === 'none' && !p.touched
  const seekAt = (e: { clientX: number }) => { const b = bar.current?.getBoundingClientRect(); if (b) p.seek(Math.max(0, Math.min(.9999, (e.clientX - b.left) / b.width)) * p.total) }
  const chapters = useMemo(() => { const out: { chapter: number | string; title: string; dur: number }[] = []; for (const i of items) { const l = out[out.length - 1]; if (l && l.chapter === i.chapter) l.dur += i.dur; else out.push({ chapter: i.chapter, title: i.chTitle, dur: i.dur }) } return out }, [items])
  const voiced = items.filter(i => i.lead && i.audio).length, lines = items.filter(i => i.lead).length
  const elapsed = phase?.started ? `已用 ${clock(now - new Date(phase.started).getTime())}` : ''
  return <div className={`stagebox ${zoom ? 'zoom' : ''}`}>
    <div className={`stage ${p.playing ? 'playing' : ''} ${!waiting && it && !p.playing && !p.touched ? 'fresh' : ''}`}>
      {waiting ? <div className={`st-wait ${phase!.state}`} role="status">
        {phase!.state === 'run' || phase!.state === 'soon' ? <span className="ring" /> : phase!.state === 'bad' ? <span className="badmark"><I d={D.x} s={18} /></span> : <span className="badmark warn"><I d={D.laptop} s={18} /></span>}
        <b>{phase!.title}</b>
        <span>{[elapsed, phase!.sub].filter(Boolean).join('　·　')}</span>
        {phase!.line && <small>{phase!.line}</small>}
        <div className="st-waitacts">
          {phase!.state === 'env' && <button className="glass text-b strong" onClick={acts.env}><I d={D.laptop} s={14} />补齐环境</button>}
          {phase!.state === 'bad' && <><button className="glass text-b strong" onClick={acts.retry}><I d={D.refresh} s={14} />重试</button><button className="glass text-b" onClick={acts.fix}><I d={D.chat} s={14} />让 Agent 看看</button></>}
          {(phase!.state === 'run' || phase!.state === 'bad') && <button className="glass text-b" onClick={acts.log}><I d={D.log} s={14} />日志</button>}
          {lines > 0 && <button className="glass text-b" onClick={p.toggle}><I d={D.play} s={13} />{voiced ? '先听一遍旁白' : '先看一遍台词'}</button>}
        </div>
        {phase!.state === 'run' && <i className="bar" />}
      </div> : !it ? <div className="st-wait"><b>{w.world.title}</b><span>{w.script?.error ? '台词表读不出来，让 Agent 看看 SCRIPT.md' : '还没有台词'}</span></div> : <>
        {it.shot ? <img key={it.shot} className="frame" src={shotUrl(slug, it)} alt={it.text} onClick={p.toggle} />
          : <button className="slide" key={`${p.at}`} onClick={p.toggle} aria-label={p.playing ? '暂停' : '播放'}><small>{chapterName(it.chapter)}{it.title ? '' : `　${it.chTitle}`}</small><b className={it.title ? 'big' : ''}>{it.text}</b>{!it.title && <em>{it.audio ? '这一句还没有画面，先听旁白' : '这一句还没有画面'}</em>}</button>}
        <div className="st-top">
          <span className="pill">{chapterName(it.chapter)}{it.chTitle && !it.title ? ` · ${it.chTitle}` : ''}{it.tag ? ` · ${it.tag}` : ''}</span>
          {phase?.state === 'run' && <span className="pill run"><i className="spin" />{phase.title}{elapsed ? ` · ${elapsed}` : ''}</span>}
          <span className="grow" />
          <span className="pill dim">{live ? `试玩中 · 已有 ${tl.frames} 张画面` : tl.from === 'shot' ? `试玩画面${w.auto?.playedAt ? ` · ${when(w.auto.playedAt)}` : ''}` : tl.from === 'preview' ? '示例自带的预览画面 · 试玩后换成你的' : '还没有画面 · 试玩后自动补上'}</span>
        </div>
        {!p.playing && !p.touched && <button className="poster" onClick={p.toggle} aria-label="播放预演"><span><I d={D.play} s={26} /></span><b>播放预演</b><small>{lines} 句旁白 · 约 {Math.max(1, Math.round(p.total / 60))} 分钟{voiced === lines && lines ? ' · 有配音' : voiced ? ` · ${voiced} 句有配音` : ' · 还没配音，按字幕走'}</small></button>}
        {it.key && it.shot && (p.playing || p.touched) && <p className="caption" key={`${p.at}`}>{it.text}</p>}
        <div className="ctl">
          <button className="cbtn" aria-label="上一章" data-tip="上一章" onClick={() => p.chapter(-1)}><I d={D.prev} /></button>
          <button className="cbtn main" aria-label={p.playing ? '暂停' : '播放'} onClick={p.toggle}><I d={p.playing ? D.pause : D.play} s={18} /></button>
          <button className="cbtn" aria-label="下一章" data-tip="下一章" onClick={() => p.chapter(1)}><I d={D.next} /></button>
          <span className="time">{clock(p.pos * 1000)} / {clock(p.total * 1000)}</span>
          <div className="scrub" ref={bar} role="slider" tabIndex={0} aria-label="进度" aria-valuemin={0} aria-valuemax={Math.round(p.total)} aria-valuenow={Math.round(p.pos)} aria-valuetext={`${chapterName(it.chapter)}，${clock(p.pos * 1000)}`}
            onPointerDown={e => { (e.currentTarget as HTMLElement).setPointerCapture(e.pointerId); seekAt(e) }} onPointerMove={e => { if (e.buttons & 1) seekAt(e) }}
            onKeyDown={e => { if (e.key === 'ArrowRight') { e.preventDefault(); p.go(p.at + 1) } if (e.key === 'ArrowLeft') { e.preventDefault(); p.go(p.at - 1) } if (e.key === ' ' || e.key === 'Enter') { e.preventDefault(); p.toggle() } }}>
            {chapters.map((c, i) => { const s = chapters.slice(0, i).reduce((t, x) => t + x.dur, 0), f = Math.max(0, Math.min(1, (p.pos - s) / c.dur)); return <span key={String(c.chapter)} className={it.chapter === c.chapter ? 'on' : ''} style={{ flexGrow: c.dur }} data-tip={`${chapterName(c.chapter)}${c.title ? ` · ${c.title}` : ''}`}><i style={{ width: `${f * 100}%` }} /></span> })}
          </div>
          <button className="cbtn" aria-label={p.muted ? '打开声音' : '静音'} aria-pressed={p.muted} data-tip={p.muted ? '打开声音' : '静音'} onClick={() => p.setMuted(!p.muted)}><I d={p.muted ? D.mute : D.sound} /></button>
          <button className="cbtn" aria-label={zoom ? '退出全屏' : '放大'} data-tip={zoom ? '退出（Esc）' : '放大看'} onClick={() => setZoom(!zoom)}><I d={zoom ? D.x : D.expand} /></button>
        </div>
      </>}
    </div>
  </div>
}

/** Every beat as a small picture, chapter by chapter: the quickest way to jump. */
function Reel({ slug, items, at, go }: { slug: string; items: Item[]; at: number; go(i: number): void }) {
  const box = useRef<HTMLDivElement>(null)
  useEffect(() => { box.current?.querySelector('.on')?.scrollIntoView({ block: 'nearest', inline: 'nearest', behavior: 'smooth' }) }, [at])
  const groups: { chapter: number | string; title: string; list: { it: Item; i: number }[] }[] = []
  items.forEach((it, i) => { const l = groups[groups.length - 1]; if (l && l.chapter === it.chapter) l.list.push({ it, i }); else groups.push({ chapter: it.chapter, title: it.chTitle, list: [{ it, i }] }) })
  return <div className="reel" ref={box} aria-label="全部画面">{groups.map(g => <section key={String(g.chapter)}>
    <h3>{chapterName(g.chapter)}{g.title && <span>{g.title}</span>}</h3>
    <div>{g.list.map(({ it, i }) => <button key={i} className={`${i === at ? 'on' : ''} ${it.shot ? '' : 'text'}`} aria-label={it.text} aria-current={i === at} onClick={() => go(i)}>{it.shot ? <img src={shotUrl(slug, it)} alt="" loading="lazy" /> : <span>{it.text}</span>}</button>)}</div>
  </section>)}</div>
}

// ---------------------------------------------------------------- world: progress, one short line

type StepId = 'open' | 'play' | 'write' | 'voice' | 'ship'
interface Step { id: StepId; name: string; mark: 'done' | 'run' | 'bad' | 'warn' | 'todo'; note?: string; body: ReactNode }
function Steps({ steps, cur, pop, setPop }: { steps: Step[]; cur?: StepId; pop?: StepId; setPop(id?: StepId): void }) {
  const ref = useRef<HTMLOListElement>(null)
  useOutside(ref, () => setPop(undefined), !!pop); useEscape(() => setPop(undefined), !!pop)
  return <ol className="steps" ref={ref} aria-label="进度">{steps.map((s, i) => <li key={s.id} className={`${s.mark} ${cur === s.id ? 'cur' : ''} ${s.id === 'ship' ? 'end' : ''}`}>
    {i > 0 && <span className="join" aria-hidden="true" />}
    <button className="step" aria-expanded={pop === s.id} aria-haspopup="dialog" onClick={() => setPop(pop === s.id ? undefined : s.id)}>
      <span className="bead">{s.mark === 'run' ? <i className="spin" /> : s.mark === 'done' ? <I d={D.check} s={11} /> : s.mark === 'bad' ? <I d={D.x} s={11} /> : s.mark === 'warn' ? '!' : s.id === 'ship' ? <I d={D.headset} s={13} /> : i + 1}</span>
      <b>{s.name}</b>{s.note && <small>{s.note}</small>}
    </button>
    {pop === s.id && <div className="steppop" role="dialog" aria-label={s.name}>{s.body}</div>}
  </li>)}</ol>
}

// ---------------------------------------------------------------- world: the conversation, right here

/** DSH's own conversation services, picked up when this DSH has them. */
const svc: { sessions?: any; uiConversation?: any; uiSession?: any; uiWorkspace?: any; workspaces?: any } = {}
const svcSubs = new Set<() => void>(); let svcN = 0
const useSvc = () => useSyncExternalStore(f => { svcSubs.add(f); return () => svcSubs.delete(f) }, () => svcN)
const NOSUB = () => () => {}
const useSource = (src?: { getSnapshot(): any; subscribe(f: () => void): () => void }) => useSyncExternalStore(src ? f => src.subscribe(f) : NOSUB, () => src?.getSnapshot())
const samePath = (a?: string, b?: string) => !!a && !!b && a.replace(/\/+$/, '') === b.replace(/\/+$/, '')

/** One DSH session per world: created with the first message, remembered in world.json, kept open while the world is on screen. */
function useChat(w: any, reload: () => void) {
  useSvc()
  const slug = w.world.slug as string, dir = w.world.dir as string, sid = w.world.session as string | undefined
  const [binding, setBinding] = useState<any>(), [gone, setGone] = useState(''), cur = useRef<{ id: string; ref: any; ready: Promise<any> }>()
  const detach = () => { try { cur.current?.ref.release() } catch {} cur.current = undefined; setBinding(undefined) }
  const attach = (id: string): Promise<any> => {
    if (cur.current?.id === id) return cur.current.ready
    detach()
    const ref = svc.sessions.retain(id, { source: 'picoLab' }), ready = Promise.resolve(ref.ready).then((b: any) => { if (cur.current?.ref === ref) setBinding(b); return b })
    cur.current = { id, ref, ready }; return ready
  }
  const can = !!svc.sessions?.retain && !!svc.sessions?.create
  useEffect(() => { if (sid && can && sid !== gone) attach(sid).catch(() => { detach(); setGone(sid) }) }, [sid, can])
  useEffect(() => detach, [])
  const source = useMemo(() => { try { return binding && svc.uiConversation ? svc.uiConversation.binding(binding).target('chat') : undefined } catch { return undefined } }, [binding, !!svc.uiConversation])
  const face = binding?.session, snap = useSource(face), view = useSource(source), status = useSource(svc.uiSession?.sessionStatus)
  const flat = view?.legacy ?? snap ?? {}
  const ensure = async () => {
    if (!can) throw new Error('这个版本的 DSH 里没有会话服务，更新 DSH 后再试')
    if (cur.current) return cur.current.ready
    if (sid && sid !== gone) try { return await attach(sid) } catch { detach() }
    let workspaceId: string | undefined
    try {
      const known = () => (svc.workspaces?.list?.getSnapshot().items ?? []).find((x: any) => samePath(x.path, dir))
      const ws = known() ?? await svc.workspaces?.create?.({ path: dir }).catch(() => known())
      workspaceId = ws?.workspaceId ?? ws?.id
      if (workspaceId && ws.title !== w.world.title) await svc.workspaces.rename?.(workspaceId, w.world.title).catch(() => {})
    } catch {}
    const id = await svc.sessions.create(workspaceId ? { workspaceId } : { cwd: dir })
    await post('session', { slug, session: id })
    const b = await attach(id)
    try { void b.session?.rename?.(`PICO Lab · ${w.world.title}`)?.catch?.(() => {}) } catch {}
    reload(); return b
  }
  const [sending, setSending] = useState(false), [err, setErr] = useState('')
  const send = async (a: { kind?: string; text?: string; line?: string; shot?: string; job?: string }) => {
    if (sending) return false
    setSending(true); setErr('')
    try {
      const b = await ensure()
      let first = true; try { first = !(svc.uiConversation?.binding(b).target('chat').getSnapshot()?.legacy?.nodes?.length) } catch {}
      const { message } = await post('ask', { slug, ...a, first })
      const r = await b.session.prompt([{ type: 'text', text: message }], 'queue')
      if (r && (r.ok === false || r.error)) throw new Error(r.error?.message ?? '没发出去')
      return true
    } catch (e: any) { setErr(e?.message ?? '没发出去'); return false } finally { setSending(false) }
  }
  const pend = sid ? status?.get?.(sid)?.pendingInteraction : undefined
  return {
    can, sid: binding ? sid : undefined, sending, err, send, running: !!snap?.running, promptError: snap?.promptError, pend,
    nodes: (Array.isArray(flat.nodes) ? flat.nodes : []) as any[], partial: flat.partial, calls: (flat.runningCalls ?? []) as any[],
    stop: () => { try { void face?.cancel() } catch {} }, openFull: () => { try { svc.uiWorkspace?.openSession?.(sid) } catch {} }, canOpen: !!svc.uiWorkspace?.openSession && !!sid,
  }
}
type Chat = ReturnType<typeof useChat>

const TOOLS: Record<string, string> = { pico_world_setup: '查环境', pico_world_create: '新建世界', pico_world_list: '看有哪些世界', pico_world_check: '核对台词和代码', pico_world_open: '准备 Unity', pico_world_autoplay: '自动试玩', pico_world_voice: '配音', pico_world_deploy: '装进头显', pico_world_jobs: '等后台任务', read: '读文件', write: '写文件', edit: '改文件', bash: '运行命令', grep: '搜索', glob: '找文件', ls: '看目录' }
const toolName = (n: string) => TOOLS[n] ?? TOOLS[n.toLowerCase()] ?? n
const kindOf = (b: any) => b?.kind ?? b?.type
const textOf = (blocks: any) => typeof blocks === 'string' ? blocks : (Array.isArray(blocks) ? blocks : []).filter(b => kindOf(b) === 'text').map(b => b.text ?? '').join('')
/** Just enough Markdown for an Agent's replies: paragraphs, lists, code, bold. */
function Md({ text }: { text: string }) {
  const inline = (s: string, k: number) => s.split(/(`[^`]+`|\*\*[^*]+\*\*)/g).map((x, i) => x.startsWith('`') && x.length > 2 ? <code key={`${k}.${i}`}>{x.slice(1, -1)}</code> : x.startsWith('**') && x.length > 4 ? <b key={`${k}.${i}`}>{x.slice(2, -2)}</b> : x)
  const out: ReactNode[] = [], parts = text.split(/```[^\n]*\n?/)
  parts.forEach((part, pi) => {
    if (pi % 2) { out.push(<pre key={pi}>{part.replace(/\n$/, '')}</pre>); return }
    let list: ReactNode[] = []
    const flush = (k: string) => { if (list.length) { out.push(<ul key={k}>{list}</ul>); list = [] } }
    part.split('\n').forEach((l, i) => {
      const k = `${pi}.${i}`, m = /^\s*(?:[-*•]|\d+[.、)])\s+(.*)$/.exec(l), h = /^#{1,6}\s+(.*)$/.exec(l)
      if (m) { list.push(<li key={k}>{inline(m[1], i)}</li>); return }
      flush(`u${k}`)
      if (h) out.push(<p key={k}><b>{inline(h[1], i)}</b></p>); else if (l.trim()) out.push(<p key={k}>{inline(l, i)}</p>)
    })
    flush(`e${pi}`)
  })
  return <>{out}</>
}

function ChatPane({ w, chat, seeing, say, setSay, phase, acts }: { w: any; chat: Chat; seeing?: Item; say: string; setSay(v: string): void; phase?: Phase; acts: { retry(): void; fix(): void; log(): void; env(): void; front(): void } }) {
  const mark = '— PICO Lab 附带的说明 —', [withLine, setWithLine] = useState(true), list = useRef<HTMLDivElement>(null), ta = useRef<HTMLTextAreaElement>(null)
  const partial = textOf(chat.partial?.blocks).trim(), live = [...(Array.isArray(chat.partial?.blocks) ? chat.partial.blocks : []).filter((b: any) => kindOf(b) === 'tool-call').map((b: any) => b.name), ...chat.calls.map((c: any) => c.name ?? c.toolName)].filter(Boolean) as string[]
  useEffect(() => { const l = list.current; if (l) l.scrollTop = l.scrollHeight }, [chat.nodes.length, partial.length, chat.running, live.length, !!chat.pend, phase?.title])
  useEffect(() => { const t = ta.current; if (t) { t.style.height = '0'; t.style.height = `${Math.min(140, t.scrollHeight)}px` } }, [say])
  const line = withLine && seeing?.key ? seeing : undefined
  const go = async (a: any) => { if (await chat.send(a)) { if (!a.kind) setSay('') } }
  const submit = () => { const text = say.trim(); if (text && !chat.sending) void go({ text, line: line?.key, shot: line?.shot }) }
  // rows: the author's words, the Agent's words, and each run of tool calls folded into one line
  const rows: ReactNode[] = []; let tools: string[] = []
  const flush = (k: string) => { if (!tools.length) return; const names = [...new Set(tools.map(toolName))]; rows.push(<div className="msg tool" key={k}><I d={D.gear} s={13} /><span>{names.slice(0, 3).join('、')}{names.length > 3 ? ` 等 ${tools.length} 步` : tools.length > names.length ? ` · ${tools.length} 步` : ''}</span></div>); tools = [] }
  chat.nodes.forEach((n: any, i: number) => {
    if (n.kind === 'user') { flush(`t${i}`); const full = textOf(n.content ?? n.blocks ?? n.text), cut = full.indexOf(mark), text = (cut >= 0 ? full.slice(0, cut) : full).trim(); if (text) rows.push(<div className="msg me" key={i}><p>{text}</p>{cut >= 0 && <small data-tip="随这句话一起发给 Agent：世界在哪、先读什么、改完怎么核对">带上了世界说明</small>}</div>) }
    else if (n.kind === 'assistant') for (const [j, b] of ((n.blocks ?? []) as any[]).entries()) { const k = kindOf(b); if (k === 'text' && b.text?.trim()) { flush(`t${i}.${j}`); rows.push(<div className="msg bot" key={`${i}.${j}`}><Md text={b.text.trim()} /></div>) } else if (k === 'tool-call' && b.name) tools.push(b.name) }
    else if (n.kind === 'turn-error') { flush(`t${i}`); rows.push(<div className="msg bad" key={i}>{String(n.message ?? n.error?.message ?? n.error ?? '这一轮出错了')}</div>) }
  })
  if (!chat.running) flush('tend'); else tools.push(...live)
  const lines = (w.script?.chapters ?? []).flatMap((c: any) => c.lines), voiced = lines.filter((l: any) => l.audio).length
  const empty = !rows.length && !chat.running
  const ideas: { label: string; run(): void }[] = [
    ...(!w.written ? [{ label: '把整堂课写出来', run: () => void go({ kind: 'write' }) }] : []),
    ...(w.written ? [{ label: '开场太慢了，紧凑一点', run: () => { setSay('开场太慢了，紧凑一点'); ta.current?.focus() } }] : []),
    ...(seeing?.key ? [{ label: '这一句太长了，精简一下', run: () => { setSay('这一句太长了，精简一下'); ta.current?.focus() } }] : []),
    ...(w.written && lines.length && voiced < lines.length ? [{ label: '给这堂课配音', run: () => void go({ kind: 'voice' }) }] : []),
    { label: '换一种动手的方式', run: () => { setSay('这一章换一种动手的方式：'); ta.current?.focus() } },
  ]
  return <div className="chat">
    {chat.canOpen && <button className="chat-full text" onClick={chat.openFull} data-tip="到 DSH 的对话页里看这段对话">在完整对话里打开<I d={D.out} s={12} /></button>}
    <div className="msgs" ref={list} aria-live="polite">
      {empty && <div className="chat-empty"><b>戴上头显看完，回来直接说</b><p>这里就是和 Agent 的对话。说哪里不对、想怎么改，剩下的自己往下走。</p>
        <ol className="loop"><li><span><I d={D.headset} s={18} /></span><b>戴上看</b><small>在头显里把课上一遍</small></li><li><span><I d={D.chat} s={18} /></span><b>回来说</b><small>哪里不对，想怎么改</small></li><li><span><I d={D.pen} s={18} /></span><b>Agent 改</b><small>改完先在电脑上走一遍</small></li><li><span><I d={D.send} s={18} /></span><b>自动装回头显</b><small>没连头显就打出安装包</small></li></ol>
        <div className="chips">{ideas.slice(0, 3).map(x => <button key={x.label} disabled={chat.sending || !chat.can} onClick={x.run}>{x.label}</button>)}</div></div>}
      {rows}
      {chat.running && <>
        {tools.length > 0 && <div className="msg tool on"><i className="spin" /><span>{toolName(tools[tools.length - 1])}{tools.length > 1 ? ` · 第 ${tools.length} 步` : ''}</span></div>}
        {partial ? <div className="msg bot"><Md text={partial} /></div> : !tools.length && <div className="msg bot thinking"><i /><i /><i /></div>}
      </>}
      {chat.pend && (chat.pend.kind === 'approval' ? <div className="msg ask" role="alertdialog" aria-label="Agent 在等你同意">
        <b>Agent 想做这件事，等你同意</b><p>{chat.pend.reason ?? chat.pend.displayReason?.zh ?? chat.pend.displayReason?.en ?? toolName(chat.pend.toolName)}</p>
        <div className="row"><button className="solid small" onClick={() => void chat.pend.answer('allowed-once')}>同意</button><button className="line small" onClick={() => void chat.pend.answer('rejected')}>不同意</button></div>
      </div> : <div className="msg ask"><b>Agent 在等你回答</b><div className="row"><button className="solid small" onClick={chat.openFull}>去回答</button></div></div>)}
      {(chat.err || chat.promptError) && <div className="msg bad" role="alert">{chat.err || String(chat.promptError?.message ?? chat.promptError?.error?.message ?? '没发出去')}</div>}
    </div>
    {w.blocked && (w.blocked.wait || phase?.state !== 'run') && <div className={`msg now ${w.blocked.wait ? 'bad' : 'run'}`} role="alert">
        <span className="nowdot"><I d={D.laptop} s={11} /></span>
        <div className="grow"><b>{w.blocked.wait ? `Unity 在等你：${w.blocked.hint}` : w.blocked.busy ? `Unity 正在忙，命令先等着` : w.blocked.windows.length ? 'Unity 弹出了一个窗口' : 'Unity 暂时不接命令'}</b>
          <small>{w.blocked.windows.length ? `窗口：「${w.blocked.windows.join('」「')}」` : '多半是弹了窗等人处理，或者窗口被挪到了别的桌面'}。处理完自动接着往下走。</small></div>
        <button className="solid small" onClick={acts.front}>切到 Unity</button>
      </div>}
    {phase && phase.state !== 'soon' && <div className={`msg now ${phase.state}`} role="status">
        {phase.state === 'run' ? <i className="spin" /> : <span className="nowdot"><I d={phase.state === 'bad' ? D.x : D.laptop} s={11} /></span>}
        <div className="grow"><b>{phase.title}</b>{phase.sub && <small>{phase.sub}</small>}</div>
        {phase.state === 'bad' && <><button className="solid small" onClick={acts.retry}>重试</button><button className="line small" onClick={acts.fix}>让 Agent 看看</button></>}
        {phase.state === 'env' && <button className="solid small" onClick={acts.env}>补齐环境</button>}
        {phase.state !== 'env' && <button className="text" onClick={acts.log}>日志</button>}
      </div>}
    <div className={`composer ${chat.sending ? 'busy' : ''}`}>
      {seeing?.key && <button className={`seeing ${withLine ? 'on' : ''}`} aria-pressed={withLine} data-tip={withLine ? '发的时候告诉 Agent 你正在看这一句；点一下不带' : '点一下，带上正在看的这一句'} onClick={() => setWithLine(!withLine)}><I d={withLine ? D.check : D.plus} s={11} /><span>正在看　{chapterName(seeing.chapter)} ·「{seeing.text}」</span></button>}
      <div className="box">
        <textarea ref={ta} rows={1} value={say} disabled={!chat.can} placeholder={chat.can ? (empty ? '比如：第 2 章太长了；把方块换成苹果' : '戴上看完，说说哪里要改…') : '这个版本的 DSH 接不上对话'} aria-label="对 Agent 说"
          onChange={e => setSay(e.target.value)} onKeyDown={e => { if (e.key === 'Enter' && !e.shiftKey && !e.nativeEvent.isComposing) { e.preventDefault(); submit() } }} />
        {chat.running && !say.trim() ? <button className="go stop" aria-label="停下" data-tip="让 Agent 停下" onClick={chat.stop}><I d={D.stop} s={14} /></button>
          : <button className="go" disabled={!say.trim() || chat.sending || !chat.can} aria-label="发送" data-tip="发送（回车）" onClick={submit}>{chat.sending ? <i className="spin" /> : <I d={D.send} s={16} />}</button>}
      </div>
    </div>
  </div>
}

// ---------------------------------------------------------------- world: chapters

function Chapters({ w, items, at, go, pause }: { w: any; items: Item[]; at: number; go(i: number): void; pause(): void }) {
  const [playing, setPlaying] = useState<string>(), audio = useRef<HTMLAudioElement | null>(null), slug = w.world.slug, box = useRef<HTMLElement>(null)
  const play = (key: string) => { audio.current?.pause(); if (playing === key) { setPlaying(undefined); return } pause(); const a = new Audio(file(slug, 'line', key)); a.onended = () => setPlaying(undefined); void a.play(); audio.current = a; setPlaying(key) }
  useEffect(() => () => audio.current?.pause(), [])
  const onKey = items[at]?.key
  useEffect(() => { box.current?.querySelector('.ln.on')?.scrollIntoView({ block: 'nearest', behavior: 'smooth' }) }, [onKey])
  const chapters = (w.script?.chapters ?? []) as any[], problems = (w.check?.problems ?? []) as string[]
  const lines = chapters.flatMap(c => c.lines), voiced = lines.filter((l: any) => l.audio).length
  const KIND: Record<string, string> = { 讲: '讲', 示: '动手', 续: '接着讲' }, TIP: Record<string, string> = { 讲: '旁白', 示: '停下来等观众动手，这句是提示', 续: '动手之后接着讲' }
  if (w.script?.error) return <section className="chapters"><p className="err">{w.script.error}</p></section>
  return <section className="chapters" ref={box as any}>
    <p className="mut small">{chapters.length} 章　·　{lines.length} 句旁白　·　{voiced === lines.length && lines.length ? '都有录音' : `${voiced} 句有录音`}　·　点一句，舞台跳到那里</p>
    {problems.length > 0 && <ul className="problems"><li><b>台词表和代码有 {problems.length} 处对不上</b></li>{problems.map((p, i) => <li key={i}>{p}</li>)}</ul>}
    <div className="chlist">{chapters.map((c, ci) => {
      const ti = items.findIndex(s => s.chapter === c.chapter)
      return <div key={String(c.chapter)} className="ch">
        <button className="ch-head" disabled={ti < 0} onClick={() => go(ti)}><span className="no">{c.chapter === 'intro' ? '序' : String(ci + (chapters[0]?.chapter === 'intro' ? 0 : 1)).padStart(2, '0')}</span><b>{clean(c.title)}</b><small>{c.lines.length} 句</small></button>
        <div className="ch-lines">{c.lines.map((l: any) => {
          const i = items.findIndex(x => x.key === l.key), on = onKey === l.key
          return <div key={l.key} className={`ln ${on ? 'on' : ''} ${l.audio ? '' : 'mute'}`}>
            {l.audio ? <button className="icon small" aria-label={`播放 ${l.key}`} data-tip={playing === l.key ? '停止' : '听这一句'} onClick={() => play(l.key)}><I d={playing === l.key ? D.stop : D.play} s={13} /></button> : <span className="icon small off" data-tip="还没有录音，上课时字幕按字数停留"><I d={D.mic} s={13} /></span>}
            <span className={`kind k-${l.kind}`} data-tip={TIP[l.kind]}>{KIND[l.kind] ?? l.kind}</span>
            <button className="tx" disabled={i < 0} aria-current={on} onClick={() => go(i)}>{l.subtitle}</button>
          </div>
        })}</div>
      </div>
    })}</div>
  </section>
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
function Props({ w, s, changed }: { w: any; s: any; changed(slug: string): void }) {
  const info = w.world, save = (k: string) => async (v: string) => { const r = await post('update', { slug: info.slug, set: { [k]: v } }); changed(r.slug) }
  const lock = w.locked ? '已经在 Unity 里打开过，改它会让工程对不上' : undefined
  return <div className="props">
    <Field label="课名" value={info.title} save={save('title')} hint={w.editor ? '改了之后 Unity 会重新编译一次' : undefined} />
    <Field label="给谁上" value={info.audience ?? ''} save={save('audience')} />
    <Field label="一句话" value={w.pitch ?? ''} save={save('pitch')} area hint="这堂课让人真正弄懂的那一件事" />
    <Field label="英文名" value={info.slug} save={save('slug')} mono lock={lock} hint={lock ? undefined : '工程目录的名字：小写字母、数字、连字符'} />
    <Field label="包名" value={info.packageId} save={save('packageId')} mono lock={lock} hint={lock ? undefined : '头显里用它区分应用'} />
    <Field label="安装包另存到" value={info.apkDir ?? ''} save={save('apkDir')} mono hint={`每次打包后抄一份到这个文件夹，比如 ~/Desktop。不填就只放在世界目录的 Builds 里`} />
    <dl>
      <dt>模板</dt><dd>{info.from === 'llm-lesson' ? '示例《走进大模型》' : '一句话新建'}</dd>
      <dt>创建</dt><dd>{when(info.created)}</dd>
      <dt>位置</dt><dd className="path">{info.dir}</dd>
      <dt>世界都放在</dt><dd className="path">{s.worldsDir}<small>在 DSH 的 设置 → 插件 → PICO Lab 里改，改完新建的世界放到新位置</small></dd>
    </dl>
    <button className="line small" onClick={() => void post('reveal', { slug: info.slug })}><I d={D.folder} s={14} />在访达中显示</button>
  </div>
}

type Tab = 'stage' | 'course' | 'props'
const STEPNAME = { open: '准备 Unity', play: '自动试玩', deploy: '装进头显', install: '安装' } as Record<string, string>
const reason = (o?: string) => { const ls = logText(o).split('\n').map(l => l.trim()).filter(Boolean); return (ls.filter(l => /error|exception|失败|not |no |refus|timed? ?out/i.test(l)).slice(-2).join('；') || ls.pop() || '').slice(0, 220) }

function World(p: { slug: string; s: any; envOpen(): void; side: boolean; setSide(v: boolean): void; renamed(slug: string): void }) {
  const [w, setW] = useState<any>(), [err, setErr] = useState(''), [fast, setFast] = useState(false)
  const load = useCallback(async () => { try { setW(await get(`world?slug=${encodeURIComponent(p.slug)}`)); setErr('') } catch (e: any) { setErr(e.message) } }, [p.slug])
  useEffect(() => { void load(); const t = setInterval(() => { if (!document.hidden) void load() }, fast ? 2500 : 5000); return () => clearInterval(t) }, [load, fast])
  if (!w) return <div className="loading">{err ? <p className="err">{err}</p> : <i className="spin" />}</div>
  return <Desk {...p} w={w} load={load} err={err} setFast={setFast} />
}

function Desk({ slug, s, w, load, err, setFast, envOpen, side, setSide, renamed }: { slug: string; s: any; w: any; load(): Promise<void>; err: string; setFast(v: boolean): void; envOpen(): void; side: boolean; setSide(v: boolean): void; renamed(slug: string): void }) {
  const [tab, setTabRaw] = useState<Tab>(() => { const t = store.get('tab'); return t === 'course' || t === 'props' ? t : 'stage' })
  const setTab = (t: Tab) => { setTabRaw(t); store.set('tab', t); setSide(true) }
  const [aerr, setAerr] = useState(''), [ids, setIds] = useState<string[]>([]), [pop, setPop] = useState<StepId>(), [logOpen, setLogOpen] = useState(false), [say, setSay] = useState('')
  const [autoOn, setAutoRaw] = useState(() => store.get('auto') !== '0'), [shipOn, setShipRaw] = useState(() => store.get('ship') !== '0'), [prompts, setPrompts] = useState<any>(), [ploading, setPloading] = useState(false)
  const runKey = (w.running ?? []).map((r: any) => r.id).join()
  useEffect(() => { if (runKey) setIds(x => [...new Set([...x, ...runKey.split(',')])]) }, [runKey])
  const jobs = useJobs(ids, () => void load())
  const job = jobs.find(j => j.state === 'running') ?? (w.running?.[0] && !jobs.some(j => j.id === w.running[0].id) ? { ...w.running[0], state: 'running', output: '' } : undefined)
  useEffect(() => { setFast(!!job) }, [!!job])
  const now = useNow(!!job || !!w.auto?.settling)
  const tl = useMemo(() => timeline(w), [(w.autoplay?.screenshots ?? []).join(), (w.preview ?? []).join(), JSON.stringify(w.script ?? null)])
  const p = usePlayer(tl.items, slug), chat = useChat(w, () => void load())
  // 一句话建好的世界，马上交给 Agent 按这句话写整堂课（直入主题、按主题选背景）；每个世界只自动发一次
  useEffect(() => {
    if (w.written || w.world.from !== 'starter' || w.world.session || !chat.can || chat.running || chat.sending) return
    if (store.get(`autowrite.${slug}`)) return
    store.set(`autowrite.${slug}`, '1'); void chat.send({ kind: 'write' })
  }, [slug, w.written, !!w.world.session, chat.can])
  const act = (route: string, body: any = {}) => { setAerr(''); return post(route, { slug, ...body }).then(r => { if (r.job) setIds(x => [...new Set([...x, r.job])]); void load() }, e => setAerr(e.message)) }

  // the flow runs by itself: open Unity, play the lesson, play again when the course changed. Voice and headset never start on their own.
  const st = w.auto ?? {}, fired = useRef('')
  useEffect(() => {
    const due = st.step === 'deploy' ? shipOn : (st.step === 'open' || st.step === 'play') && autoOn
    if (!due || job) return
    // the Agent is still writing: playing or packing a half-written lesson is wasted (Unity is fine to get ready meanwhile)
    if ((st.step === 'play' || st.step === 'deploy') && (chat.running || chat.sending)) return
    const token = `${st.step}:${st.ship}:${st.changedAt}:${st.playedAt}:${w.editor ? 1 : 0}:${(w.ship?.heads ?? []).join()}`
    if (fired.current === token) return
    fired.current = token; void act('advance', { ship: shipOn })
  }, [autoOn, shipOn, !!job, st.step, st.ship, st.changedAt, st.playedAt, !!w.editor, (w.ship?.heads ?? []).join(), chat.running || chat.sending])

  const e = envOf(s), lines = (w.script?.chapters ?? []).flatMap((c: any) => c.lines), voiced = lines.filter((l: any) => l.audio).length, voicedAll = lines.length > 0 && voiced === lines.length
  const ship = w.ship ?? {}, heads = (ship.heads ?? []) as string[], ap = w.autoplay ?? {}
  const jk: string | undefined = job ? job.kind ?? (/打开/.test(job.title) ? 'open' : /试玩/.test(job.title) ? 'play' : 'deploy') : undefined
  const opening = jk === 'open' || ((jk === 'play' || jk === 'deploy') && !w.editor && !/== ready/.test(job.output ?? ''))
  const failed = !job ? st.failed : undefined, firstOpen = !w.sdk?.ok
  const phase: Phase | undefined = job
    ? opening ? { state: 'run', kind: 'open', title: '正在准备 Unity', sub: firstOpen ? '第一次要下载 PICO XR SDK、导入资源，约 10–16 分钟。好了会自动试玩，不用守着' : '大约一分钟，好了会自动接着往下走', line: lastLine(job.output), started: job.started }
      : jk === 'play' ? { state: 'run', kind: 'play', title: '正在自动试玩', sub: '把整堂课走一遍，每句旁白留一张画面', line: lastLine(job.output), started: job.started }
      : { state: 'run', kind: 'deploy', title: /== install|launched/.test(job.output ?? '') ? '正在装进头显' : '正在打包', sub: /^打包/.test(job.title) ? '没连头显，先打出安装包' : '打好之后装进头显并启动', line: lastLine(job.output), started: job.started }
    : failed ? { state: 'bad', kind: failed.kind, title: `${STEPNAME[failed.kind] ?? '这一步'}没有成功`, sub: reason(failed.output) || '看一下日志，多半能看出是哪一步出的问题' }
    : st.step === 'env' ? { state: 'env', kind: 'open', title: `这台电脑还差 ${e.need.length || 1} 样`, sub: '补齐之后会自动准备 Unity、自动试玩' }
    : st.step === 'deploy' ? (shipOn ? { state: 'soon', kind: 'deploy', title: st.ship === 'build' ? '马上开始打包' : '马上装进头显', sub: '' } : undefined)
    : autoOn && st.step ? { state: 'soon', kind: st.step, title: st.step === 'open' ? '马上开始准备 Unity' : '马上开始自动试玩', sub: '' } : undefined
  const live = phase?.state === 'run' && phase.kind === 'play' && tl.from === 'shot'
  useEffect(() => { if (live && !p.playing && !p.touched) { let i = tl.items.length - 1; while (i > 0 && !tl.items[i].shot) i--; p.go(i, false) } }, [live, tl.frames])
  void now
  const used = job ? clock(Date.now() - new Date(job.started).getTime()) : ''
  const retry = () => { setPop(undefined); void act('advance', { retry: true }) }
  const fix = () => { setPop(undefined); setLogOpen(false); if (failed) void chat.send({ kind: 'fix', job: failed.id }) }
  const tell = (kind: string) => { setPop(undefined); void chat.send({ kind }) }
  const setShip = (v: boolean) => { setShipRaw(v); store.set('ship', v ? '1' : '0') }
  const fresh = !!ship.installedFor && !!st.changedAt && ship.installedFor >= st.changedAt, built = !!ship.builtFor && !!st.changedAt && ship.builtFor >= st.changedAt
  const setAuto = (v: boolean) => { setAutoRaw(v); store.set('auto', v ? '1' : '0') }
  const badActs = <><button className="solid small" onClick={retry}><I d={D.refresh} s={13} />重试</button><button className="line small" onClick={fix}><I d={D.chat} s={13} />让 Agent 看看</button><button className="text" onClick={() => { setPop(undefined); setLogOpen(true) }}><I d={D.log} s={14} />日志</button></>
  const logBtn = <button className="text" onClick={() => { setPop(undefined); setLogOpen(true) }}><I d={D.log} s={14} />日志</button>
  const mark = (k: 'open' | 'play' | 'deploy', idle: Step['mark']): Step['mark'] => phase?.kind === k ? (phase.state === 'bad' ? 'bad' : phase.state === 'env' ? 'warn' : 'run') : idle
  const playStep: Step = { id: 'play', name: '试玩自检', mark: mark('play', st.playedAt && !st.stale ? 'done' : 'todo'), note: phase?.kind === 'play' ? (phase.state === 'run' ? used : phase.state === 'bad' ? '没成功' : undefined) : st.stale ? (st.settling ? `${st.settling} 秒后` : '课改过') : undefined,
    body: <><p>{phase?.kind === 'play' && phase.state === 'bad' ? phase.sub : phase?.kind === 'play' && phase.state === 'run' ? '正在编辑器里把整堂课走一遍：要动手的地方由虚影手示范，每句旁白留一张画面。' : ap.finished ? `${when(st.playedAt)} 走完 ${ap.chapters?.length ?? 0} 章，3 倍速用了 ${ap.seconds} 秒${ap.skippedWaits?.length ? `，${ap.skippedWaits.length} 处动手由虚影手代做` : ''}。${st.stale ? '之后课改过，会自动再走一遍。' : ''}` : '课每次改完，先在电脑上自动走一遍，确认没坏再打包。右边“预演”里能瞄一眼画面。'}</p>
      <div className="acts">{phase?.kind === 'play' && phase.state === 'bad' ? badActs : phase?.kind === 'play' && phase.state === 'run' ? logBtn : <button className="line small" disabled={!!job || !s.deps.ok && !w.editor} onClick={() => { setPop(undefined); void act('advance', { force: 'play' }) }}><I d={D.refresh} s={13} />{ap.finished ? '再走一遍' : '现在走一遍'}</button>}
        <span className="grow" /><label className="toggle" data-tip="关掉后，准备 Unity 和试玩都等你点"><input type="checkbox" checked={autoOn} onChange={ev => setAuto(ev.target.checked)} /><i />自动</label></div></> }
  const shipNote = phase?.kind === 'deploy' ? (phase.state === 'run' ? `${phase.title.replace('正在', '')} ${used}` : phase.state === 'bad' ? '没成功' : phase.title)
    : ship.protected ? '受保护' : heads.length ? (ship.installedAt && heads.includes(ship.serial) ? `已装进头显 · ${when(ship.installedAt).replace(/^.*? /, '')}${fresh ? '' : ' · 课改过'}` : `连着 ${heads.length} 台头显`) : w.apk ? `没连头显 · 安装包 ${when(w.apk.at).replace(/^.*? /, '')}` : '没连头显'
  const steps: Step[] = [
    { id: 'open', name: '准备 Unity', mark: mark('open', w.editor ? 'done' : 'todo'), note: phase?.kind === 'open' ? (phase.state === 'run' ? used : phase.state === 'env' ? `差 ${e.need.length || 1} 样` : phase.state === 'bad' ? '没成功' : undefined) : undefined,
      body: <><p>{phase?.kind === 'open' ? (phase.state === 'bad' ? phase.sub : phase.state === 'env' ? `还差：${e.need.map((d: any) => d.name).join('、') || '环境'}。补齐后自动继续。` : `${phase.title}。${phase.sub}。`) : w.editor ? '编辑器开着，试玩和打包随时能做。闲置十分钟会自动存盘关掉，省内存。' : '编辑器现在关着（闲置的会自动关掉，省内存）。要试玩、打包时会自动打开，也可以现在就开。'}</p>
        <div className="acts">{phase?.kind === 'open' && phase.state === 'bad' ? badActs : phase?.kind === 'open' && phase.state === 'env' ? <button className="solid small" onClick={() => { setPop(undefined); envOpen() }}><I d={D.laptop} s={13} />补齐环境</button> : phase?.kind === 'open' && phase.state === 'run' ? logBtn : !w.editor && !job ? <button className="line small" onClick={() => { setPop(undefined); void act('advance', { force: 'open' }) }}><I d={D.open} s={13} />在 Unity 里打开</button> : null}</div></> },
    { id: 'write', name: '写课', mark: chat.running ? 'run' : w.written ? 'done' : 'todo', note: chat.running ? 'Agent 在写' : w.written ? undefined : '还没写',
      body: <><p>{w.written ? '章节和台词由对话里的 Agent 来改。戴上头显看完，回来把想法直接说给它。' : '现在只有开场。建好世界时已经让 Agent 按你那句话写整堂课；没开始的话，在对话里说一句想讲什么就行。'}</p>
        <div className="acts">{!w.written && <button className="solid small" disabled={chat.sending || !chat.can} onClick={() => tell('write')}><I d={D.pen} s={13} />让 Agent 写整堂课</button>}</div></> },
    { id: 'voice', name: '配音', mark: voicedAll ? 'done' : 'todo', note: lines.length ? `${voiced}/${lines.length}` : undefined,
      body: <><p>{lines.length ? `${voiced} / ${lines.length} 句有录音。` : '还没有台词。'}配音要花 LibLib 积分，Agent 会先在对话里问你，你同意了才生成。没配音时课也能上，字幕按字数停留。</p>
        <div className="acts"><button className={voicedAll ? 'line small' : 'solid small'} disabled={chat.sending || !chat.can || !lines.length} onClick={() => tell('voice')}><I d={D.mic} s={13} />让 Agent 配音</button>
          <button className="text" disabled={ploading} data-tip="只生成文字，不花积分" onClick={() => { setPloading(true); setAerr(''); void post('prompts', { slug }).then(r => { setPop(undefined); setPrompts(r) }, er => setAerr(er.message)).finally(() => setPloading(false)) }}>{ploading ? <i className="spin" /> : <I d={D.log} s={14} />}看每章提示词</button></div></> },
    playStep,
    { id: 'ship', name: heads.length ? '头显' : '安装包', mark: mark('deploy', ship.protected ? 'todo' : heads.length ? (fresh && heads.includes(ship.serial) ? 'done' : 'todo') : built ? 'done' : 'todo'), note: shipNote,
      body: <>
        <dl className="shipfacts">
          <dt>头显</dt><dd>{heads.length ? `连着 ${heads.length} 台${heads.length > 1 ? `（${heads.map(h => h.slice(-4)).join('、')}）` : ''}` : '没连。打开头显的开发者模式，用 USB 连上电脑，并在头显里允许 USB 调试'}</dd>
          <dt>装进去的</dt><dd>{ship.installedAt ? `${when(ship.installedAt)} 装的，是 ${when(ship.installedFor)} 改完的那一版${fresh ? '，就是现在这版' : '；之后课又改过'}` : '还没装过'}</dd>
          <dt>安装包</dt><dd>{w.apk ? <>{when(w.apk.at)} 打的{built ? '' : '，比课旧'}<button className="text" onClick={() => void post('reveal', { slug, path: `Builds/${slug}.apk` })}><I d={D.folder} s={14} />在访达中显示</button></> : '还没打过'}</dd>
        </dl>
        {ship.protected ? <p className="err">这个包名受保护，不会从这里打包安装。到“属性”里换一个包名。</p> : phase?.kind === 'deploy' && phase.state === 'bad' ? <><p className="err">{phase.sub}</p><div className="acts">{badActs}</div></> : <div className="acts">
          {heads.length > 1 ? heads.map(h => <button key={h} className="solid small" disabled={!!job} onClick={() => { setPop(undefined); void act('deploy', { serial: h }) }}><I d={D.send} s={13} />装进 {h.slice(-4)}</button>)
            : <button className="solid small" disabled={!!job || !heads.length} data-tip={!heads.length ? '还没连上头显' : '打包、装进头显并启动'} onClick={() => { setPop(undefined); void act('deploy') }}><I d={D.send} s={13} />现在装</button>}
          <button className="line small" disabled={!!job} data-tip="只打出安装包，不往头显上装" onClick={() => { setPop(undefined); void act('deploy', { buildOnly: true }) }}><I d={D.box} s={13} />只打包</button>
          {phase?.kind === 'deploy' && phase.state === 'run' && logBtn}</div>}
        <label className="toggle wide" data-tip="课改完、电脑上自检走通之后，自动打包；正好连着一台头显就装进去并启动。还没写的课不装"><input type="checkbox" checked={shipOn} onChange={ev => setShip(ev.target.checked)} /><i />改完自动装进头显</label></> },
  ]
  const cur = steps.find(x => x.mark === 'run' || x.mark === 'bad' || x.mark === 'warn')?.id ?? steps.find(x => x.mark === 'todo' && x.id !== 'ship')?.id
  const tabs: { id: Tab; name: string; n?: ReactNode }[] = [{ id: 'stage', name: '预演', n: live ? <i className="spin" /> : tl.frames ? `${tl.frames} 张` : undefined }, { id: 'course', name: '课程', n: lines.length ? `${lines.length} 句` : undefined }, { id: 'props', name: '属性' }]
  const logOf = job ?? failed
  return <div className={`world ${side ? 'with-side' : ''}`}>
    <div className="wmain">
      <header className="whead"><h1>{w.world.title}</h1><p>{[w.world.audience && `给${w.world.audience}`, w.pitch].filter(Boolean).join('　·　') || '十分钟互动课'}</p></header>
      <Steps steps={steps} cur={cur} pop={pop} setPop={setPop} />
      {(err || aerr) && <p className="err" role="alert">{err || aerr}</p>}
      <ChatPane w={w} chat={chat} seeing={p.touched && side && tab !== 'props' ? tl.items[p.at] : undefined} say={say} setSay={setSay} phase={phase} acts={{ retry, fix, log: () => setLogOpen(true), env: envOpen, front: () => void act('front') }} />
    </div>
    {side && <aside className="side" aria-label="侧栏">
      <nav className="side-tabs" role="tablist">
        {tabs.map(t => <button key={t.id} role="tab" aria-selected={tab === t.id} className={tab === t.id ? 'on' : ''} onClick={() => setTab(t.id)}>{t.name}{t.n && <small>{t.n}</small>}</button>)}
        <span className="grow" /><button className="icon" aria-label="收起侧栏" data-tip="收起" onClick={() => setSide(false)}><I d={D.right} /></button>
      </nav>
      <div className={`side-body ${tab === 'stage' ? 'fill' : ''}`}>
        {tab === 'stage' && <div className="wbody">
          <Stage w={w} tl={tl} p={p} phase={phase} live={live} acts={{ log: () => setLogOpen(true), retry, env: envOpen, fix }} />
          {tl.items.length > 0 && <Reel slug={slug} items={tl.items} at={p.at} go={p.go} />}
        </div>}
        {tab === 'course' && <Chapters w={w} items={tl.items} at={p.at} go={i => { p.go(i) }} pause={p.pause} />}
        {tab === 'props' && <Props w={w} s={s} changed={n => { if (n !== slug) renamed(n); else void load() }} />}
      </div>
    </aside>}
    {logOpen && <Sheet wide title={logOf ? logOf.title.replace(/ \S+$/, '') : '日志'} close={() => setLogOpen(false)}>
      <pre className="logpre">{logText(logOf?.output) || '还没有输出'}</pre>
      {failed && <div className="row"><button className="solid small" onClick={() => { setLogOpen(false); retry() }}><I d={D.refresh} s={13} />重试</button><button className="line small" onClick={fix}><I d={D.chat} s={13} />让 Agent 看看</button></div>}
    </Sheet>}
    {prompts && <Sheet wide title="每章的配音提示词" close={() => setPrompts(undefined)}>
      {prompts.note && <p className="mut small">{prompts.note}</p>}
      {prompts.prompts.map((x: any) => <div key={String(x.chapter)} className="quote"><div className="row"><b>{chapterName(x.chapter)}</b></div><pre>{x.prompt}</pre></div>)}
    </Sheet>}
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
      {cur && <button className={`text ${side ? 'on' : ''}`} aria-pressed={side} data-tip={side ? '收起侧栏' : '对话、课程、属性'} onClick={() => setSide(!side)}><I d={D.sliders} s={15} />侧栏</button>}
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
  for (const k of ['sessions', 'uiConversation', 'uiSession', 'uiWorkspace', 'workspaces'] as const) ctx.inject([k], (c: any) => { c.effect(() => { svc[k] = c[k]; svcN++; for (const f of svcSubs) f(); return () => { svc[k] = undefined; svcN++; for (const f of svcSubs) f() } }, `dsh-pico-lab: ${k}`) })
  ctx.inject(['layout'], (c: any) => {
    c.effect(() => { panel = { select: id => c.layout.selectPanel(id), active: () => c.layout.panelInfo.getSnapshot().activePanelId }; const sync = () => setHere(panel?.active() === ID), off = c.layout.panelInfo.subscribe(sync); sync(); return () => { off(); panel = undefined } }, 'dsh-pico-lab: panel')
    c.slots.inject('main', () => c.slots.register({ name: 'main', key: ID, inject: () => ({}) }, App))
  })
}
