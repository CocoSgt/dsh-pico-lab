/** dsh-pico-lab：PICO Lab（PICO 世界工坊）。Agent 用 pico_world_* 工具从模板搭一堂能走进去的互动课，装依赖、试玩、配音、装进头显。 */
import { execFile } from 'node:child_process'
import { createReadStream, statSync } from 'node:fs'
import type { IncomingMessage, ServerResponse } from 'node:http'
import { extname, join, resolve, sep } from 'node:path'
import type { Context } from '@deepseek-ai/cordis'
import z from '@deepseek-ai/schemastery'
import * as core from './core.ts'
import { defaults } from './core.ts'
import { createTools, failure, GUIDE } from './tools.ts'
declare const __PLB_VERSION__: string

const TYPES: Record<string, string> = { '.png': 'image/png', '.jpg': 'image/jpeg', '.webp': 'image/webp', '.wav': 'audio/wav', '.mp3': 'audio/mpeg', '.ogg': 'audio/ogg' }
function send(res: ServerResponse, status: number, v: unknown) { res.writeHead(status, { 'content-type': 'application/json; charset=utf-8', 'cache-control': 'no-store' }); res.end(JSON.stringify(v)) }
async function body(req: IncomingMessage) { const c: Buffer[] = []; let n = 0; for await (const b of req) { n += (b as Buffer).length; if (n > 1 << 20) throw new Error('太大'); c.push(b as Buffer) } return JSON.parse(Buffer.concat(c).toString('utf8') || '{}') }

export const name = 'dsh-pico-lab'
export interface Config { worldsDir: string; dataDir: string; confirm: boolean }
const d = defaults()
export const Config: z<Config> = z.object({
  worldsDir: z.string().default(d.worldsDir).description('新世界（Unity 工程）放在这里。'),
  dataDir: z.string().default(d.dataDir).description('插件自己的 Python 环境、任务日志。'),
  confirm: z.boolean().default(true).description('安装软件、往头显装世界前先问我。'),
})

export const inject = ['webServer']

export function apply(ctx: Context, config: Config): void {
  const o = { worldsDir: config.worldsDir, dataDir: config.dataDir }
  const tools = createTools(o)
  let deps: { at: number; v: any } | undefined
  const depsNow = async (fresh = false) => { if (fresh || !deps || Date.now() - deps.at > 60_000) deps = { at: Date.now(), v: await core.checkDeps(o) }; return deps.v }

  // the page: GET reads, POST (with a custom header other sites cannot send) acts
  const handler = async (req: IncomingMessage, res: ServerResponse) => {
    if (!['127.0.0.1', 'localhost', '[::1]'].includes((req.headers.host ?? '').replace(/:\d+$/, ''))) return send(res, 403, { error: '只能本机访问' })
    const url = new URL(req.url ?? '/', 'http://x'), route = url.pathname.replace(/^\/pico-lab\/?/, ''), q = url.searchParams
    try {
      if (req.method === 'GET') {
        if (route === 'api/state') return send(res, 200, { version: __PLB_VERSION__, deps: await depsNow(q.get('fresh') === '1'), ...core.worldCards(o), headsets: (await core.devices()).devices, jobs: await core.waitJobs(undefined, 0, 12) })
        if (route === 'api/world') return send(res, 200, await core.worldView(o, core.resolveWorld(o, q.get('slug') ?? ''), (await depsNow()).ok))
        if (route === 'api/jobs') return send(res, 200, { jobs: await core.waitJobs(q.get('ids')?.split(',').filter(Boolean), 0, Number(q.get('lines') ?? 60)) })
        if (route === 'file') {
          // only screenshots and narration inside a world
          const dir = core.resolveWorld(o, q.get('slug') ?? '')
          const p = q.get('line') ? core.narrationFile(dir, q.get('line')!) : q.get('preview') ? resolve(dir, 'Builds/preview', q.get('preview')!) : resolve(dir, 'Builds/autoplay', q.get('shot') ?? '')
          if (!p || !p.startsWith(resolve(dir) + sep) || !TYPES[extname(p)]) return send(res, 404, { error: '没有这个文件' })
          const size = statSync(p).size
          res.writeHead(200, { 'content-type': TYPES[extname(p)], 'content-length': size, 'cache-control': 'no-cache' }); createReadStream(p).pipe(res); return
        }
      }
      if (req.method !== 'POST' || req.headers['x-pico-lab'] !== '1') return send(res, 403, { error: '不允许' })
      const b = await body(req)
      const job = (j: core.Job) => send(res, 200, { job: j.id, title: j.title })
      if (route === 'api/install') { deps = undefined; return job(await core.installDep(o, String(b.dep))) }
      if (route === 'api/create') return send(res, 200, b.slug ? core.createWorld(o, b) : core.createFromIdea(o, b))
      const dir = core.resolveWorld(o, String(b.slug ?? ''))
      if (route === 'api/update') return send(res, 200, core.updateWorld(o, dir, b.set ?? {}))
      // the flow runs by itself: the page calls advance while a world is on screen; voice and headset are never automatic
      if (route === 'api/advance') return send(res, 200, await core.advance(o, dir, { force: b.force === 'play' || b.force === 'open' ? b.force : undefined, retry: !!b.retry, ship: b.ship !== false, depsOk: (await depsNow()).ok }))
      if (route === 'api/dismiss') return send(res, 200, core.dismissFailed(dir))
      if (route === 'api/deploy') { if (!(await depsNow()).ok) throw new Error('这台电脑还缺东西，先补齐环境'); const one = (await core.devices()).devices.filter(d => d.state === 'device'); return job(core.deploy(o, dir, !!b.buildOnly, b.serial, !(await core.editorFor(dir)), b.serial ?? (one.length === 1 ? one[0].serial : undefined))) }
      if (route === 'api/ask') return send(res, 200, { ...core.agentMessage(dir, b), mark: core.ASK_MARK })
      if (route === 'api/session') return send(res, 200, core.setSession(dir, String(b.session ?? '')))
      if (route === 'api/prompts') return send(res, 200, await core.voicePrompts(o, dir))
      if (route === 'api/front') { const v = await core.editorBlocked(dir); core.frontEditor(Number(v?.pid ?? (await core.editorFor(dir))?.pid)); return send(res, 200, {}) }
      if (route === 'api/reveal') { execFile('/usr/bin/open', ['-R', join(dir, String(b.path ?? 'world.json'))]); return send(res, 200, {}) }
      send(res, 404, { error: '没有这个地址' })
    } catch (e) { send(res, 400, failure(e)) }
  }
  ctx.effect(() => (ctx as any).webServer.register({ kind: 'prefix', path: '/pico-lab', handler }), 'dsh-pico-lab: api')
  // 编辑器管家：闲置的世界编辑器存盘后关掉，同时最多留 2 个（见 core.reapEditors）
  ctx.effect(() => { let busy = false; const t = setInterval(() => { if (busy) return; busy = true; core.reapEditors(o).catch(() => {}).finally(() => { busy = false }) }, 60_000); return () => clearInterval(t) }, 'dsh-pico-lab: editor reaper')

  ctx.inject(['tools'], (c: any) => {
    for (const t of tools) c.effect(() => c.tools.register({
      name: t.name, description: t.description, parameters: t.parameters,
      output: { schema: { type: 'object' }, render: (_a: unknown, v: unknown) => [{ type: 'text', text: JSON.stringify(v, null, 1) }] },
      execute: async (args: any, exec: any) => {
        const reason = config.confirm ? t.ask?.(args ?? {}) : undefined
        if (reason) {
          const ask = (ctx as any).get?.('approval')
          if (!ask || !exec?.agent) return { done: false, next: '这里没法请用户批准：请用户自己在终端里做，或在有界面的 DSH 里再试' }
          const r = await ask.request({ agent: exec.agent, toolName: t.name, callId: exec.callId, reason, ...(exec.signal ? { signal: exec.signal } : {}) })
          if (r !== 'allowed-once' && r !== 'allowed') return { done: false, next: '用户没有同意，不要换别的办法做' }
        }
        return JSON.parse(JSON.stringify(await t.execute(args ?? {}).catch(failure)))
      },
      presentCall: () => ({ card: 'generic', title: t.title, kind: t.kind }),
    }), `dsh-pico-lab: tool ${t.name}`)
  })
  ctx.inject(['systemPrompt'], (c: any) => { c.effect(() => c.systemPrompt.context({ name: 'pico-lab:guide', order: 174, text: () => GUIDE }), 'dsh-pico-lab: system prompt') })
}
