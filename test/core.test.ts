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

test('one sentence becomes a world; details can be edited afterwards', () => {
  assert.deepEqual(core.parseIdea('给初中生讲光合作用，植物怎样把光变成糖。'), { title: '光合作用', audience: '初中生', pitch: '植物怎样把光变成糖' })
  assert.deepEqual(core.parseIdea('黑洞'), { title: '黑洞' })
  assert.equal(core.parseIdea('让小学生理解月相为什么会变').audience, '小学生')
  assert.throws(() => core.parseIdea('  '))
  const w = core.createFromIdea(o, { idea: '给高中生讲电磁感应：磁怎样生出电' })
  assert.equal(w.title, '电磁感应'); assert.equal(w.audience, '高中生'); assert.equal(w.from, 'starter')
  assert.match(w.slug, /^[a-z][a-z0-9-]{1,39}$/)
  if (process.platform === 'darwin') assert.equal(w.slug, 'dian-ci-gan-ying')
  assert.notEqual(core.suggestSlug(o, '电磁感应'), w.slug)   // taken: gets a number
  const card = core.worldCards(o).worlds.find(x => x.slug === w.slug)!
  assert.equal(card.pitch, '磁怎样生出电')

  const u = core.updateWorld(o, w.dir, { title: '磁生电', audience: '初中生', pitch: '动起来的磁铁会让导线里有电流', slug: 'induction' })
  assert.equal(u.dir, join(o.worldsDir, 'induction')); assert.equal(u.packageId, 'com.picoworld.induction')
  assert.ok(!existsSync(w.dir))
  const ps = readFileSync(join(u.dir, 'ProjectSettings/ProjectSettings.asset'), 'utf8')
  assert.match(ps, /productName: "\\u78C1\\u751F\\u7535"/); assert.match(ps, /Android: com\.picoworld\.induction/)
  const cs = readFileSync(join(u.dir, 'Assets/PicoWorld/Scripts/Course/Course.cs'), 'utf8')
  assert.match(cs, /Title = "磁生电"/); assert.doesNotMatch(cs, /电磁感应/)
  const md = readFileSync(join(u.dir, 'WORLD.md'), 'utf8')
  assert.match(md, /^# 磁生电$/m); assert.match(md, /\*\*对象\*\*：初中生/); assert.match(md, /\*\*一句话\*\*：动起来的磁铁/)
  assert.equal(JSON.parse(readFileSync(join(u.dir, 'world.json'), 'utf8')).dir, undefined)
  execFileSync('mkdir', [join(u.dir, 'Library')])   // opened in Unity once: the name is fixed from now on
  assert.throws(() => core.updateWorld(o, u.dir, { slug: 'other' }), /不能再改/)
  assert.equal(core.updateWorld(o, u.dir, { title: '磁怎样生电' }).title, '磁怎样生电')
})
