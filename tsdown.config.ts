import { defineConfig } from 'tsdown'

export default defineConfig([
  {
    name: 'dsh-pico-world/host',
    entry: { index: 'src/index.ts', cli: 'src/cli.ts' },
    outDir: 'lib',
    format: 'esm',
    platform: 'node',
    target: 'node22',
    dts: false,
    clean: false,
    deps: { neverBundle: [/^@deepseek-ai\//, /^node:/] },
  },
])
