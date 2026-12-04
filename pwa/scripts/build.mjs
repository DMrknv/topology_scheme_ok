import { createHash } from 'node:crypto';
import { appendFile, mkdir, readFile, readdir, writeFile, copyFile } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath, pathToFileURL } from 'node:url';
import { documents } from '../catalog/documents.mjs';
import { sources } from '../catalog/sources.mjs';
import { platform } from '../catalog/platform.mjs';

const APP = fileURLToPath(new URL('../', import.meta.url));
const ROOT = path.dirname(path.resolve(APP));
const OUT = path.join(APP, 'dist');
const skip = new Set(['node_modules', 'dist', 'obj', 'bin', '.git', '.vs', '__pycache__', '.venv']);
const formats = {
  sql: 'SQL',
  php: 'PHP',
  cs: 'C#',
  xaml: 'XAML',
  csproj: 'XML',
  manifest: 'XML',
  sln: 'SLN',
  ps1: 'PS1',
  py: 'PY',
  yml: 'YAML',
  csv: 'CSV',
  txt: 'TXT',
  mjs: 'JS',
  js: 'JS',
  jsx: 'JSX',
  html: 'HTML',
  css: 'CSS',
  json: 'JSON',
  svg: 'SVG',
  webmanifest: 'JSON',
  md: 'MD',
  drawio: 'DRAWIO',
  puml: 'PUML',
  pdf: 'PDF',
  png: 'PNG',
};
const sourceExt = new Set(
  'cs xaml csproj manifest sln ps1 py yml csv txt mjs js jsx html css json svg webmanifest'.split(
    ' '
  )
);
const docExt = new Set(['md', 'drawio', 'puml', 'png', 'pdf']);
const extras = [
  'release/RemBuro.exe',
  'release/RemBuro-Solution.zip',
  'release/RemBuro-MySQL8.sql',
  'release/RemBuro-Server.zip',
];
const extension = (p) => p.split('.').pop().toLowerCase();
async function* walk(root, prefix = '') {
  for (const file of await readdir(path.join(root, prefix), { withFileTypes: true })) {
    const name = path.posix.join(prefix, file.name);
    if (file.isDirectory() && !skip.has(file.name.toLowerCase())) yield* walk(root, name);
    else if (file.isFile()) yield name;
  }
}
export async function authoredFiles() {
  // Database workspaces may also contain .env files and SQL dumps. Never walk that directory.
  const publicDatabaseFiles = ['README.md', 'schema.sql', 'procedures.sql', 'verify.sql'];
  const paths = [
    'server/public/index.php',
    'server/private/database.php',
    'server/private/config.example.php',
    'server/private/gateway.php',
    'server/private/create-user.php',
    'tests/gateway.php',
    'README.md',
    'RemBuro.sln',
    '.gitignore',
    'release/SHA256SUMS',
    ...publicDatabaseFiles.map((f) => 'database/' + f),
  ];
  for (const dir of ['desktop', 'tests', 'tools', 'samples', '.github/workflows', 'pwa', 'docs']) {
    for await (const file of walk(path.join(ROOT, dir))) {
      const ext = extension(file);
      const isDocument = dir === 'docs' || (dir === 'pwa' && file.startsWith('materials/'));
      if (isDocument ? docExt.has(ext) : sourceExt.has(ext) || ext === 'md')
        paths.push(dir + '/' + file);
    }
  }
  return paths.sort();
}
export function resolveSteps(pathname, text, steps) {
  const lines = text.replaceAll('\r\n', '\n').replace(/\n$/, '').split('\n');
  if (steps.length < 2) throw Error('Нужны как минимум два пояснения: ' + pathname);
  return {
    lines: lines.length,
    steps: steps.map(([symbol, title, text, count = 8]) => {
      const index = lines.findIndex((line) => line.includes(symbol));
      if (index < 0) throw Error(`Не найден якорь ${JSON.stringify(symbol)} в ${pathname}`);
      return { symbol, title, text, start: index + 1, end: Math.min(lines.length, index + count) };
    }),
  };
}
export async function catalog() {
  const entries = [...documents, ...sources, ...platform];
  const names = new Set(entries.map((e) => e.path));
  if (names.size !== entries.length) throw Error('Повтор пути в каталоге');
  const expected = await authoredFiles();
  const missing = expected.filter((p) => !names.has(p));
  if (missing.length) throw Error('Нет отдельного разбора для: ' + missing.join(', '));
  return Promise.all(
    entries.map(async (entry) => {
      const { steps, ...meta } = entry;
      if (!expected.includes(entry.path)) throw Error('Путь вне области публикации: ' + entry.path);
      for (const link of entry.related)
        if (!names.has(link)) throw Error(`Нет связанного материала ${link} в ${entry.path}`);
      const bytes = await readFile(path.join(ROOT, entry.path));
      return {
        ...meta,
        ...(steps ? resolveSteps(entry.path, bytes.toString('utf8'), steps) : {}),
        bytes: bytes.length,
        format:
          (entry.path === 'release/SHA256SUMS' ? 'SHA256' : formats[extension(entry.path)]) ||
          'CFG',
        url: './library/' + entry.path.replace(/(^|\/)\./g, '$1dot-') + (steps ? '.txt' : ''),
      };
    })
  );
}
async function buildSite() {
  const items = await catalog();
  const { build } = await import('vite');
  await build({
    root: APP,
    configFile: path.join(APP, 'vite.config.mjs'),
    build: { outDir: OUT, emptyOutDir: true, license: { fileName: 'third-party.md' } },
  });
  // Vite lists the JS packages. The font files are CSS assets, not JS modules.
  for (const font of ['@fontsource-variable/manrope', '@fontsource/ibm-plex-mono']) {
    const license = await readFile(path.join(APP, 'node_modules', font, 'LICENSE'), 'utf8');
    await appendFile(path.join(OUT, 'third-party.md'), `\n## ${font} (OFL-1.1)\n\n${license}\n`);
  }
  const downloads = Object.fromEntries(extras.map((p) => [p, './library/' + p]));
  for (const [from, to] of [...items.map((i) => [i.path, i.url]), ...Object.entries(downloads)]) {
    const dest = path.join(OUT, to);
    await mkdir(path.dirname(dest), { recursive: true });
    await copyFile(path.join(ROOT, from), dest);
  }
  // Keep launch instructions visible when a reader opens the extracted bundle before serving it.
  await copyFile(path.join(APP, 'README.md'), path.join(OUT, 'README.md'));
  await writeFile(path.join(OUT, 'library.json'), JSON.stringify({ items, extras: downloads }));
  const template = await readFile(path.join(APP, 'sw.js'), 'utf8');
  const hash = createHash('sha256').update(template),
    files = [];
  for await (const name of walk(OUT)) files.push(name);
  for (const name of files.sort()) hash.update(name).update(await readFile(path.join(OUT, name)));
  const revision = hash.digest('hex').slice(0, 20);
  await writeFile(
    path.join(OUT, 'sw.js'),
    template
      .replace("'__REVISION__'", JSON.stringify(revision))
      .replace('/* __FILES__ */ []', JSON.stringify(files.map((f) => './' + f)))
  );
  console.log(
    `Атлас готов. Документы: ${items.filter((i) => i.kind === 'doc').length}. Разборы: ${items.filter((i) => i.kind === 'code').length}. Файлов офлайн: ${files.length}. Ревизия: ${revision}.`
  );
}
if (process.argv[1] && pathToFileURL(path.resolve(process.argv[1])).href === import.meta.url)
  await buildSite();
