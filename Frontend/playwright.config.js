import { defineConfig, devices } from '@playwright/test'
import dotenv from 'dotenv'

dotenv.config({ path: '.env.e2e' })

export default defineConfig({
  testDir: './e2e',
  timeout: 60_000,
  workers: 1,                       // one at a time: tests share one database
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: 'http://localhost:5173',
    trace: 'retain-on-failure',
    screenshot: 'only-on-failure',
  },
  projects: [
    { name: 'setup', testMatch: /auth\.setup\.js/ },
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'] },
      dependencies: ['setup'],      // log in first
      testIgnore: /auth\.setup\.js/,
    },
  ],
  webServer: {
    command: 'npm run dev -- --mode e2e',
    url: 'http://localhost:5173',
    reuseExistingServer: true,
  },
})