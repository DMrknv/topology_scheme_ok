import React, { useState } from 'react';
import {
  ArrowRight,
  ArrowUpRight,
  BookOpenCheck,
  Compass,
  History,
  Play,
  Route,
} from 'lucide-react';
import { Empty, ItemRow, ProgressBar, sections, useAtlas } from './shared.jsx';
import { two, word } from './core.js';
import { lessons } from './lessons.js';

export default function Overview() {
  const { items, byPath, reader } = useAtlas();
  const [recent, setRecent] = useState(false);
  const docs = items.filter((i) => i.kind === 'doc').length,
    code = items.length - docs,
    done = reader.progress,
    n = lessons.length;
  const counts = {
    docs: `${docs} ${word(docs, 'документ', 'документа', 'документов')}`,
    code: `${code} ${word(code, 'файл', 'файла', 'файлов')}`,
    guide: `${n} шагов`,
  };
  const featured = (
    recent
      ? reader.recent.slice(0, 3)
      : ['docs/requirements.md', 'docs/architecture.md', 'database/procedures.sql']
  )
    .map((p) => byPath.get(p))
    .filter(Boolean);
  return (
    <>
      <section className="hero">
        <div className="hero-grid" />
        <div className="hero-copy">
          <div className="hero-badge">
            <span className="beacon" />
            ЦЕНТР ДОКУМЕНТАЦИИ
          </div>
          <h1>Атлас мастерской</h1>
          <p>
            Ваш путеводитель по РемБюро: от первого
            <br className="wide-br" /> заказ-наряда до устройства системы.
          </p>
          <div className="hero-actions">
            <a className="button lime" href={done < n ? '#/guide/' + (done + 1) : '#/guide'}>
              <Play size={15} fill="currentColor" />
              {done === 0
                ? 'Начать практикум'
                : done === n
                  ? 'Итоги практикума'
                  : 'Продолжить практикум'}
            </a>
            <a className="hero-link" href="#/docs">
              К документам <ArrowRight size={15} />
            </a>
          </div>
        </div>
        <div className="drawing">
          <span className="draft-tick tl">+</span>
          <span className="draft-tick tr">+</span>
          <img
            src="./art/assembly.svg"
            alt="Аксонометрический чертёж стиральной машины со снятым люком"
          />
          <div className="drawing-caption">
            <i />
            РИС. 01 <b>/</b> СБОРОЧНЫЙ ЧЕРТЁЖ
          </div>
        </div>
      </section>
      <section className="modules">
        <div className="section-heading">
          <div className="heading-pair">
            <span className="section-index">01 /</span>
            <h2>Разделы атласа</h2>
          </div>
          <span className="tiny-label">
            <Compass size={13} /> НАВИГАЦИЯ
          </span>
        </div>
        <div className="module-grid">
          {Object.entries(sections).map(([key, { label, Icon, tone, description }], i) => (
            <a className={'module ' + tone} href={'#/' + key} key={key}>
              <div className="module-top">
                <span className={'module-icon ' + tone}>
                  <Icon size={25} />
                </span>
                <span className="module-no">МОДУЛЬ {two(i + 1)}</span>
              </div>
              <h3>{label}</h3>
              <p>{description}</p>
              <div className="module-bottom">
                <span>
                  <i />
                  {counts[key]}
                </span>
                <span className="circle-arrow">
                  <ArrowUpRight size={16} />
                </span>
              </div>
            </a>
          ))}
        </div>
      </section>
      <div className="overview-bottom">
        <section className="quick">
          <div className="section-heading">
            <div className="heading-pair">
              <span className="section-index">02 /</span>
              <h2>Быстрый доступ</h2>
            </div>
          </div>
          <div className="quick-box white">
            <div className="quick-tabs" aria-label="Материалы быстрого доступа">
              <button
                className={!recent ? 'chosen' : ''}
                onClick={() => setRecent(false)}
                aria-pressed={!recent}
              >
                <BookOpenCheck size={14} /> С чего начать
              </button>
              <button
                className={recent ? 'chosen' : ''}
                onClick={() => setRecent(true)}
                aria-pressed={recent}
              >
                <History size={14} /> Недавние
              </button>
            </div>
            {featured.length ? (
              featured.map((i) => <ItemRow key={i.path} item={i} />)
            ) : (
              <Empty title="Пока нет недавних материалов">
                Откройте документ или файл кода — он появится здесь.
              </Empty>
            )}
          </div>
        </section>
        <section className="route-section">
          <div className="section-heading">
            <div className="heading-pair">
              <span className="section-index">03 /</span>
              <h2>Мой маршрут</h2>
            </div>
          </div>
          <div className="route-card">
            <div className="route-cap">
              <Route size={16} /> УЧЕБНЫЙ МАРШРУТ
            </div>
            <h3>Путь сотрудника</h3>
            <p>Один ремонт за семь шагов.</p>
            <div className="progress-label">
              <span>Ваш прогресс</span>
              <b>
                {done} <em>/ {n}</em>
              </b>
            </div>
            <ProgressBar done={done} total={n} />
            <a href={done < n ? '#/guide/' + (done + 1) : '#/guide'} className="route-link">
              {done === n
                ? 'Посмотреть результат'
                : done
                  ? 'Продолжить маршрут'
                  : 'Перейти к первому шагу'}
              <ArrowRight size={15} />
            </a>
          </div>
        </section>
      </div>
    </>
  );
}
