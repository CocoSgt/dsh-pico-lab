import { defineConfig } from 'tsdown'
import { readFileSync } from 'node:fs'

/** The page and the host check they come from the same release (the host stays loaded until DSH restarts). */
const define = { __PLB_VERSION__: JSON.stringify(JSON.parse(readFileSync('package.json', 'utf8')).version) }

/** Platform modules the browser loader provides (kept external in the client bundle). */
const PLATFORM_EXTERNALS = [
  'react', 'react/jsx-runtime', 'react-dom', 'react-dom/client',
  '@deepseek-ai/cordis', '@deepseek-ai/dsh-client-ui-slots', '@deepseek-ai/dsh-client-ui-primitives',
]

export default defineConfig([
  {
    name: 'dsh-pico-lab/host',
    entry: { index: 'src/index.ts', cli: 'src/cli.ts' },
    outDir: 'lib',
    format: 'esm',
    platform: 'node',
    target: 'node22',
    dts: false,
    define,
    clean: false,
    deps: { neverBundle: [/^@deepseek-ai\//, /^node:/] },
  },
  {
    name: 'dsh-pico-lab/client',
    entry: { client: 'src/client/index.tsx' },
    outDir: 'lib',
    format: 'cjs',
    platform: 'browser',
    target: 'es2024',
    dts: false,
    define,
    clean: false,
    minify: false,
    deps: { neverBundle: [...PLATFORM_EXTERNALS] },
    outputOptions: {
      entryFileNames: 'client.js',
      banner: 'window.__ModuleLoader__.load({ id: "dsh-pico-lab", factory: (require) => {',
      footer: 'return module.exports; } });',
      intro: 'var module = { exports: {} }; var exports = module.exports;',
    },
  },
])
