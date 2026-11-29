import React, { createContext, useContext, useEffect, useRef, useState } from 'react';
import {
  ArrowLeft,
  ArrowRight,
  Bookmark,
  BookOpen,
  CodeXml,
  FileCode2,
  FileImage,
  FileText,
  FolderOpen,
  GitFork,
  GraduationCap,
  Layers3,
  LayoutPanelTop,
  SearchX,
  X,
} from 'lucide-react';
import { itemLink } from './core.js';
export const Atlas = createContext(null);
export const useAtlas = () => useContext(Atlas);
export const sections = {
  docs: {
    label: 'Документация',
    Icon: BookOpen,
    tone: 'sage',
    description: 'Проектные документы, схемы и макеты с пояснениями.',
  },
  code: {
    label: 'Разбор кода',
    Icon: CodeXml,
    tone: 'violet',
    description: 'Исходные файлы и комментарии к ключевым строкам.',
  },
  guide: {
    label: 'Практикум',
    Icon: GraduationCap,
    tone: 'sand',
    description: 'Интерактивное руководство от приёмки до выдачи.',
  },
};
export function FileIcon({ item, small = false }) {
  const Icon =
    item.kind === 'code'
      ? FileCode2
      : item.group === 'Диаграммы'
        ? GitFork
        : item.group === 'Макеты'
          ? LayoutPanelTop
          : item.path.endsWith('.png')
            ? FileImage
            : FileText;
  return (
    <span
      className={`file-icon ${item.kind === 'code' ? 'violet' : item.group === 'Макеты' ? 'sand' : 'sage'} ${small ? 'small' : ''}`}
    >
      <Icon size={small ? 17 : 21} />
    </span>
  );
}
export function Star({ item }) {
  const { reader, toggleStar } = useAtlas(),
    active = reader.stars.includes(item.path);
  return (
    <button
      className={'icon-button star ' + (active ? 'marked' : '')}
      aria-pressed={active}
      aria-label={(active ? 'Убрать из закладок: ' : 'В закладки: ') + item.title}
      title={active ? 'Убрать из закладок' : 'В закладки'}
      onClick={() => toggleStar(item.path)}
    >
      <Bookmark size={17} fill={active ? 'currentColor' : 'none'} />
    </button>
  );
}
export function ItemRow({ item, action, subtitle, star = false }) {
  return (
    <div className="item-row">
      <a className="item-main" href={itemLink(item)}>
        <FileIcon item={item} />
        <span className="item-text">
          <strong>{item.title}</strong>
          <small>{subtitle || item.path}</small>
        </span>
        <span className="format">{item.format}</span>
        {!star && <ArrowRight size={16} className="row-arrow" />}
      </a>
      {star && <Star item={item} />}
      {action}
    </div>
  );
}
export function PageIntro({ over, title, description, children }) {
  return (
    <header className="page-intro">
      <div className="eyebrow">
        <i />
        {over}
      </div>
      <h1>{title}</h1>
      <p>{description}</p>
      {children}
    </header>
  );
}
export function Empty({ title, children, search = false }) {
  const Icon = search ? SearchX : FolderOpen;
  return (
    <div className="empty">
      <span className="empty-icon">
        <Icon size={27} />
      </span>
      <h3>{title}</h3>
      <p>{children}</p>
    </div>
  );
}
export function Back({ to, children }) {
  return (
    <a className="back" href={'#/' + to}>
      <ArrowLeft size={15} />
      {children}
    </a>
  );
}
export function Modal({ title, close, children, className = '' }) {
  const ref = useRef(null),
    onClose = useRef(close);
  onClose.current = close;
  useEffect(() => {
    const el = ref.current;
    const prev = document.activeElement;
    el.showModal();
    const old = document.body.style.overflow;
    document.body.style.overflow = 'hidden';
    return () => {
      el.close();
      document.body.style.overflow = old;
      if (prev instanceof HTMLElement) prev.focus({ preventScroll: true });
    };
  }, []);
  return (
    <dialog
      ref={ref}
      aria-label={title}
      className={'modal ' + className}
      onCancel={(e) => {
        e.preventDefault();
        onClose.current();
      }}
      onClick={(e) => {
        if (e.target === ref.current) {
          const b = ref.current.getBoundingClientRect();
          if (e.clientX < b.left || e.clientX > b.right || e.clientY < b.top || e.clientY > b.bottom)
            onClose.current();
        }
      }}
    >
      {children}
    </dialog>
  );
}
export function Close({ onClick }) {
  return (
    <button type="button" className="icon-button" aria-label="Закрыть" onClick={onClick}>
      <X size={19} />
    </button>
  );
}
export function Related({ paths }) {
  const { byPath } = useAtlas();
  return (
    <section className="related">
      <h2>
        <Layers3 size={19} />
        Связанные материалы
      </h2>
      <div className="white panel-list">
        {paths
          .map((p) => byPath.get(p))
          .filter(Boolean)
          .map((x) => (
            <ItemRow key={x.path} item={x} />
          ))}
      </div>
    </section>
  );
}
export function useText(url) {
  const [result, set] = useState({ url: null, text: '', error: '' });
  useEffect(() => {
    if (!url) return;
    const a = new AbortController();
    fetch(url, { signal: a.signal })
      .then((r) => {
        if (!r.ok) throw Error(String(r.status));
        return r.text();
      })
      .then((text) => set({ url, text, error: '' }))
      .catch((e) => {
        if (e.name !== 'AbortError')
          set({
            url,
            text: '',
            error: 'Не удалось открыть файл. Проверьте подключение или готовность офлайн-копии.',
          });
      });
    return () => a.abort();
  }, [url]);
  return result.url === url ? result : { text: '', error: '', loading: true };
}
export function ProgressBar({ done, total }) {
  return (
    <div
      className="progress-track"
      role="progressbar"
      aria-label="Пройдено шагов"
      aria-valuemin={0}
      aria-valuemax={total}
      aria-valuenow={done}
    >
      {Array.from({ length: total }, (_, i) => (
        <i className={i < done ? 'done' : ''} key={i} />
      ))}
    </div>
  );
}
