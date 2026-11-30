import React, { useState } from 'react';
import {
  ArrowDownToLine,
  ArrowRight,
  BookOpen,
  ChevronDown,
  Eye,
  ListFilter,
  Search,
  X,
} from 'lucide-react';
import { Back, Empty, FileIcon, PageIntro, Related, Star, useAtlas, useText } from './shared.jsx';
import { findItems, itemLink, linkedPath, sizeLabel, word } from './core.js';
import ReactMarkdown from 'react-markdown';
import remarkGfm from 'remark-gfm';

export function Browser({ view }) {
  const { items, reader, byPath } = useAtlas();
  const [q, setQ] = useState(''),
    [group, setGroup] = useState('Все'),
    [format, setFormat] = useState('Все форматы');
  const shelf = view === 'stars' || view === 'recent';
  const all = shelf
    ? (view === 'stars' ? reader.stars : reader.recent).map((p) => byPath.get(p)).filter(Boolean)
    : items.filter((i) => i.kind === (view === 'code' ? 'code' : 'doc'));
  const groups = ['Все', ...new Set(all.map((i) => i.group))],
    formats = ['Все форматы', ...new Set(all.map((i) => i.format).sort())];
  const visible = findItems(all, q).filter(
    (i) => (group === 'Все' || i.group === group) && (format === 'Все форматы' || i.format === format)
  );
  const title =
    view === 'docs'
      ? 'Библиотека документов'
      : view === 'code'
        ? 'Разбор исходного кода'
        : view === 'stars'
          ? 'Закладки'
          : 'Недавние материалы';
  const description =
    view === 'docs'
      ? 'У каждого документа есть пояснение, оригинал и ссылки на связанные материалы.'
      : view === 'code'
        ? 'Выберите файл, чтобы разобрать его назначение и пройти по ключевым строкам настоящего исходника.'
        : view === 'stars'
          ? 'Сохранённые вами материалы. Коллекция остаётся в этом браузере.'
          : 'Последние 15 документов и исходников, которые вы открывали в атласе.';
  const reset = () => {
    setQ('');
    setGroup('Все');
    setFormat('Все форматы');
  };
  return (
    <>
      <PageIntro
        over={
          shelf ? 'Личная полка' : view === 'docs' ? 'Модуль 01 / Библиотека' : 'Модуль 02 / Исходники'
        }
        title={title}
        description={description}
      />
      {(all.length > 0 || !shelf) && (
        <div className="filter-block">
          <div className="filter-line">
            <label className="field-search">
              <Search size={18} />
              <input
                aria-label="Поиск в разделе"
                value={q}
                onChange={(e) => setQ(e.target.value)}
                placeholder={
                  view === 'code' ? 'Имя файла, путь или метод…' : 'Найти материал в разделе…'
                }
              />
              {q && (
                <button className="icon-button" onClick={() => setQ('')} aria-label="Очистить поиск">
                  <X size={14} />
                </button>
              )}
            </label>
            <label className="select-wrap">
              <ListFilter size={15} />
              <select
                aria-label="Формат материала"
                value={format}
                onChange={(e) => setFormat(e.target.value)}
              >
                {formats.map((g) => (
                  <option key={g}>{g}</option>
                ))}
              </select>
              <ChevronDown size={14} />
            </label>
          </div>
          <div className="filter-tags" aria-label="Группы материалов">
            {groups.map((g) => (
              <button
                className={group === g ? 'chosen' : ''}
                key={g}
                aria-pressed={group === g}
                onClick={() => setGroup(g)}
              >
                {g === 'Все' ? 'Все материалы' : g}
              </button>
            ))}
          </div>
        </div>
      )}
      <div className="list-caption">
        <span>
          {visible.length} {word(visible.length, 'материал', 'материала', 'материалов')}
        </span>
        <span>
          {view === 'code'
            ? 'ПУТЬ В РЕПОЗИТОРИИ'
            : view === 'recent'
              ? 'ПОСЛЕДНИЕ СВЕРХУ'
              : 'КАТАЛОГ АТЛАСА'}
        </span>
      </div>
      {visible.length ? (
        <div className={'catalog-list white ' + (view === 'code' ? 'code-list' : '')}>
          {visible.map((i) => (
            <div className="catalog-entry" key={i.path}>
              <a href={itemLink(i)}>
                <FileIcon item={i} />
                <div className="catalog-info">
                  <div className="catalog-line">
                    <h3>{i.title}</h3>
                    <span className="format">{i.format}</span>
                  </div>
                  <p>{i.summary}</p>
                  <small>
                    {i.path}
                    {i.kind === 'code' && `  ·  ${i.steps.length} фрагм.`}
                  </small>
                </div>
                <ArrowRight size={17} className="row-arrow" />
              </a>
              <Star item={i} />
            </div>
          ))}
        </div>
      ) : (
        <div className="white">
          <Empty
            title={
              all.length
                ? 'Материалы не найдены'
                : view === 'stars'
                  ? 'Здесь будут ваши закладки'
                  : 'Вы пока ничего не открывали'
            }
            search={all.length > 0}
          >
            {all.length ? (
              <button className="text-btn" onClick={reset}>
                Сбросить поиск и фильтры
              </button>
            ) : (
              <>
                Откройте <a href="#/docs">библиотеку</a>
                {view === 'stars'
                  ? ' и нажмите значок закладки у документа.'
                  : ' — просмотренные материалы появятся в этом списке.'}
              </>
            )}
          </Empty>
        </div>
      )}
    </>
  );
}
function MarkdownFile({ item, text }) {
  const { byPath, extras } = useAtlas();
  return (
    <article className="markdown">
      <ReactMarkdown
        remarkPlugins={[remarkGfm]}
        components={{
          a: ({ href, children }) => {
            if (!href) return children;
            const path = linkedPath(item.path, href);
            const target = byPath.get(path);
            const fallback = extras[path] || (path === 'docs/diagrams/' ? '#/docs' : null);
            if (target) return <a href={itemLink(target)}>{children}</a>;
            if (fallback)
              return (
                <a href={fallback} download={extras[path] ? path.split('/').pop() : undefined}>
                  {children}
                </a>
              );
            return /^https?:\/\//.test(href) ? (
              <a href={href} rel="noreferrer" target="_blank">
                {children}
              </a>
            ) : (
              <span>{children}</span>
            );
          },
          table: ({ children }) => (
            <div className="table-scroll">
              <table>{children}</table>
            </div>
          ),
        }}
      >
        {text}
      </ReactMarkdown>
    </article>
  );
}
function Original({ item }) {
  const isText = !['PDF', 'PNG'].includes(item.format);
  const file = useText(isText ? item.url : null);
  if (item.format === 'PDF')
    return (
      <div className="pdf-view">
        <p>
          Листайте оригинал ниже или{' '}
          <a href={item.url} target="_blank" rel="noreferrer">
            откройте PDF отдельно ↗
          </a>
          .
        </p>
        <object data={item.url} type="application/pdf" title={item.title}>
          <a href={item.url} target="_blank" rel="noreferrer">
            Открыть оригинал в просмотрщике PDF
          </a>
        </object>
      </div>
    );
  if (item.format === 'PNG')
    return (
      <a className="diagram-view" href={item.url} target="_blank" rel="noreferrer">
        <img src={item.url} alt={item.title} />
        <span>
          <Eye size={15} /> Открыть в полном размере
        </span>
      </a>
    );
  if (file.loading || file.error)
    return (
      <p className="status-msg" role="status">
        {file.error || 'Загружаем файл…'}
      </p>
    );
  return item.format === 'MD' ? (
    <MarkdownFile item={item} text={file.text} />
  ) : (
    <pre className="raw-doc" tabIndex="0" aria-label="Текст исходного документа">
      {file.text}
    </pre>
  );
}
export function DocumentPage({ item }) {
  const [tab, setTab] = useState('overview');
  return (
    <>
      <Back to="docs">В библиотеку</Back>
      <div className="detail-top">
        <div className="detail-cover sage">
          <FileIcon item={item} />
        </div>
        <div className="detail-meta">
          <span className="eyebrow">{item.group}</span>
          <h1>{item.title}</h1>
          <div className="path">{item.path}</div>
        </div>
        <Star item={item} />
      </div>
      <div className="file-bar">
        <div>
          <span className="format">{item.format}</span>
          <span>{sizeLabel(item.bytes)}</span>
        </div>
        <a className="download" href={item.url} download={item.path.split('/').pop()}>
          <ArrowDownToLine size={15} />
          Скачать оригинал
        </a>
      </div>
      <div className="tabs">
        <button
          className={tab === 'overview' ? 'selected' : ''}
          aria-pressed={tab === 'overview'}
          onClick={() => setTab('overview')}
        >
          <BookOpen size={16} />
          Объяснение
        </button>
        <button
          className={tab === 'file' ? 'selected' : ''}
          aria-pressed={tab === 'file'}
          onClick={() => setTab('file')}
        >
          <Eye size={16} />
          Оригинал
        </button>
      </div>
      {tab === 'file' ? (
        <section className="white original">
          <Original item={item} />
        </section>
      ) : (
        <div className="doc-summary white">
          <span className="eyebrow">
            <i /> ПАСПОРТ ДОКУМЕНТА
          </span>
          <h2>Зачем нужен этот документ</h2>
          <p className="lead">{item.summary}</p>
          <section>
            <div className="mini-number">01</div>
            <div>
              <h3>Как его читать</h3>
              <p>{item.read}</p>
            </div>
          </section>
          <section>
            <div className="mini-number">02</div>
            <div>
              <h3>На что обратить внимание</h3>
              <p>{item.check}</p>
            </div>
          </section>
          <button className="button outline" onClick={() => setTab('file')}>
            Изучить оригинал <ArrowRight size={15} />
          </button>
        </div>
      )}
      <Related paths={item.related} />
    </>
  );
}
