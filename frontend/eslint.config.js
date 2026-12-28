import js from '@eslint/js'
import globals from 'globals'
import reactHooks from 'eslint-plugin-react-hooks'
import reactRefresh from 'eslint-plugin-react-refresh'
import tseslint from 'typescript-eslint'

/*
 * Architecture boundaries (see docs/architecture/frontend.md). They are plain `no-restricted-imports` rules, applied per folder:
 *
 *   shared/**    imports nothing from features/** or app/**  (shared/test is the one exception: it is test scaffolding
 *                that renders the whole app and builds fixtures for every slice)
 *   features/X   imports shared/** freely, another slice ONLY through its index.ts and only if listed in SLICES below;
 *                never app/** (test files may, because they render the composition root); never `../` (use `@/`)
 *   app/**       imports anything, but slices only through their index.ts
 *
 * Adding a slice: add it to SLICES (with the slices it is allowed to use) and give it an index.ts.
 */
const SLICES = {
  audit: [],
  auth: [],
  calendar: ['auth'],
  holidays: [],
  'my-calendar': [],
  notifications: [],
  roles: ['auth'],
  settings: [],
  teams: [],
  users: ['auth'],
}

const restrict = (...patterns) => ({ 'no-restricted-imports': ['error', { patterns }] })

const noFeaturesOrApp = {
  regex: String.raw`^(@/|(\.\./)+)(features|app)(/|$)`,
  message: 'shared/ is the bottom layer: it must not import from features/ or app/.',
}
const noDeepFeature = {
  regex: '^@/features/[^/]+/',
  message: "Import another slice through its public API (`@/features/<slice>`), never a deep path.",
}
const noRelativeIntoFeatures = {
  regex: String.raw`^(\.\./)+features(/|$)`,
  message: 'Use the `@/features/<slice>` alias (public API) instead of a relative path.',
}
const noApp = {
  regex: String.raw`^(@/|(\.\./)+)app(/|$)`,
  message: 'Features must not import from app/ (app/ composes features, not the other way round).',
}
const noParentRelative = {
  regex: String.raw`^\.\./`,
  message: 'Inside a slice use sibling imports (`./x`); for anything outside the slice use the `@/` alias.',
}

const featureRules = (name, { allowApp }) =>
  restrict(
    noDeepFeature,
    {
      regex: `^@/features/${name}(/|$)`,
      message: 'A slice imports its own files with relative paths (`./x`), not through its own alias.',
    },
    ...Object.keys(SLICES)
      .filter((other) => other !== name && !SLICES[name].includes(other))
      .map((other) => ({
        regex: `^@/features/${other}(/|$)`,
        message: `The ${name} slice may not depend on ${other}; allowed: ${SLICES[name].join(', ') || 'none'} (see SLICES in eslint.config.js).`,
      })),
    noParentRelative,
    ...(allowApp ? [] : [noApp]),
  )

export default tseslint.config(
  { ignores: ['dist'] },
  {
    extends: [js.configs.recommended, ...tseslint.configs.recommended],
    files: ['**/*.{ts,tsx}'],
    languageOptions: {
      ecmaVersion: 2020,
      globals: globals.browser,
    },
    plugins: {
      'react-hooks': reactHooks,
      'react-refresh': reactRefresh,
    },
    rules: {
      ...reactHooks.configs.recommended.rules,
      'react-refresh/only-export-components': [
        'warn',
        { allowConstantExport: true },
      ],
    },
  },
  // ---- architecture boundaries ----
  {
    files: ['src/shared/**/*.{ts,tsx}'],
    ignores: ['src/shared/test/**'],
    rules: restrict(noFeaturesOrApp),
  },
  {
    // Test scaffolding may reach into the slices (types, fixtures) and the app (renderApp), but only via public APIs.
    files: ['src/shared/test/**/*.{ts,tsx}'],
    rules: restrict(noDeepFeature, noRelativeIntoFeatures),
  },
  ...Object.keys(SLICES).flatMap((name) => [
    {
      files: [`src/features/${name}/**/*.{ts,tsx}`],
      ignores: [`src/features/${name}/**/*.test.{ts,tsx}`],
      rules: featureRules(name, { allowApp: false }),
    },
    {
      files: [`src/features/${name}/**/*.test.{ts,tsx}`],
      rules: featureRules(name, { allowApp: true }),
    },
  ]),
  {
    files: ['src/app/**/*.{ts,tsx}'],
    rules: restrict(noDeepFeature, noRelativeIntoFeatures),
  },
)
