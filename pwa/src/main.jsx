import React, { lazy, Suspense, useEffect, useMemo, useRef, useState } from 'react';
import { createRoot } from 'react-dom/client';
import {
  BookOpen,
  Bookmark,
  ChevronRight,
  Download,
  HardDrive,
  History,
  LayoutDashboard,
  Menu,
  Search as SearchIcon,
} from 'lucide-react';
import Overview from './Overview.jsx';
import Guide from './Guide.jsx';
import Search from './Search.jsx';
import { Atlas, Close, Empty, Modal, sections, useAtlas } from './shared.jsx';
import { readRoute, readerState, STORE_KEY } from './core.js';
import { lessons } from './lessons.js';
import './styles.css';
const Browser = lazy(() => import('./Library.jsx').then((m) => ({ default: m.Browser })));
const DocumentPage = lazy(() => import('./Library.jsx').then((m) => ({ default: m.DocumentPage })));
const Source = lazy(() => import('./Source.jsx'));
const titles = {
  home: 'Обзор',
  docs: 'Документация',
  code: 'Разбор кода',
  guide: 'Практикум',
  stars: 'Закладки',
  recent: 'Недавние',
};
const installState = { event: null };
window.addEventListener('beforeinstallprompt', (e) => {
  e.preventDefault();
  installState.event = e;
  window.dispatchEvent(new Event('atlas-install'));
});
window.addEventListener('appinstalled', () => {
  installState.event = null;
  window.dispatchEvent(new Event('atlas-install'));
});
function useDevice() {
  const [online, setOnline] = useState(navigator.onLine),
    [cache, setCache] = useState('loading'),
    [installed, setInstalled] = useState(
      matchMedia('(display-mode: standalone)').matches || navigator.standalone === true
    ),
    [canInstall, refresh] = useState(!!installState.event);
  useEffect(() => {
    let live = true;
    const net = () => setOnline(navigator.onLine),
      change = () => refresh(!!installState.event),
      installedEvent = () => setInstalled(true);
    window.addEventListener('online', net);
    window.addEventListener('offline', net);
    window.addEventListener('atlas-install', change);
    window.addEventListener('appinstalled', installedEvent);
    if (!window.isSecureContext || !('serviceWorker' in navigator)) setCache('unavailable');
    else
      navigator.serviceWorker
        .register('./sw.js', { scope: './', updateViaCache: 'none' })
        .then((reg) => {
          if (reg.installing)
            reg.installing.addEventListener('statechange', function () {
              if (live && this.state === 'redundant' && !reg.active) setCache('error');
            });
          return navigator.serviceWorker.ready;
        })
        .then(() => {
          if (live) setCache('ready');
        })
        .catch(() => {
          if (live) setCache('error');
        });
    return () => {
      live = false;
      window.removeEventListener('online', net);
      window.removeEventListener('offline', net);
      window.removeEventListener('atlas-install', change);
      window.removeEventListener('appinstalled', installedEvent);
    };
  }, []);
  async function install() {
    const e = installState.event;
    if (!e) return;
    try {
      await e.prompt();
      await e.userChoice;
    } finally {
      installState.event = null;
      refresh(false);
    }
  }
  return { online, cache, installed, canInstall, install };
}
function Side({ view, open, installed = false, mobile = false, close = () => {} }) {
  const { reader } = useAtlas();
  function row(id, Icon, label, extra) {
    return (
      <a
        key={id}
        href={'#/' + (id === 'home' ? '' : id)}
        onClick={close}
        className={'nav-link ' + (view === id ? 'active' : '')}
        aria-current={view === id ? 'page' : undefined}
      >
        <Icon size={18} />
        <span>{label}</span>
        {extra !== undefined && <small>{extra}</small>}
        {view === id && <i />}
      </a>
    );
  }
  return (
    <div className="side-inner">
      <div className="brandline">
        <a className="brand" href="#/" onClick={close}>
          <img src="./art/mark.svg" alt="" />
          <div>
            <strong>РемБюро</strong>
            <small>АТЛАС МАСТЕРСКОЙ</small>
          </div>
        </a>
        {mobile && <Close onClick={close} />}
      </div>
      <nav aria-label="Основная навигация">
        <div className="nav-label">РАБОЧЕЕ ПРОСТРАНСТВО</div>
        {row('home', LayoutDashboard, 'Обзор')}
        {Object.entries(sections).map(([k, v]) => row(k, v.Icon, v.label))}
        <div className="nav-label personal">ЛИЧНОЕ</div>
        {row('stars', Bookmark, 'Закладки', reader.stars.length)}
        {row('recent', History, 'Недавние')}
      </nav>
      <div className="side-bottom">
        <button className="install-tile" onClick={() => open('install')}>
          <div className="install-symbol">
            <Download size={17} />
          </div>
          <div>
            <strong>{installed ? 'Атлас на устройстве' : 'Установить атлас'}</strong>
            <small>Доступ без интернета</small>
          </div>
          <ChevronRight size={15} />
        </button>
        <div className="side-foot">
          <span className="version-dot" /> РемБюро Desktop <span>v1.0</span>
        </div>
      </div>
    </div>
  );
}
function Install({ device, close, storageOK }) {
  const [err, setErr] = useState('');
  const ok = device.cache === 'ready';
  const reason = {
    loading: 'Загружаем файлы для автономной работы…',
    unavailable: 'Для офлайн-режима нужен HTTPS или localhost и поддержка service worker.',
    error:
      'Не удалось сохранить офлайн-копию. Проверьте сеть и свободное место, затем обновите страницу.',
    ready: 'Материалы, шрифты и тренажёр сохранены для чтения без сети.',
  };
  return (
    <Modal title="Атлас на устройстве" close={close}>
      <div className="dialog-head">
        <span className="module-icon sage">
          <Download size={23} />
        </span>
        <Close onClick={close} />
      </div>
      <div className="install-body">
        <span className="eyebrow">ПРИЛОЖЕНИЕ / PWA</span>
        <h2>Атлас на устройстве</h2>
        <p>Откройте документацию как отдельное приложение — без запуска настольной мастерской.</p>
        <div className={'offline-note ' + (ok ? 'ok' : '')}>
          <HardDrive size={20} />
          <div>
            <strong>{ok ? 'Офлайн-копия готова' : 'Автономный доступ'}</strong>
            <p>{reason[device.cache]}</p>
          </div>
        </div>
        {device.installed ? (
          <p className="notice">Атлас уже открыт как приложение.</p>
        ) : device.canInstall ? (
          <button
            className="button dark"
            onClick={() =>
              device
                .install()
                .catch(() => setErr('Не удалось открыть установку. Используйте меню браузера.'))
            }
          >
            <Download size={16} /> Установить PWA
          </button>
        ) : (
          <>
            <h3>Как установить</h3>
            <p>
              В Chrome или Edge выберите в меню браузера «Установить приложение». На iPhone в Safari:
              «Поделиться» → «На экран Домой». Если атлас открыт в окне предпросмотра, откройте его{' '}
              <a href="./" target="_blank" rel="noreferrer">
                в отдельной вкладке ↗
              </a>
              .
            </p>
          </>
        )}
        {err && <p role="alert">{err}</p>}
        <small>
          {storageOK
            ? 'Закладки и учебный прогресс хранятся только в этом браузере.'
            : 'Хранилище браузера недоступно: прогресс сохранится лишь до закрытия вкладки.'}{' '}
          Очистка данных сайта удалит локальные записи и офлайн-копию.
        </small>
      </div>
    </Modal>
  );
}
function App({ catalog }) {
  const items = catalog.items,
    byPath = useMemo(() => new Map(items.map((i) => [i.path, i])), [items]);
  const [reader, changeReader] = useState(() => {
    let raw = null;
    try {
      raw = localStorage.getItem(STORE_KEY);
    } catch {}
    return readerState(raw, byPath, lessons.length);
  });
  const [storageOK, setStorageOK] = useState(true);
  const [hash, setHash] = useState(location.hash),
    [modal, setModal] = useState('');
  const device = useDevice();
  const bodyRef = useRef(null);
  const { view, id } = readRoute(hash),
    item = (view === 'docs' || view === 'code') && id ? byPath.get(id) : null;
  const validItem = item && (view === 'code') === (item.kind === 'code') ? item : null;
  useEffect(() => {
    const fn = () => {
      setHash(location.hash);
      setModal('');
      window.scrollTo(0, 0);
      bodyRef.current?.focus({ preventScroll: true });
    };
    const key = (e) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === 'k') {
        e.preventDefault();
        setModal((p) => (p === 'search' ? '' : 'search'));
      }
    };
    window.addEventListener('hashchange', fn);
    window.addEventListener('keydown', key);
    return () => {
      window.removeEventListener('hashchange', fn);
      window.removeEventListener('keydown', key);
    };
  }, []);
  useEffect(() => {
    try {
      localStorage.setItem(STORE_KEY, JSON.stringify(reader));
      setStorageOK(true);
    } catch {
      setStorageOK(false);
    }
  }, [reader]);
  useEffect(() => {
    if (validItem)
      changeReader((r) => ({
        ...r,
        recent: [validItem.path, ...r.recent.filter((x) => x !== validItem.path)].slice(0, 15),
      }));
    document.title = (validItem?.title || titles[view] || 'Материал не найден') + ' · Атлас РемБюро';
  }, [validItem, view]);
  const toggleStar = (path) =>
    changeReader((r) => ({
      ...r,
      stars: r.stars.includes(path) ? r.stars.filter((s) => s !== path) : [path, ...r.stars],
    }));
  const close = () => setModal('');
  let page;
  if (view === 'home' && !id) page = <Overview />;
  else if ((view === 'docs' || view === 'code') && id && validItem)
    page = view === 'docs' ? <DocumentPage key={id} item={item} /> : <Source key={id} item={item} />;
  else if (['docs', 'code', 'recent', 'stars'].includes(view) && !id)
    page = <Browser key={view} view={view} />;
  else if (view === 'guide') page = <Guide id={id} />;
  else
    page = (
      <Empty title="Материал не найден">
        Проверьте адрес или вернитесь <a href="#/">к обзору атласа</a>.
      </Empty>
    );
  return (
    <Atlas.Provider value={{ items, byPath, extras: catalog.extras, reader, changeReader, toggleStar }}>
      <a
        className="skip"
        href="#main"
        onClick={(e) => {
          e.preventDefault();
          bodyRef.current?.focus();
        }}
      >
        К содержанию
      </a>
      <aside className="sidebar">
        <Side installed={device.installed} view={view} open={setModal} />
      </aside>
      <div className="workspace">
        <header className="topbar">
          <button
            className="icon-button hamburger"
            aria-label="Открыть навигацию"
            onClick={() => setModal('menu')}
          >
            <Menu size={21} />
          </button>
          <div className="crumb">
            <BookOpen size={16} />
            <a href="#/">Атлас</a>
            <ChevronRight size={13} />
            {id && titles[view] ? (
              <a className="current" href={'#/' + view}>
                {titles[view]}
              </a>
            ) : (
              <span>{titles[view] || 'Поиск'}</span>
            )}
            {id && (
              <>
                <ChevronRight size={13} className="leaf-separator" />
                <span className="leaf">
                  {validItem?.title ||
                    (view === 'guide'
                      ? id.startsWith('tasks')
                        ? 'Рабочие операции'
                        : 'Шаг ' + id
                      : 'Материал')}
                </span>
              </>
            )}
          </div>
          <div className="top-tools">
            <button
              className="global-search"
              onClick={() => setModal('search')}
              aria-label="Поиск по атласу"
            >
              <SearchIcon size={15} />
              <span>Поиск по атласу</span>
              <kbd>Ctrl K</kbd>
            </button>
            <button
              className="connection"
              onClick={() => setModal('install')}
              title="Состояние приложения"
            >
              <i className={device.online ? '' : 'off'} />
              {device.online ? 'Онлайн' : 'Офлайн'}
            </button>
          </div>
        </header>
        <main id="main" tabIndex="-1" ref={bodyRef} className="page">
          {!storageOK && (
            <p className="notice" role="status">
              Хранилище браузера недоступно: закладки и прогресс сохранятся только до закрытия вкладки.
            </p>
          )}
          <Suspense fallback={<p className="status-msg">Открываем раздел…</p>}>{page}</Suspense>
          <footer className="page-foot">
            <span>
              РЕМБЮРО <b>/</b> ТЕХНИЧЕСКИЙ АТЛАС
            </span>
            <span>ИЗДАНИЕ 01</span>
          </footer>
        </main>
      </div>
      {modal === 'search' && <Search close={close} />}
      {modal === 'install' && <Install device={device} close={close} storageOK={storageOK} />}
      {modal === 'menu' && (
        <Modal title="Навигация" close={close} className="drawer">
          <Side mobile installed={device.installed} view={view} open={setModal} close={close} />
        </Modal>
      )}
    </Atlas.Provider>
  );
}
const root = createRoot(document.getElementById('root'));
fetch('./library.json')
  .then((r) => {
    if (!r.ok) throw Error();
    return r.json();
  })
  .then((catalog) => root.render(<App catalog={catalog} />))
  .catch(() =>
    root.render(
      <div className="boot-error">
        <h1>Не удалось открыть атлас</h1>
        <p>Для первой загрузки нужна сеть. Проверьте соединение и повторите попытку.</p>
        <button className="button dark" onClick={() => location.reload()}>
          Обновить
        </button>
      </div>
    )
  );
