/** dsh-pico-lab：PICO Lab（PICO 世界工坊）。Agent 用 pico_world_* 工具从模板搭一堂能走进去的互动课，装依赖、试玩、配音、装进头显。 */
import type { Context } from '@deepseek-ai/cordis'
import z from '@deepseek-ai/schemastery'
import { defaults } from './core.ts'
import { createTools, failure, GUIDE } from './tools.ts'

export const name = 'dsh-pico-lab'
export interface Config { worldsDir: string; dataDir: string; confirm: boolean }
const d = defaults()
export const Config: z<Config> = z.object({
  worldsDir: z.string().default(d.worldsDir).description('新世界（Unity 工程）放在这里。'),
  dataDir: z.string().default(d.dataDir).description('插件自己的 Python 环境、任务日志。'),
  confirm: z.boolean().default(true).description('安装软件、往头显装世界前先问我。'),
})

export function apply(ctx: Context, config: Config): void {
  const tools = createTools({ worldsDir: config.worldsDir, dataDir: config.dataDir })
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
