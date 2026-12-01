// docs/acceptance-criteria/ClientSetup.md CS-1b: no `any`; CS-1a/CS-1c: OnPush, separate template and style files.
const eslint = require('@eslint/js');
const tseslint = require('typescript-eslint');
const angular = require('angular-eslint');

module.exports = tseslint.config(
  { ignores: ['src/app/api/generated/**', 'dist/**', '.angular/**', '../wwwroot/**', 'playwright-report/**', 'test-results/**'] },
  {
    files: ['**/*.ts'],
    extends: [eslint.configs.recommended, ...tseslint.configs.recommended, ...angular.configs.tsRecommended],
    processor: angular.processInlineTemplates,
    rules: {
      '@typescript-eslint/no-explicit-any': 'error',
      '@angular-eslint/prefer-on-push-component-change-detection': 'error',
      '@angular-eslint/component-max-inline-declarations': ['error', { template: 0, styles: 0, animations: 0 }],
      '@angular-eslint/prefer-signals': 'error',
      '@angular-eslint/directive-selector': ['error', { type: 'attribute', prefix: 'app', style: 'camelCase' }],
      '@angular-eslint/component-selector': ['error', { type: 'element', prefix: 'app', style: 'kebab-case' }],
    },
  },
  {
    files: ['**/*.html'],
    extends: [...angular.configs.templateRecommended, ...angular.configs.templateAccessibility],
    rules: {
      // CS-1c: no inline styling in templates; toggle classes instead.
      'no-restricted-syntax': [
        'error',
        { selector: 'TextAttribute[name="style"]', message: 'No inline style attribute: use a class in the component .css file.' },
        // covers both [style]="…" and [style.x]="…"
        { selector: 'BoundAttribute[keySpan.details=/^style([.]|$)/]', message: 'No [style] / [style.x] binding: toggle a class instead.' },
        { selector: 'BoundAttribute[name="ngStyle"]', message: 'No [ngStyle]: toggle a class instead.' },
      ],
    },
  },
);
