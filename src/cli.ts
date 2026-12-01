/** 命令行：node bin/cli.mjs <工具名或简称> '<JSON 参数>'，给 Claude Code / Codex 用。 */
import { defaults } from './core.ts'
import { createTools, GUIDE } from './tools.ts'

const [cmd, raw] = process.argv.slice(2)
const o = { ...defaults(), ...(process.env.PICO_WORLDS_DIR ? { worldsDir: process.env.PICO_WORLDS_DIR } : {}), ...(process.env.PICO_WORLD_DATA ? { dataDir: process.env.PICO_WORLD_DATA } : {}) }
const tools = createTools(o)
if (!cmd || cmd === 'help') {
  console.log(GUIDE + '\n\n用法：pico-world <工具> [JSON]\n' + tools.map(t => `  ${t.name.replace('pico_world_', '')}  ${t.description.split('。')[0]}`).join('\n'))
  process.exit(0)
}
const t = tools.find(x => x.name === cmd || x.name === `pico_world_${cmd}`)
if (!t) { console.error(`没有工具 ${cmd}`); process.exit(2) }
const args = raw ? JSON.parse(raw) : {}
try {
  const r = await t.execute(args)
  // 后台任务：命令行里直接等它跑完，边跑边打印日志
  if (r?.job) {
    const core = await import('./core.ts')
    let shown = 0
    for (;;) {
      const [j] = await core.waitJobs([r.job], 5, 100000)
      const lines = j.output.split('\n')
      if (lines.length > shown) { process.stdout.write(lines.slice(shown).join('\n') + '\n'); shown = lines.length }
      if (j.state !== 'running') { console.log(JSON.stringify({ state: j.state, code: j.code, result: j.result }, null, 1)); process.exit(j.state === 'done' ? 0 : 1) }
    }
  }
  console.log(JSON.stringify(r, null, 1))
} catch (e) { console.error(JSON.stringify({ error: (e as Error).message }, null, 1)); process.exit(1) }
