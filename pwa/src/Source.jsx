import React, { useEffect, useMemo, useRef, useState } from 'react';
import hljs from 'highlight.js/lib/core';
import csharp from 'highlight.js/lib/languages/csharp';
import xml from 'highlight.js/lib/languages/xml';
import javascript from 'highlight.js/lib/languages/javascript';
import python from 'highlight.js/lib/languages/python';
import powershell from 'highlight.js/lib/languages/powershell';
import json from 'highlight.js/lib/languages/json';
import css from 'highlight.js/lib/languages/css';
import yaml from 'highlight.js/lib/languages/yaml';
import sql from 'highlight.js/lib/languages/sql';
import php from 'highlight.js/lib/languages/php';
import {
  ArrowDownToLine,
  ChevronLeft,
  ChevronRight,
  CodeXml,
  FileCode2,
  ListTree,
} from 'lucide-react';
import { Back, Related, Star, useText } from './shared.jsx';
import { two, word } from './core.js';
Object.entries({ csharp, xml, javascript, python, powershell, json, css, yaml, sql, php }).forEach(
  ([id, fn]) => hljs.registerLanguage(id, fn)
);
const langs = {
  'C#': 'csharp',
  XAML: 'xml',
  XML: 'xml',
  HTML: 'xml',
  SVG: 'xml',
  JS: 'javascript',
  JSX: 'javascript',
  CSS: 'css',
  JSON: 'json',
  PY: 'python',
  PS1: 'powershell',
  YAML: 'yaml',
  SQL: 'sql',
  PHP: 'php',
};
function CodeLine({ value, language }) {
  // Only escaped highlighter output becomes markup. Plain formats are rendered by React.
  if (!language) return <code>{value || ' '}</code>;
  return (
    <code
      dangerouslySetInnerHTML={{
        __html: hljs.highlight(value || ' ', { language, ignoreIllegals: true }).value,
      }}
    />
  );
}
export default function Source({ item }) {
  const [step, setStep] = useState(0),
    [full, setFull] = useState(false);
  const panel = useRef(null);
  const { text, error, loading } = useText(item.url);
  const lines = useMemo(() => text.replaceAll('\r\n', '\n').replace(/\n$/, '').split('\n'), [text]);
  const current = item.steps[step];
  function select(idx) {
    setStep(idx);
    setFull(false);
    if (panel.current) panel.current.scrollTop = 0;
  }
  const rendered = useMemo(() => {
    if (loading || error) return null;
    const start = full ? 1 : current.start,
      end = full ? lines.length : current.end;
    return lines.slice(start - 1, end).map((v, i) => {
      let n = start + i;
      return (
        <div
          className={
            'code-line ' +
            (n === current.start
              ? 'line-mark'
              : full && n > current.start && n <= current.end
                ? 'line-range'
                : '')
          }
          key={n}
        >
          <span className="ln">{n}</span>
          <CodeLine value={v} language={langs[item.format]} />
        </div>
      );
    });
  }, [lines, current, full, loading, error, item.format]);
  useEffect(() => {
    const mark = panel.current?.querySelector('.line-mark');
    if (full && mark) panel.current.scrollTop = Math.max(0, mark.offsetTop - 12);
  }, [full, rendered]);
  return (
    <>
      <Back to="code">К исходным файлам</Back>
      <div className="detail-top">
        <span className="detail-cover violet">
          <FileCode2 size={29} />
        </span>
        <div className="detail-meta">
          <span className="eyebrow">{item.group}</span>
          <h1>{item.title}</h1>
          <div className="path">{item.path}</div>
        </div>
        <Star item={item} />
      </div>
      <p className="detail-lead">{item.summary}</p>
      <div className="file-bar">
        <div>
          <span className="format">{item.format}</span>
          <span>
            {item.lines} {word(item.lines, 'строка', 'строки', 'строк')} · {item.steps.length}{' '}
            фрагм.
          </span>
        </div>
        <a className="download" href={item.url} download={item.title}>
          <ArrowDownToLine size={15} /> Скачать файл
        </a>
      </div>
      <div className="walkthrough white">
        <div className="walk-index">
          <span className="eyebrow violet-text">
            <ListTree size={16} /> КАРТА ФАЙЛА
          </span>
          <div className="step-pills">
            {item.steps.map((s, i) => (
              <button
                className={i === step ? 'on' : ''}
                aria-pressed={i === step}
                key={i}
                onClick={() => select(i)}
              >
                <small>{two(i + 1)}</small>
                {s.title}
              </button>
            ))}
          </div>
        </div>
        <div className="annotation" aria-live="polite">
          <span className="eyebrow">
            ФРАГМЕНТ {two(step + 1)} / {two(item.steps.length)}
          </span>
          <h2>{current.title}</h2>
          <p>{current.text}</p>
        </div>
        <div className="code-toolbar">
          <span>
            <CodeXml size={16} /> {item.title}
          </span>
          <div>
            <button
              className={!full ? 'on' : ''}
              onClick={() => setFull(false)}
              aria-pressed={!full}
            >
              Фрагмент
            </button>
            <button className={full ? 'on' : ''} onClick={() => setFull(true)} aria-pressed={full}>
              Весь файл
            </button>
          </div>
        </div>
        <div
          className="source-code"
          ref={panel}
          tabIndex="0"
          aria-label="Исходный код с номерами строк"
        >
          {error || loading ? <p>{error || 'Загружаем исходник…'}</p> : rendered}
        </div>
        <div className="walk-footer">
          <span className="mono">
            СТРОКИ {current.start}–{current.end}
          </span>
          <div>
            <button
              className="icon-button"
              aria-label="Предыдущий фрагмент"
              disabled={step === 0}
              onClick={() => select(step - 1)}
            >
              <ChevronLeft size={18} />
            </button>
            <button
              className="button outline small"
              disabled={step === item.steps.length - 1}
              onClick={() => select(step + 1)}
            >
              Далее <ChevronRight size={15} />
            </button>
          </div>
        </div>
      </div>
      <Related paths={item.related} />
    </>
  );
}
