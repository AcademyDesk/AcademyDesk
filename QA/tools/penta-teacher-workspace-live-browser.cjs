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
  const mutations = [], errors = [];
  const watchdog = setInterval(() => { if (aborted()) void browser.close(); }, 500);
  try {
    const page = await context.newPage();
    const attendance = '/api/teacher/penta/attendance';
    const workspace = '/api/teacher/penta/workspace';
    page.on('pageerror', error => errors.push(error.message));
    page.on('request', request => {
      const url = new URL(request.url());
      if (url.origin === api && url.pathname.startsWith(attendance) && ['POST', 'PUT'].includes(request.method()) &&
          !url.pathname.endsWith('/interpret')) mutations.push(request.method());
    });
    await page.goto(web + '/login?returnTo=%2Fteacher%2Fai');
    await page.getByLabel('User name', { exact: true }).fill('teacher@demo.example.invalid');
    await page.getByLabel('Password', { exact: true }).fill(password);
    await page.getByRole('button', { name: 'Sign in', exact: true }).click();
    await page.waitForURL(web + '/teacher/ai');
    const chat = page.getByRole('region', { name: 'PENTA Teacher conversation' });
    const button = name => chat.getByRole('button', { name, exact: typeof name === 'string' });
    const input = chat.getByLabel('Message PENTA', { exact: true });
    async function ask(text, kind) {
      await input.fill(text);
      const reply = page.waitForResponse(r => r.url() === api + workspace + '/interpret' && r.request().method() === 'POST', { timeout: 135000 });
      await button('Send').click();
      const response = await reply;
      assert.equal(response.status(), kind === null ? 503 : 200);
      if (kind !== null) assert.equal((await response.json()).intent.kind, kind);
      await page.waitForFunction(() => document.querySelector('#penta-attendance-ai-message')?.disabled === false, null, { timeout: 135000 });
    }
    await ask('When do I teach next?', 'next-class');
    await chat.getByRole('heading', { name: 'Next scheduled class' }).waitFor();
    assert.equal(await button(/^Choose Piano — Evening at/).count(), 1);
    assert.equal(await button(/^Choose Guitar/).count(), 0);
    result.cases.push('next class uses the current Teacher assignment');
    await button(/^Choose Piano — Evening at/).click();
    await ask('Who is enrolled in that class?', 'roster');
    await button('Choose Meera Kapoor · DEMO-S001').waitFor();
    await button('Choose Meera Kapoor · DEMO-S099').waitFor();
    result.cases.push('roster follow-up uses the selected class and distinguishes duplicate names');
    await ask('She was absent.', 'attendance');
    assert.equal(await button('Review attendance').count(), 0);
    await chat.getByText('Which enrolled learner should I mark?', { exact: true }).waitFor();
    assert.deepEqual(mutations, []);
    result.cases.push('an ambiguous pronoun asks for a learner without preparing a mark');
    await button('Choose Meera Kapoor · DEMO-S001').click();
    await ask('She was absent. Note: "Train delay."', 'attendance');
    const review = chat.getByRole('region', { name: 'Collected attendance details' });
    await review.getByText('Note: Train delay.', { exact: true }).waitFor();
    assert.deepEqual(mutations, []);
    result.cases.push('selected learner and class carry into a literal reviewed attendance proposal');
    await button('Review attendance').click();
    await button('Confirm mark and queue notice').waitFor();
    assert.deepEqual(mutations, ['PUT']);
    result.cases.push('draft preparation is separate from confirmation');
    let saved;
    await page.route(u => u.origin === api && u.pathname.endsWith('/confirm'), async route => {
      const response = await route.fetch({ maxRetries: 0 });
      assert.equal(response.status(), 201);
      saved = (await response.json()).receipt;
      await route.abort('failed');
    });
    await button('Confirm mark and queue notice').click();
    await chat.getByText(/outcome is unconfirmed/).waitFor();
    const recover = page.waitForResponse(r => r.url().includes('/drafts/') && r.request().method() === 'GET');
    await page.reload();
    assert.equal((await recover).status(), 200);
    await chat.getByText(saved.id, { exact: true }).waitFor();
    assert.deepEqual(mutations, ['PUT', 'POST']);
    result.cases.push('lost confirmation is recovered by GET without another write');
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true);
    const light = page.getByRole('button', { name: 'Use light theme', exact: true });
    await (await light.count() ? light : page.getByRole('button', { name: 'Use dark theme', exact: true })).click();
    assert.equal(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth), true);
    result.cases.push('the verified receipt fits the mobile view in both themes');
    await button('Start another mark').click();
    await stopCore();
    await ask('When do I teach next?', null);
    await chat.getByText(/couldn’t verify this request/).waitFor();
    await chat.getByRole('link', { name: 'Open Manual Attendance', exact: true }).click();
    await page.waitForURL(web + '/teacher');
    assert.deepEqual(errors, []);
    assert.deepEqual(mutations, ['PUT', 'POST']);
    result.cases.push('genuine local AI downtime retains Manual access');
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
