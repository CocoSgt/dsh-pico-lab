import { test } from 'node:test'
import assert from 'node:assert/strict'
import { execFileSync } from 'node:child_process'
import { existsSync, mkdtempSync, readFileSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join } from 'node:path'
import * as core from '../src/core.ts'

const tmp = mkdtempSync(join(tmpdir(), 'pico-world-test-'))
const o = { worldsDir: join(tmp, 'worlds'), dataDir: join(tmp, 'data') }
process.on('exit', () => rmSync(tmp, { recursive: true, force: true }))

test('starter world: placeholders filled, script and code agree', async () => {
  const w = core.createWorld(o, { title: '光合作用', slug: 'photosynthesis', audience: '初中生' })
  assert.equal(w.packageId, 'com.picoworld.photosynthesis')
  const ps = readFileSync(join(w.dir, 'ProjectSettings/ProjectSettings.asset'), 'utf8')
  assert.match(ps, /productName: "\\u5149\\u5408\\u4F5C\\u7528"/)
  assert.match(ps, /Android: com\.picoworld\.photosynthesis/)
  assert.doesNotMatch(ps, /__[A-Z_]+__/)
  assert.match(readFileSync(join(w.dir, 'Assets/PicoWorld/Scripts/Course/Course.cs'), 'utf8'), /Title = "光合作用"/)
  assert.match(readFileSync(join(w.dir, 'WORLD.md'), 'utf8'), /初中生/)
  assert.ok(existsSync(join(w.dir, '.gitignore')) && !existsSync(join(w.dir, 'gitignore')))
  const c = await core.checkWorld(o, w.dir)
  assert.equal(c.check.ok, true, JSON.stringify(c.check))
  assert.equal(c.check.missingNarration.length, 6)
  const v = await core.voicePrompts(o, w.dir)
  assert.equal(v.prompts.length, 2)
  assert.match(v.prompts[0].prompt, /旁白（同一位/)   // no voice_ref yet: the first chapter describes the voice
})

test('example world 走进大模型: all 61 lines have narration', async () => {
  const w = core.createWorld(o, { title: '走进大模型', slug: 'llm-lesson', from: 'llm-lesson', packageId: 'com.picoworld.llmdemo' })
  const c = await core.checkWorld(o, w.dir)
  assert.equal(c.check.ok, true, JSON.stringify(c.check))
  assert.equal(c.check.lines, 61)
  assert.deepEqual(c.check.missingNarration, [])
  assert.equal(c.check.order.length, 12)
  assert.equal(c.check.order[0], 'ChIntro')
  assert.ok(existsSync(join(w.dir, 'Assets/PicoWorld/Resources/Audio/ambient.wav')))
  const v = await core.voicePrompts(o, w.dir)
  assert.match(v.prompts[1].prompt, /使用参考音频1的声音/)
  assert.ok(v.prompts.some((p: any) => p.chapter === 'intro' && p.saveTakeAs.endsWith('intro.wav')))   // voice_ref.wav ships with the example
})

test('guards: protected package, bad slug, existing dir', () => {
  assert.throws(() => core.createWorld(o, { title: 'x', slug: 'a1', packageId: 'com.cyberzen.llmworld' }), /别的世界/)
  assert.throws(() => core.createWorld(o, { title: 'x', slug: '光' }), /slug/)
  assert.throws(() => core.createWorld(o, { title: 'x', slug: 'photosynthesis' }), /已经存在/)
})

test('deploy.sh refuses a protected package id', () => {
  const w = core.listWorlds(o).worlds.find(x => x.slug === 'photosynthesis')!
  let code = 0
  try { execFileSync('zsh', ['tools/deploy.sh', '--build-only'], { cwd: w.dir, env: { ...process.env, PICO_WORLD_PROTECTED: 'com.picoworld.photosynthesis' }, stdio: 'pipe' }) } catch (e: any) { code = e.status }
  assert.equal(code, 3)
})

test('dependency check lists every tool with an install path or manual step', async () => {
  const r = await core.checkDeps(o)
  for (const d of r.deps) assert.ok(d.ok || d.install || d.manual, d.id)
  assert.ok(existsSync(core.TEMPLATE))
})
