import test from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright-core';
import { preview } from 'vite';
import { lessons } from '../src/lessons.js';

// An isolated browser profile: no real orders, no user storage, no external services.
test(
  'documentation, source walkthrough, practice and cold-page offline access',
  { timeout: 90000 },
  async (t) => {
    const root = fileURLToPath(new URL('..', import.meta.url));
    const server = await preview({
      root,
      base: '/atlas-test/',
      preview: { host: '0.0.0.0', port: 0 },
    });
    t.after(() => server.close());
    const base = 'http://127.0.0.1:' + server.httpServer.address().port + '/atlas-test/';
    const browser = await chromium.launch({
      headless: true,
      executablePath: process.env.CHROMIUM_PATH || undefined,
      args: ['--no-sandbox', '--disable-dev-shm-usage', '--disable-gpu'],
    });
    t.after(() => browser.close());
    const ctx = await browser.newContext({ viewport: { width: 1280, height: 850 } });
    const page = await ctx.newPage();
    page.setDefaultTimeout(7000);
    const errors = [];
    page.on('pageerror', (e) => errors.push(e.message));
    await page.goto(base);
    await page.getByRole('heading', { name: 'Атлас мастерской' }).waitFor();
    await page.waitForFunction(() => !!navigator.serviceWorker.controller);
    assert.equal(
      await page.evaluate(async () => (await navigator.serviceWorker.ready).scope),
      base
    );
    const nav = async (hash) => {
      await page.evaluate((hash) => {
        location.hash = hash;
      }, hash);
    };
    await t.test('document originals, bookmarks, history and search', async () => {
      await page
        .getByRole('link', { name: /Требования к системе/ })
        .first()
        .click();
      await page.getByRole('heading', { name: 'Зачем нужен этот документ' }).waitFor();
      await page.getByRole('button', { name: 'В закладки: Требования к системе' }).click();
      await page.getByRole('button', { name: 'Оригинал', exact: true }).click();
      await page.getByRole('heading', { name: 'Функциональные требования', exact: true }).waitFor();
      await nav('#/stars');
      await page.getByRole('heading', { name: 'Закладки', exact: true }).waitFor();
      assert.equal(await page.locator('.catalog-entry').count(), 1);
      await page.reload();
      await page
        .getByRole('button', { name: 'Убрать из закладок: Требования к системе' })
        .waitFor();
      await nav('#/recent');
      await page.getByRole('heading', { name: 'Недавние материалы' }).waitFor();
      await page.getByRole('heading', { name: 'Требования к системе' }).waitFor();
      await page.keyboard.press('Control+k');
      const input = page.getByRole('combobox', { name: 'Запрос для поиска' });
      await input.fill('rb_consume');
      await input.press('Enter');
      await page.getByRole('heading', { name: 'procedures.sql', exact: true }).waitFor();
      await page.getByRole('button', { name: /Расход детали/ }).click();
      assert.match(
        await page.locator('.code-line').first().innerText(),
        /CREATE PROCEDURE rb_consume/
      );
      await page.getByRole('button', { name: 'Весь файл' }).click();
      assert.ok((await page.locator('.code-line').count()) > 80);
      await nav('#/code');
      await page.getByRole('button', { name: 'Предметная модель', exact: true }).click();
      assert.equal(await page.locator('.catalog-entry').count(), 4);
      await page.getByRole('textbox', { name: 'Поиск в разделе' }).fill('zzz-no-such-file');
      await page.getByRole('button', { name: 'Сбросить поиск и фильтры' }).click();
      assert.ok((await page.locator('.catalog-entry').count()) > 45);
    });
    await t.test('seven-step repair, wrong answer, resume, confirmation before reset', async () => {
      await nav('#/guide/5');
      await page.getByRole('link', { name: 'пройдите шаг 1' }).click();
      await page.getByRole('radio').first().check();
      await page.getByRole('button', { name: 'Проверить', exact: true }).click();
      await page.getByRole('alert').waitFor();
      for (let i = 0; i < lessons.length; i++) {
        const l = lessons[i];
        await page.getByRole('heading', { level: 1, name: l.title }).waitFor();
        if (l.options) await page.getByRole('radio').nth(Number(l.answer)).check();
        else
          await page
            .getByRole(l.input === 'quantity' ? 'spinbutton' : 'textbox', { name: l.question })
            .fill(l.answer.toUpperCase());
        await page.getByRole('button', { name: 'Проверить', exact: true }).click();
        await page.getByText('Верно. Шаг пройден!').waitFor();
        if (i === 1) {
          await page.reload();
          await page.getByText('Верно. Шаг пройден!').waitFor();
        }
        await page
          .getByRole('link', { name: i === lessons.length - 1 ? 'К результату' : 'Следующий шаг' })
          .click();
      }
      await page.getByRole('heading', { name: 'Все семь шагов пройдены' }).waitFor();
      await page.getByRole('button', { name: 'Сбросить прогресс' }).click();
      await page.getByRole('button', { name: 'Отмена', exact: true }).click();
      await page.getByRole('heading', { name: 'Все семь шагов пройдены' }).waitFor();
      await page.getByRole('button', { name: 'Сбросить прогресс' }).click();
      await page.getByRole('button', { name: 'Сбросить и начать' }).click();
      await page.getByRole('heading', { level: 1, name: lessons[0].title }).waitFor();
      assert.equal(await page.getByRole('radio', { checked: true }).count(), 0);
    });
    await t.test(
      'offline reload and exact originals including an unvisited file and PDF ranges',
      async () => {
        await ctx.setOffline(true);
        await page.reload();
        await page.getByRole('button', { name: 'Офлайн', exact: true }).waitFor();
        await nav('#/code/desktop/Services/Session.cs');
        await page.getByRole('heading', { level: 1, name: 'Session.cs' }).waitFor();
        await page.locator('.code-line').first().waitFor();
        const actual = await page.evaluate(async () => {
          const c = await (await fetch('./library.json')).json();
          const row = c.items.find((i) => i.path === 'desktop/Services/Session.cs');
          const code = await (await fetch(row.url)).text();
          const pdf = await fetch('./library/docs/RemBuro-Desktop.pdf', {
            headers: { Range: 'bytes=0-4' },
          });
          return { code, status: pdf.status, header: await pdf.text() };
        });
        assert.equal(
          actual.code,
          await readFile(new URL('../../desktop/Services/Session.cs', import.meta.url), 'utf8')
        );
        assert.deepEqual([actual.status, actual.header], [206, '%PDF-']);
        await nav('#/docs/docs/diagrams/er.png');
        await page.getByRole('button', { name: 'Оригинал', exact: true }).click();
        await page.waitForFunction(
          () => document.querySelector('.diagram-view img')?.naturalWidth > 0
        );
        await page.getByRole('button', { name: 'Офлайн', exact: true }).click();
        await page.getByText('Офлайн-копия готова').waitFor();
        await page.keyboard.press('Escape');
      }
    );
    await t.test('a procedure opens independently from search while offline', async () => {
      await page.keyboard.press('Control+k');
      const query = page.getByRole('combobox', { name: 'Запрос для поиска' });
      await query.fill('импортировать CSV с ошибочными строками');
      await query.press('Enter');
      await page.getByRole('heading', { level: 1, name: 'Рабочие операции' }).waitFor();
      assert.equal(
        await page
          .getByRole('button', { name: /Импортировать CSV с ошибочными строками/ })
          .getAttribute('aria-expanded'),
        'true'
      );
      await page.getByRole('link', { name: 'check-errors.csv', exact: true }).click();
      await page.getByRole('heading', { level: 1, name: 'check-errors.csv' }).waitFor();
    });
    await t.test('narrow navigation and recovery from unknown routes', async () => {
      await page.setViewportSize({ width: 390, height: 844 });
      await page.getByRole('button', { name: 'Открыть навигацию' }).click();
      await page.getByRole('dialog').getByRole('link', { name: 'Обзор', exact: true }).click();
      await page.getByRole('heading', { name: 'Атлас мастерской' }).waitFor();
      assert.ok(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth));
      await nav('#/no-such-page');
      await page.getByRole('link', { name: 'к обзору атласа' }).click();
      await page.getByRole('heading', { name: 'Атлас мастерской' }).waitFor();
      assert.deepEqual(errors, []);
    });
  }
);
