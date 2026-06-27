import { defineConfig } from 'vitest/config';

export default defineConfig({
  test: {
    environment: 'node',
    include: ['shared/**/*.test.ts', 'web/app/lib/**/*.test.ts'],
    exclude: ['node_modules/**', 'dist/**', 'dist-electron/**'],
    globals: false,
    passWithNoTests: false,
  },
});
