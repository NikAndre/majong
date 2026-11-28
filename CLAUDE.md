# Tile Match — Unity, Android, RuStore

Triple tile match для RuStore. Релиз с паком «Новый год» 22.12.2026, дальше новый пак каждые 4–6 недель. Выигрываем качеством, а не механикой.

- Роадмап (рабочая копия): [docs/roadmap.md](docs/roadmap.md). Исходники живут в Claude: документ «Роадмап: Tile Match игра» и таблица «Агенты проекта Tile Match» (статусы агентов и чек-лист организации). `roadmap_tile_match.docx` и `agents_tile_match.xlsx` — их выгрузки от 28.11, могут отставать.
- Открытые вопросы: [docs/open-questions.md](docs/open-questions.md).
- План недели: `docs/plan/ГГГГ-Wнн.md` (пишет producer).

## Планка качества

1. Фича выходит, только если она **не хуже эталона** из таблицы в роадмапе (Tile Explorer, Zen Match, Tile Master 3D, Tap Tile). Не дотягиваем — переносим, а не выпускаем сырой.
2. **Режем объём, а не качество.** Всё из «После запуска» переносимо.
3. Контрольные точки: **15 дек** — билд стабилен? (нет → пак «Зима», релиз 12 янв); **29 дек** — D1 ≥ 35%? (нет → чиним первые 20 уровней и ощущение тапа до новых паков). Критерий «стабилен» — вердикт qa-reviewer.

## Технические бюджеты (жёсткие)

| Параметр | Бюджет |
|---|---|
| Движок | Unity 6 LTS, URP 2D, IL2CPP, ARM64 |
| Устройства | Android 7.1 (API 25)+ — минимум Unity 6.3 (в роадмапе было 7.0/API 24), тест на 2 ГБ ОЗУ (телефон за 10–12 тыс. ₽) |
| FPS | 60 на среднем, ≥ 45 на слабом |
| Тап | визуальная реакция ≤ 50 мс, полёт в лоток 0,2–0,3 с |
| Холодный старт | ≤ 5 с до игры |
| Размер | APK/AAB ≤ 80 МБ; пак ≤ 15 МБ (Addressables, докачка) |
| Офлайн | уровни скачанных паков играются без сети |
| Экраны | 16:9 – 21:9 с сафе-зонами, планшеты 4:3 без растягивания |
| Реклама | никогда внутри уровня; interstitial только после уровня, с 15-го, не чаще раза в 3 мин; без баннеров над полем |

Изменение, которое ломает бюджет, не мерджится. То, что меряется только на устройстве (FPS, тап, холодный старт), без замера считается «не проверено», а не «ок».

## Структура

```
CLAUDE.md
docs/
  roadmap.md, open-questions.md
  specs/            спецификации-границы между агентами (level-schema.md, pack-manifest.md)
  plan/             планы недель (producer)
  liveops/          календарь паков и событий (release-liveops)
reports/
  qa/               отчёты и вердикты qa-reviewer
  levels/           таблица уровней: % побед бота, сложность (level-designer)
store/              тексты, скриншоты, видео для страницы RuStore
.claude/skills/     скиллы агентов (порядок работы, шаблоны): handoff-summary, unity-cli, qa-report, weekly-plan, level-authoring, pack-production, sdk-integration, store-copy, mark-done
game/               Unity-проект (создаётся через Unity Hub, шаблон URP 2D)
  Assets/Scripts/Core/          правила игры на чистом C#, без UnityEngine
  Assets/Scripts/Game/          MonoBehaviour, вью, UI, обучение
  Assets/Scripts/Integrations/  реклама, платежи, аналитика, удалённый конфиг
  Assets/LevelTools/            генератор, редактор, бот-солвер (Editor)
  Assets/Levels/                JSON уровней по docs/specs/level-schema.md
  Assets/Packs/<PackId>/        контент пака (NewYear, Sweets, Cats, Cyberpunk, Anime)
  Assets/Tests/                 EditMode / PlayMode тесты
.claude/agents/     агенты команды
.claude/hooks/      path-guard.mjs — ограничение доступа агентов
```

Папка пака (движок не знает содержимого пака, только читает манифест):

```
game/Assets/Packs/NewYear/
  pack.json      манифест по docs/specs/pack-manifest.md: id, название, палитра, цвет лотка, иконки, фон, музыка
  Icons/         24 PNG 512×512 (импорт: max size 256, ASTC 6×6, в атлас)
  Illustration/  картинка под плитками (механика «Картинка под плитками»)
  Background/    фон 1080×2400, частицы
  Audio/
  Source~/       Unity не импортирует папки с «~»: промпты, мудборд, сырые генерации, отчёт читаемости
```

## Unity

- Проект в `game/`, создан из шаблона «Universal 2D» (URP + 2D Renderer). Редактор — **Unity 6.3 LTS, 6000.3.29f1**, `E:/unityInstals/6000.3.29f1/Editor/Unity.exe`. Unity 6.5 (6000.5), который тоже стоит, — не LTS, для проекта не использовать.
- Ничего не трогать в `game/Library`, `Temp`, `Logs`, `UserSettings` и сгенерированных `.csproj`/`.sln`.
- Сериализация: Force Text, Visible Meta Files. Каждый ассет коммитится вместе с `.meta`.
- Тесты из командной строки (редактор с этим проектом должен быть закрыт):
  ```
  "E:/unityInstals/6000.3.29f1/Editor/Unity.exe" -batchmode -projectPath game -runTests -testPlatform EditMode -testResults E:/projects/majong/reports/qa/editmode.xml -logFile E:/projects/majong/reports/qa/unity-editmode.log
  ```

## Стиль кода (C#)

- **Правила игры — чистый C# в `Scripts/Core`** (отдельный asmdef без UnityEngine): лоток, слои, сгорание тройки, бустеры, второй шанс, механики. Их используют игра, бот-солвер и тесты — правила не дублируются.
- Механики (раздел «Механики» роадмапа) — расширяемые модификаторы плитки и типы цели, а не `if` по всему коду: к релизу 3 механики, дальше новая каждые 15–20 уровней.
- MonoBehaviour только показывают состояние и передают ввод. Логика уровня в `Update` не живёт.
- Внешние сервисы — через интерфейсы в Core (`IAds`, `IAnalytics`, `IPurchases`, `IRemoteConfig`, `ISaveStorage`). Реализации — в `Integrations`, фейки для редактора — рядом с интерфейсами. Никаких синглтонов SDK в игровом коде.
- Контент — это данные: никаких `if (pack == "NewYear")`. Уровни и паки грузятся по схемам из `docs/specs/`.
- Горячие пути (тап, `Update`, анимации): ноль аллокаций, без LINQ, без `Find*`/`GetComponent` каждый кадр — кешировать.
- Имена: `PascalCase` для типов, методов и свойств; `_camelCase` для приватных полей; `[SerializeField] private` вместо публичных полей. Идентификаторы на английском, комментарии и документация на русском.
- Новая логика в Core — с EditMode-тестом.
- API Unity 6 и SDK сверять с официальной документацией, а не по памяти.

## Арт

- Инструменты: **Midjourney** (тариф Basic — генерации публичные, только поиск стиля) и **Stable Diffusion в локальном ComfyUI** (`D:\AI\ComfyUI_windows_portable`, API `http://127.0.0.1:8188`). У Midjourney нет API — генерацию запускает владелец по промптам art-director. В ComfyUI art-director генерирует сам через `curl`, пока ComfyUI запущен. Как делить работу между MJ и SD, решаем на паке «Новый год» (вопрос 6b).
- Стандарт плитки, иконки, фона, пайплайн и базовый промпт — в роадмапе, раздел «Стандарт арта плиток». Главный тест — иконку узнают за 0,5 с на самом плотном уровне, в том числе в ч/б.
- Без текста, логотипов, чужих персонажей и брендов. В «Киберпанке» без оружия и без узнаваемого Cyberpunk 2077. В «Аниме» только свои персонажи, без откровенных образов и оружия.

## Команда агентов

| Агент | Модель | Пишет в | Подключается |
|---|---|---|---|
| producer | opus | `docs/` | сейчас |
| gameplay-engineer | opus | `game/` (кроме Levels, LevelTools, Packs, Integrations), `docs/specs/` | сейчас |
| level-designer | opus | `game/Assets/Levels/`, `game/Assets/LevelTools/`, `reports/levels/`, `docs/specs/` | с прототипа |
| art-director | sonnet | `game/Assets/Packs/`, `docs/specs/pack-manifest.md`; C# не читает | с 8 дек |
| qa-reviewer | opus | `reports/qa/` | с первого коммита |
| release-liveops | opus (тексты стора и ответы на отзывы — вызывать с `model: haiku`) | `Scripts/Integrations/`, `Plugins/`, `Packages/`, `ProjectSettings/`, `store/`, `docs/liveops/` | с 16 дек |

Как работаем:

1. producer раз в неделю берёт роадмап, отчёты QA и уровней и пишет план недели с задачами по агентам.
2. **Первым делом фиксируем JSON-схему уровня** (`docs/specs/level-schema.md`) — это граница между gameplay-engineer и level-designer, после неё они работают параллельно. Вторая граница — манифест пака (`docs/specs/pack-manifest.md`) между gameplay-engineer и art-director.
3. art-director отдаёт пак отдельной папкой с манифестом; движок не знает содержимого пака.
3a. Новая механика выходит, только когда её понимает бот-солвер; у неё есть обучающий уровень и 2–3 лёгких уровня до первого сложного.
4. Любой результат gameplay-engineer, level-designer и art-director перед коммитом проходит qa-reviewer. Его вердикт — критерий для контрольных точек.
5. release-liveops подключается за неделю до релиза, после релиза становится основным: новый пак каждые 4–6 недель.
6. Не заводить отдельных агентов на звук, UI, обучение и аналитику: UI и обучение у gameplay-engineer, аналитика у release-liveops. Новый агент — только когда у задачи появляется свой постоянный поток.

**Всегда отмечать сделанное** (правило владельца): в конце каждой задачи основная сессия, не спрашивая, отмечает готовое:
- таблица «Агенты проекта Tile Match» в Claude — «Статус» агента (Не создан / Создан / В работе) и чекбоксы «Готово» на листе «Организация»;
- чекбоксы MVP в `docs/roadmap.md` и в документе «Роадмап: Tile Match игра» в Claude — когда пункт реально готов и прошёл qa-reviewer.

Отмечается только сделанное до конца; в ответе перечислить, что отмечено. Локальные xlsx/docx — устаревшие выгрузки, их не править. Агенты к таблицам в Claude доступа не имеют — отмечает основная сессия по их результатам.

Доступ к файлам ограничивает хук `.claude/hooks/path-guard.mjs` (по `agent_type`). Bash хуком не ограничен для gameplay-engineer, level-designer, qa-reviewer и release-liveops — они соблюдают свои папки по правилам. У art-director Bash ограничен хуком: только одиночный `curl` к ComfyUI (127.0.0.1:8188), файлы — только в `game/Assets/Packs/`. Основная сессия не ограничена.

## Git

- Ветка `main`, бинарники (PNG, аудио, шрифты, docx/xlsx) через Git LFS.
- Коммиты и пуш — только по просьбе владельца. Ключи подписи (`*.keystore`, `*.jks`), APK/AAB и секреты в репозиторий не попадают.
