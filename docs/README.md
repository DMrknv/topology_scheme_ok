# Документация практики · вариант 4

[Руководство рабочего выпуска (PDF)](RemBuro-Desktop.pdf) описывает MySQL, серверную проверку двух ролей и настольные экраны. Для развёртывания начните с [инструкции хостинга](../database/README.md), затем выполните [приёмку](acceptance.md). Иллюстративные значения в макетах не загружаются в БД. Mobile — только эскизы.

| Материал | Редактируемый источник | Экспорт |
|---|---|---|
| Назначение, требования, правила ремонта | [requirements.md](requirements.md) | Общий PDF |
| Архитектура, словарь сущностей, ограничения | [architecture.md](architecture.md) | Общий PDF |
| Карта критериев и проверка | [criteria.md](criteria.md), [acceptance.md](acceptance.md) | Общий PDF |
| UML Use Case, 18 вариантов использования | [use-case.puml](diagrams/use-case.puml) | [PNG](diagrams/use-case.png) |
| UML Activity со сквозным процессом | [activity.puml](diagrams/activity.puml) | [PNG](diagrams/activity.png) |
| IDEF0, контекст и декомпозиция на пять функций | [IDEF0.drawio](diagrams/IDEF0.drawio) | [PDF, 2 листа](diagrams/IDEF0.pdf) |
| Рабочая ER, 20 таблиц, нотация «воронья лапка» | [er.puml](diagrams/er.puml) | [PNG](diagrams/er.png) |
| 12 экранов Desktop | [Desktop.drawio](mockups/Desktop.drawio) | [PDF макетов](mockups/Desktop.pdf) |
| Приложение к § 8: 5 эскизов будущего Mobile | [Mobile-design.drawio](mockups/Mobile-design.drawio) | [PDF эскизов](mockups/Mobile-design.pdf) |

## Как редактировать и пересобрать документы

`.drawio` — обычный многостраничный XML diagrams.net: открыть через «Файл → Открыть». Макеты нарисованы как схемы, независимо от WPF. Если редактируете их в draw.io, экспортируйте соответствующий PDF из редактора. Для согласованной генерации из кода используются файлы `tools/docs/idef.py`, `wireframes.py` и `mobile_design.py`: генератор заново записывает и `.drawio`, и PDF.

UML/ER редактируются в PlantUML. Для пересборки PNG нужны Java, PlantUML и Graphviz (`dot` в PATH). Для сборки книги — Python 3.11+, зависимости из `tools/docs/requirements.txt` и шрифты DejaVu Sans. В Linux по умолчанию берётся `/usr/share/fonts/truetype/dejavu`. На другой ОС задайте переменную `REMBURO_FONTS` с путём к каталогу `DejaVuSans.ttf` и `DejaVuSans-Bold.ttf`.

Из корня решения:

```text
java -jar plantuml.jar -charset UTF-8 -tpng docs/diagrams/*.puml
python -m pip install -r tools/docs/requirements.txt
python tools/docs/make.py
```

Эти инструменты нужны только авторам документов, не оператору мастерской. Для обновления ZIP исходников и контрольных сумм после сборки EXE и документов: `python tools/package.py`.
