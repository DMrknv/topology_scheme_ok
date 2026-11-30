import React, { useEffect, useRef, useState } from 'react';
import { GraduationCap, Search as SearchIcon } from 'lucide-react';
import { Close, Empty, FileIcon, Modal, useAtlas } from './shared.jsx';
import { findItems, itemLink, two } from './core.js';
import { lessons, tasks } from './lessons.js';
const steps = lessons.map((l, i) => ({
  ...l,
  kind: 'guide',
  path: `Шаг ${two(i + 1)} · ${l.tag}`,
  format: 'ШАГ',
  group: 'Практикум',
  link: '#/guide/' + (i + 1),
}));
const operations = tasks.map((t) => ({
  ...t,
  kind: 'guide',
  path: 'Операция · ' + t.summary,
  format: 'ГИД',
  group: 'Рабочие операции',
  link: '#/guide/tasks/' + t.id,
}));
export default function Search({ close }) {
  const { items } = useAtlas();
  const [q, setQ] = useState(''),
    [kind, setKind] = useState('all'),
    [active, setActive] = useState(0);
  const input = useRef(null),
    list = useRef(null);
  const all = [...items, ...steps, ...operations].filter((i) => kind === 'all' || i.kind === kind);
  const matches = findItems(all, q);
  const found = matches.slice(0, 35);
  useEffect(() => {
    input.current?.focus();
  }, []);
  useEffect(() => {
    list.current?.children[active]?.scrollIntoView({ block: 'nearest' });
  }, [active]);
  const goto = (i) => {
    if (!i) return;
    close();
    location.hash = i.link || itemLink(i);
  };
  function key(e) {
    if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
      e.preventDefault();
      setActive((n) => Math.max(0, Math.min(found.length - 1, n + (e.key === 'ArrowDown' ? 1 : -1))));
    } else if (e.key === 'Enter') {
      e.preventDefault();
      goto(found[active]);
    }
  }
  return (
    <Modal title="Поиск по атласу" close={close} className="search-dialog">
      <div className="command-input">
        <SearchIcon size={21} />
        <input
          ref={input}
          autoFocus
          value={q}
          onChange={(e) => {
            setQ(e.target.value);
            setActive(0);
          }}
          onKeyDown={key}
          placeholder="Поиск по всему атласу…"
          aria-label="Запрос для поиска"
          role="combobox"
          aria-expanded="true"
          aria-controls="command-results"
          aria-activedescendant={found[active] ? 'result-' + active : undefined}
        />
        <Close onClick={close} />
      </div>
      <div className="command-tabs">
        {[
          ['all', 'Все'],
          ['doc', 'Документы'],
          ['code', 'Код'],
          ['guide', 'Практикум'],
        ].map(([id, label]) => (
          <button
            key={id}
            className={kind === id ? 'chosen' : ''}
            aria-pressed={kind === id}
            onClick={() => {
              setKind(id);
              setActive(0);
              input.current?.focus();
            }}
          >
            {label}
          </button>
        ))}
      </div>
      <div className="command-caption">
        {q ? 'СОВПАДЕНИЯ' : 'БЫСТРЫЙ ПЕРЕХОД'}
        {matches.length > 35 ? ' · первые 35 из ' + matches.length : ''}
      </div>
      <div
        className="command-results"
        id="command-results"
        role="listbox"
        aria-label="Результаты поиска"
        ref={list}
      >
        {found.map((i, n) => (
          <button
            role="option"
            aria-selected={active === n}
            key={i.path}
            id={'result-' + n}
            className={active === n ? 'active' : ''}
            onMouseMove={() => setActive(n)}
            onClick={() => goto(i)}
          >
            {i.kind === 'guide' ? (
              <span className="file-icon sand">
                <GraduationCap size={20} />
              </span>
            ) : (
              <FileIcon item={i} />
            )}
            <span className="item-text">
              <strong>{i.title}</strong>
              <small>{i.path}</small>
            </span>
            <span className="format">{i.format}</span>
          </button>
        ))}
      </div>
      {!found.length && (
        <Empty search title="Совпадений нет">
          Попробуйте название документа, метода или этапа ремонта.
        </Empty>
      )}
      <div className="command-help">
        <span>
          <kbd>↑</kbd>
          <kbd>↓</kbd> выбор
        </span>
        <span>
          <kbd>Enter</kbd> открыть
        </span>
        <span>
          <kbd>Esc</kbd> закрыть
        </span>
      </div>
    </Modal>
  );
}
