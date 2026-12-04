import React, { useState } from 'react';
import {
  ArrowRight,
  ArrowDownToLine,
  BookOpen,
  ChevronDown,
  BadgeCheck,
  Check,
  CheckCircle2,
  ChevronRight,
  CircleAlert,
  Lightbulb,
  ListChecks,
  RotateCcw,
  Route,
  Wrench,
} from 'lucide-react';
import { Back, Close, Empty, Modal, PageIntro, ProgressBar, Related, useAtlas } from './shared.jsx';
import { itemLink, two } from './core.js';
import { correct, lessons, tasks } from './lessons.js';

function ResetGuide() {
  const { changeReader } = useAtlas();
  const [open, setOpen] = useState(false);
  return (
    <>
      <button className="text-btn muted" onClick={() => setOpen(true)}>
        <RotateCcw size={14} /> Сбросить прогресс
      </button>
      {open && (
        <Modal title="Сбросить прогресс практикума?" close={() => setOpen(false)}>
          <div className="dialog-head">
            <h2>Начать маршрут заново?</h2>
            <Close onClick={() => setOpen(false)} />
          </div>
          <p className="dialog-copy">
            Сбросятся только пройденные шаги практикума. Закладки и история чтения останутся.
          </p>
          <div className="dialog-actions">
            <button className="button outline" onClick={() => setOpen(false)}>
              Отмена
            </button>
            <button
              className="button dark"
              onClick={() => {
                changeReader((r) => ({ ...r, progress: 0 }));
                setOpen(false);
                location.hash = '#/guide/1';
              }}
            >
              Сбросить и начать
            </button>
          </div>
        </Modal>
      )}
    </>
  );
}
function StepIndex({ current }) {
  const { reader } = useAtlas();
  return (
    <aside className="lesson-index white">
      <span className="eyebrow">
        <Route size={15} /> МАРШРУТ
      </span>
      <div>
        {lessons.map((l, i) => (
          <a
            href={'#/guide/' + (i + 1)}
            key={l.title}
            className={(current === i ? 'current ' : '') + (reader.progress > i ? 'completed' : '')}
            aria-current={current === i ? 'step' : undefined}
          >
            <span>{reader.progress > i ? <Check size={14} /> : two(i + 1)}</span>
            {l.title}
          </a>
        ))}
      </div>
    </aside>
  );
}
function Lesson({ idx }) {
  const { reader, changeReader, extras } = useAtlas();
  const l = lessons[idx];
  const [value, setValue] = useState(''),
    [feedback, setFeedback] = useState(reader.progress > idx ? 'good' : ''),
    [hint, setHint] = useState(false);
  function submit(e) {
    e.preventDefault();
    if (reader.progress < idx) return;
    if (!correct(l, value)) {
      setFeedback('bad');
      return;
    }
    setFeedback('good');
    changeReader((r) => ({ ...r, progress: Math.max(r.progress, idx + 1) }));
  }
  const good = feedback === 'good';
  return (
    <>
      <Back to="guide">К маршруту обучения</Back>
      <PageIntro
        over={`Практикум / Шаг ${two(idx + 1)} из ${two(lessons.length)}`}
        title={l.title}
        description={l.summary}
      />
      <div className="lesson-layout">
        <StepIndex current={idx} />
        <div className="lesson-body">
          <div className="lesson-context">
            <span className="eyebrow">
              <Wrench size={14} /> УЧЕБНЫЙ СЛУЧАЙ · RB-41014
            </span>
            <p>{l.context}</p>
          </div>
          <div className="white lesson-instructions">
            <h2>Действия в программе</h2>
            <ol>
              {l.actions.map((a, i) => (
                <li key={a}>
                  <b>{two(i + 1)}</b>
                  <span>{a}</span>
                </li>
              ))}
            </ol>
            {idx === 0 && (
              <a className="download" href={extras['release/RemBuro.exe']} download="RemBuro.exe">
                <ArrowDownToLine size={15} /> Скачать RemBuro.exe для Windows
              </a>
            )}
          </div>
          <form className="white exercise" onSubmit={submit}>
            <span className="eyebrow">
              <ListChecks size={15} /> САМОПРОВЕРКА
            </span>
            <h2>{l.question}</h2>
            {reader.progress < idx ? (
              <div className="notice">
                Шаг доступен для чтения. Чтобы выполнить задание, сначала{' '}
                <a href={'#/guide/' + (reader.progress + 1)}>пройдите шаг {reader.progress + 1}</a>.
              </div>
            ) : good ? (
              <div className="feedback success" role="status">
                <CheckCircle2 size={21} />
                <div>
                  <b>Верно. Шаг пройден!</b>
                  <p>{l.success}</p>
                </div>
              </div>
            ) : (
              <>
                {l.options ? (
                  <fieldset className="answers">
                    <legend className="sr-only">Выберите ответ</legend>
                    {l.options.map((o, j) => (
                      <label className={value === String(j) ? 'checked' : ''} key={o}>
                        <input
                          type="radio"
                          name="answer"
                          value={j}
                          checked={value === String(j)}
                          onChange={(e) => {
                            setValue(e.target.value);
                            setFeedback('');
                          }}
                        />
                        {o}
                      </label>
                    ))}
                  </fieldset>
                ) : (
                  <input
                    className="answer-input"
                    aria-label={l.question}
                    type={l.input === 'quantity' ? 'number' : 'text'}
                    min={l.input === 'quantity' ? 0 : undefined}
                    placeholder={l.placeholder}
                    value={value}
                    onChange={(e) => {
                      setValue(e.target.value);
                      setFeedback('');
                    }}
                  />
                )}
                {feedback === 'bad' && (
                  <div className="feedback wrong" role="alert">
                    <CircleAlert size={18} />
                    <span>Пока не так. {l.hint}</span>
                  </div>
                )}
                {hint && feedback !== 'bad' && (
                  <p className="notice" role="status">
                    {l.hint}
                  </p>
                )}
                <div className="exercise-actions">
                  <button className="button dark" type="submit" disabled={!value.trim()}>
                    Проверить <ArrowRight size={15} />
                  </button>
                  <button
                    type="button"
                    className="text-btn"
                    onClick={() => setHint(!hint)}
                    aria-expanded={hint}
                  >
                    <Lightbulb size={15} />
                    {hint ? 'Скрыть подсказку' : 'Подсказка'}
                  </button>
                </div>
              </>
            )}
            {good && (
              <div className="exercise-actions">
                <a
                  className="button dark"
                  href={idx + 1 === lessons.length ? '#/guide' : '#/guide/' + (idx + 2)}
                >
                  {idx + 1 === lessons.length ? 'К результату' : 'Следующий шаг'}
                  <ArrowRight size={15} />
                </a>
                <button
                  className="text-btn"
                  type="button"
                  onClick={() => {
                    setFeedback('');
                    setValue('');
                  }}
                >
                  Повторить проверку
                </button>
              </div>
            )}
          </form>
          <Related paths={[l.doc, l.code]} />
        </div>
      </div>
    </>
  );
}
function GuideTabs({ reference = false }) {
  return (
    <nav className="guide-tabs" aria-label="Вид руководства">
      <a
        className={!reference ? 'on' : ''}
        href="#/guide"
        aria-current={!reference ? 'page' : undefined}
      >
        <Route size={16} />
        Учебный маршрут
      </a>
      <a
        className={reference ? 'on' : ''}
        href="#/guide/tasks"
        aria-current={reference ? 'page' : undefined}
      >
        <BookOpen size={16} />
        Рабочие операции
      </a>
    </nav>
  );
}
function TaskReference({ initial }) {
  const { byPath } = useAtlas();
  const [open, setOpen] = useState(initial);
  return (
    <>
      <PageIntro
        over="Модуль 03 / Справочник пользователя"
        title="Рабочие операции"
        description="Выберите задачу: где её выполнить в настольной программе, что проверить и какой результат ожидать."
      />
      <GuideTabs reference />
      <div className="white task-list">
        {tasks.map((t, i) => (
          <section key={t.id}>
            <h2>
              <button
                aria-expanded={open === t.id}
                aria-controls={'task-' + t.id}
                onClick={() => setOpen(open === t.id ? '' : t.id)}
              >
                <span className="lesson-num">{two(i + 1)}</span>
                <span>
                  <small>{t.summary}</small>
                  {t.title}
                </span>
                <ChevronDown size={17} />
              </button>
            </h2>
            <div id={'task-' + t.id} hidden={open !== t.id}>
              <ol>
                {t.directions.map((s) => (
                  <li key={s}>{s}</li>
                ))}
              </ol>
              <p className="notice">
                <b>Результат:</b> {t.expected}
              </p>
              <div className="task-links">
                {t.refs.map((path) => (
                  <a key={path} href={itemLink(byPath.get(path))}>
                    {byPath.get(path).title} <ArrowRight size={13} />
                  </a>
                ))}
              </div>
            </div>
          </section>
        ))}
      </div>
    </>
  );
}
export default function Guide({ id }) {
  const { reader } = useAtlas();
  const n = lessons.length,
    done = reader.progress,
    complete = done === n;
  if (id === 'tasks' || tasks.some((t) => id === 'tasks/' + t.id))
    return <TaskReference key={id} initial={id.split('/')[1] || ''} />;
  if (id && (!/^\d+$/.test(id) || Number(id) < 1 || Number(id) > n))
    return (
      <Empty title="Такого шага нет">
        <a href="#/guide">Открыть маршрут</a>
      </Empty>
    );
  if (id) return <Lesson key={id} idx={Number(id) - 1} />;
  return (
    <>
      <PageIntro
        over="Модуль 03 / Интерактивное руководство"
        title="Путь сотрудника"
        description="Один гарантийный ремонт от приёмки до отчёта. Разберите действия в Desktop и проверьте себя на каждом шаге."
      />
      <GuideTabs />
      <div className="training-cover">
        <div className="training-mark">
          {complete ? <BadgeCheck size={38} /> : <Route size={38} />}
        </div>
        <div>
          <span className="eyebrow">{complete ? 'МАРШРУТ ЗАВЕРШЁН' : 'УЧЕБНЫЙ МАРШРУТ'}</span>
          <h2>{complete ? 'Все семь шагов пройдены' : 'Гарантийный ремонт RB-41014'}</h2>
          <p>
            {complete
              ? 'Теперь повторите этот сценарий в настольной программе по чек-листу приёмки.'
              : 'Без настоящих заказов и персональных данных. Прогресс сохраняется на этом устройстве.'}
          </p>
          <div className="training-meter">
            <ProgressBar done={done} total={n} />
            <b>
              {done}/{n}
            </b>
          </div>
          <div className="exercise-actions">
            <a
              className="button dark"
              href={complete ? '#/docs/docs/acceptance.md' : '#/guide/' + (done + 1)}
            >
              {complete
                ? 'Открыть чек-лист'
                : done
                  ? 'Продолжить практикум'
                  : 'Начать с первого шага'}
              <ArrowRight size={15} />
            </a>
            {done > 0 && <ResetGuide />}
          </div>
        </div>
      </div>
      <div className="section-heading">
        <div className="heading-pair">
          <span className="section-index">07 /</span>
          <h2>Шаги руководства</h2>
        </div>
      </div>
      <div className="white lesson-directory">
        {lessons.map((l, i) => (
          <a href={'#/guide/' + (i + 1)} key={l.title}>
            <span className={'lesson-num ' + (i < done ? 'done' : '')}>
              {i < done ? <Check size={18} /> : two(i + 1)}
            </span>
            <div>
              <strong>{l.title}</strong>
              <p>{l.summary}</p>
            </div>
            <ChevronRight size={16} />
          </a>
        ))}
      </div>
    </>
  );
}
