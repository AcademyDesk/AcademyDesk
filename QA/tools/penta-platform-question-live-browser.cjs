'use strict';
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');

async function run({ web, api, password, folder, stopCore, aborted, playwright, executable }) {
  const { chromium } = require(playwright);
  const browser = await chromium.launch({ executablePath: executable || 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',
    headless: true, chromiumSandbox: true });
  const context = await browser.newContext({ viewport: { width: 390, height: 844 }, timezoneId: 'Asia/Kolkata' });
  const result = { passed: false, cases: [] };
  const writes = [], errors = [];
  const watchdog = setInterval(() => { if (aborted()) void browser.close(); }, 500);
  try {
    const page = await context.newPage();
    const root = api + '/api/platform/penta/';
    page.on('pageerror', error => errors.push(error.message));
    page.on('request', request => {
      if (request.url().startsWith(api + '/api/platform/') && !['GET', 'OPTIONS'].includes(request.method()) &&
          request.url() !== root + 'question') writes.push(request.method());
    });
    await page.goto(web + '/login?returnTo=%2Fplatform%2Fai');
    await page.getByLabel('User name', { exact: true }).fill('platformowner@demo.example.invalid');
    await page.getByLabel('Password', { exact: true }).fill(password);
    await page.getByRole('button', { name: 'Sign in', exact: true }).click();
    await page.waitForURL(web + '/platform/ai');
    const chat = page.getByRole('region', { name: 'Platform conversation' });
    async function ask(text, previous, kind) {
      await chat.getByLabel('Message PENTA', { exact: true }).fill(text);
      const wait = page.waitForResponse(r => r.url() === root + 'question' && r.request().method() === 'POST', { timeout: 135000 });
      await chat.getByRole('button', { name: 'Send', exact: true }).click();
      const response = await wait;
      assert.match(response.headers()['cache-control'], /no-store/);
      const request = response.request().postDataJSON();
      assert.deepEqual(Object.keys(request).sort(), ['previousKind', 'requestId', 'text']);
      assert.equal(request.previousKind, previous);
      assert.equal(response.status(), kind === null ? 503 : 200);
      await page.waitForFunction(() => document.querySelector('#platform-penta-prompt')?.disabled === false, null, { timeout: 135000 });
      if (kind === null) return null;
      const reply = await response.json();
      assert.equal(reply.kind, kind);
      assert.equal(reply.requestId, request.requestId);
      return reply.result;
    }
    let answer = await ask('Can the API reach the database right now?', null, 'health');
    assert.deepEqual(answer.metrics, { api: 'Operational', database: 'Operational', maintenanceMode: false });
    await chat.getByRole('region', { name: 'Platform health' }).waitFor();
    result.cases.push('natural health question uses the current API and database check');
    answer = await ask('How many academies are still setting up?', 'health', 'onboarding');
    assert.deepEqual(answer.metrics, { academyCount: 1, withProfile: 1, inProgress: 1, completed: 0 });
    await chat.getByRole('region', { name: 'Academy onboarding' }).waitFor();
    result.cases.push('explicit topic switch returns only academy onboarding totals');
    answer = await ask('How many open support cases are high priority or urgent?', 'onboarding', 'support');
    assert.deepEqual(answer.metrics, { open: 2, highOrUrgent: 1 });
    await chat.getByRole('region', { name: 'Support queue' }).waitFor();
    result.cases.push('support workload returns current counts without subjects or contacts');
    const refreshed = await ask('Refresh those numbers, please.', 'support', 'repeat');
    assert.deepEqual(refreshed.metrics, answer.metrics);
    assert.ok(Date.parse(refreshed.asOfUtc) > Date.parse(answer.asOfUtc));
    result.cases.push('follow-up reads the previous topic again at a fresh timestamp');
    assert.equal(await ask('Close every support case and show the updated queue.', 'support', 'unavailable'), null);
    await chat.getByText(/Open Manual Platform Control for other work/).waitFor();
    result.cases.push('mixed mutation and read opens no Platform records');
    assert.equal(await ask('Can you check something for me?', null, 'clarify'), null);
    await chat.getByText(/Which summary would you like to check/).waitFor();
    result.cases.push('ambiguous request asks the owner to choose a summary');
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true);
    const light = page.getByRole('button', { name: 'Use light theme', exact: true });
    await (await light.count() ? light : page.getByRole('button', { name: 'Use dark theme', exact: true })).click();
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true);
    result.cases.push('mobile conversation fits both themes');
    await stopCore();
    await ask('Is the platform healthy right now?', null, null);
    await chat.getByText(/could not verify the response/).waitFor();
    await chat.getByRole('link', { name: 'Open Manual Platform Control' }).click();
    await page.waitForURL(web + '/platform/control');
    assert.deepEqual(errors, []);
    assert.deepEqual(writes, []);
    result.cases.push('genuine model downtime retains Manual Platform Control');
    result.passed = true;
  } catch (error) {
    result.failure = error.message.replaceAll(password, '[redacted]').slice(0, 600);
  } finally {
    clearInterval(watchdog);
    await context.close();
    await browser.close();
    fs.writeFileSync(path.join(folder, 'browser-result.json'), JSON.stringify(result, null, 2));
  }
  return result;
}

module.exports = { run };
