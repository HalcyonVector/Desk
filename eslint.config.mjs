import js from '@eslint/js';
import globals from 'globals';

export default [
  // page/ is written by tools/patch.mjs from BetterTab and src/page, so only the sources are checked.
  { ignores: ['page/**', 'app/**', 'test/**'] },
  js.configs.recommended,
  {
    files: ['src/page/js/**/*.js'],
    languageOptions: { globals: globals.browser },
  },
  { files: ['tools/*.mjs', 'tests/*.mjs'], languageOptions: { globals: globals.node } },
  {
    rules: {
      'no-unused-vars': ['error', { args: 'none', caughtErrors: 'none' }],
      'no-empty': ['error', { allowEmptyCatch: true }],
    },
  },
];
