import test from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';
import { authoredFiles, catalog, resolveSteps } from '../scripts/build.mjs';
import { findItems, readRoute, itemLink, readerState, linkedPath } from '../src/core.js';
import { lessons, tasks, correct } from '../src/lessons.js';
const items = await catalog(),
  paths = new Set(items.map((i) => i.path));
test('all authored files have individual pages and valid links', async () => {
  assert.deepEqual([...paths].sort(), await authoredFiles());
  for (const i of items) {
    assert.ok(i.summary.length > 20 && i.bytes > 0);
    assert.ok(i.related.length && i.related.every((p) => paths.has(p)));
    const route = readRoute(itemLink(i));
    assert.equal(route.id, i.path);
    assert.equal(route.view, i.kind === 'doc' ? 'docs' : 'code');
    if (i.kind === 'doc') assert.ok(i.read.length > 30 && i.check.length > 30);
    else {
      assert.ok(i.steps.length >= 2);
      const lines = (await readFile(new URL('../../' + i.path, import.meta.url), 'utf8')).split(
        /\r?\n/
      );
      for (const s of i.steps) {
        assert.ok(s.start <= s.end && s.end <= i.lines);
        assert.ok(lines[s.start - 1].includes(s.symbol), i.path);
      }
    }
  }
});
test('stale source anchors fail instead of showing unrelated code', () =>
  assert.throws(
    () =>
      resolveSteps('x', 'abc', [
        ['x', 'a', 'a'],
        ['y', 'b', 'b'],
      ]),
    /якорь/
  ));
test('search includes paths, symbols, Russian spelling and tutorial keywords', () => {
  assert.ok(findItems(items, 'rb_consume').some((i) => i.path === 'database/procedures.sql'));
  assert.ok(
    findItems(items, 'приемка').some(
      (i) => i.path === 'docs/criteria.md' || i.path === 'database/procedures.sql'
    )
  );
  assert.equal(findItems(items, 'несуществующийфайл!!').length, 0);
});
test('reader state tolerates damaged or outdated storage', () => {
  assert.deepEqual(readerState('{', paths, 7), { stars: [], recent: [], progress: 0 });
  const s = readerState(
    JSON.stringify({ stars: ['README.md', 'gone', 'README.md'], recent: 13, progress: 80 }),
    paths,
    7
  );
  assert.deepEqual(s, { stars: ['README.md'], recent: [], progress: 7 });
  assert.equal(readerState('{"progress":-3}', paths, 7).progress, 0);
});
test('all tutorial steps have working references and retryable answers', () => {
  assert.equal(lessons.length, 7);
  for (const l of lessons) {
    assert.ok(paths.has(l.doc) && paths.has(l.code));
    assert.ok(correct(l, l.answer));
    assert.ok(!correct(l, 'ошибка'));
    assert.ok(l.hint && l.success && l.actions.length);
    if (l.options) assert.ok(l.options[Number(l.answer)]);
  }
  assert.ok(correct(lessons[1], ' RB-41014 '));
});
test('document links resolve relative to their own directory', () => {
  assert.equal(linkedPath('docs/README.md', 'diagrams/er.png'), 'docs/diagrams/er.png');
  assert.equal(linkedPath('README.md', 'pwa/README.md'), 'pwa/README.md');
  assert.equal(readRoute('#/%xx').view, 'missing');
});

test('independent desk procedures have distinct deep links and real references', () => {
  assert.equal(new Set(tasks.map((t) => t.id)).size, tasks.length);
  for (const t of tasks) {
    assert.ok(t.directions.length >= 2 && t.expected.length > 30);
    assert.ok(t.refs.every((r) => paths.has(r)));
  }
});

test('the atlas distributes the database setup scripts, not runtime secrets or dumps', () => {
  const published = [...paths]
    .filter((p) => p.startsWith('database/'))
    .map((p) => p.slice(9))
    .sort();
  assert.deepEqual(published, ['README.md', 'procedures.sql', 'schema.sql', 'verify.sql']);
  assert.deepEqual([...paths].filter((p) => p.startsWith('server/')).sort(), [
    'server/private/config.example.php',
    'server/private/create-user.php',
    'server/private/database.php',
    'server/private/gateway.php',
    'server/public/index.php',
  ]);
  assert.ok(
    items
      .filter((i) => i.path.endsWith('.php'))
      .every((i) => i.format === 'PHP' && i.url.endsWith('.php.txt'))
  );
  assert.ok(
    items
      .filter((i) => i.path.endsWith('.sql'))
      .every((i) => i.format === 'SQL' && i.url.endsWith('.sql.txt'))
  );
});
