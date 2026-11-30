// Small pure helpers shared with the build checks. All navigation stays in the static app.
export const STORE_KEY = 'remburo:atlas:reader:v1';
export function readRoute(hash = '') {
  try {
    const parts = decodeURIComponent(hash.replace(/^#\/?/, '')).split('/');
    return { view: parts.shift() || 'home', id: parts.join('/') };
  } catch {
    return { view: 'missing', id: '' };
  }
}
export const itemLink = (item) =>
  `#/${item.kind === 'code' ? 'code' : 'docs'}/${item.path.split('/').map(encodeURIComponent).join('/')}`;
export function normalize(value) {
  return String(value ?? '')
    .normalize('NFKC')
    .toLocaleLowerCase('ru')
    .replaceAll('ё', 'е')
    .trim();
}
export function findItems(items, query) {
  const words = normalize(query).split(/\s+/).filter(Boolean);
  return items.filter((i) => {
    const text = normalize(
      [
        i.title,
        i.path,
        i.format,
        i.group,
        i.summary,
        i.read,
        i.check,
        i.context,
        i.question,
        ...(i.actions || []),
        ...(i.directions || []),
        i.expected,
        ...(i.steps || []).map((s) => [s.title, s.symbol, s.text].join(' ')),
      ].join(' ')
    );
    return words.every((w) => text.includes(w));
  });
}
export function readerState(raw, knownPaths, total) {
  let s;
  try {
    s = JSON.parse(raw) || {};
  } catch {
    s = {};
  }
  const paths = (list) => [
    ...new Set((Array.isArray(list) ? list : []).filter((x) => knownPaths.has(x))),
  ];
  return {
    stars: paths(s.stars),
    recent: paths(s.recent).slice(0, 15),
    progress: Number.isInteger(s.progress) ? Math.min(total, Math.max(0, s.progress)) : 0,
  };
}
export function word(n, one, few, many) {
  const a = n % 100,
    b = n % 10;
  return a >= 11 && a <= 14 ? many : b === 1 ? one : b >= 2 && b <= 4 ? few : many;
}
export function sizeLabel(n) {
  return n >= 1048576
    ? (n / 1048576).toLocaleString('ru', { maximumFractionDigits: 1 }) + ' МБ'
    : Math.max(1, Math.round(n / 1024)) + ' КБ';
}
export const two = (n) => String(n).padStart(2, '0');
export function linkedPath(from, relative) {
  const u = new URL(relative, 'https://atlas.invalid/' + from);
  return u.origin === 'https://atlas.invalid' ? decodeURIComponent(u.pathname.slice(1)) : null;
}
