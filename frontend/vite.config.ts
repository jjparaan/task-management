import react from '@vitejs/plugin-react'
import { defineConfig } from 'vitest/config'

// Node 25+ ships its own `localStorage` global that shadows jsdom's (and is undefined without a storage file).
// Switch it off for the test workers so the jsdom one is used. Older Node versions do not know the flag.
const nodeVersion = (globalThis as { process?: { versions: { node: string } } }).process?.versions.node ?? '0'
const nodeMajor = Number(nodeVersion.split('.')[0])
const workerArgs = nodeMajor >= 25 ? ['--no-experimental-webstorage'] : []

export default defineConfig({
  plugins: [react()],
  resolve: {
    // `@/` -> `src/` (mirrored by `paths` in tsconfig.app.json). Root-relative so no Node typings are needed here.
    alias: { '@': '/src' },
  },
  server: {
    port: 5174,
    proxy: { '/api': 'http://localhost:5081' },
  },
  test: {
    environment: 'jsdom',
    setupFiles: ['./src/shared/test/setup.ts'],
    css: false,
    // The default 5s is too tight for the heaviest userEvent form tests when all files run in parallel on a busy
    // machine or CI runner (the slowest regularly took 3-5s, and one run hit the limit).
    testTimeout: 20_000,
    hookTimeout: 20_000,
    poolOptions: { forks: { execArgv: workerArgs } },
  },
})
