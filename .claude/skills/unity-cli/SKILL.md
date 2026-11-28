---
name: unity-cli
description: "Запуск Unity из командной строки: EditMode/PlayMode-тесты, -executeMethod (солвер, валидатор, импорт пака), чтение результатов и логов. Использовать gameplay-engineer, level-designer и qa-reviewer, когда нужно прогнать что-то в Unity без открытого редактора."
---

# Unity из командной строки

Проект — `game/`. Путь к редактору — в `CLAUDE.md`, раздел «Unity» (бери оттуда, версия может смениться). Ниже `$UNITY` — этот путь.

## Перед запуском
1. Проверь, что редактор с этим проектом закрыт: если есть `game/Temp/UnityLockfile` и он занят — batchmode упадёт. Не убивай процесс Unity: попроси владельца закрыть редактор или прогнать сам.
2. Первый запуск после клонирования долгий (импорт Library) — ставь таймаут 10 минут и запускай в фоне.

## Тесты
```
"$UNITY" -batchmode -projectPath game -runTests -testPlatform EditMode \
  -testResults E:/projects/majong/reports/qa/editmode.xml -logFile E:/projects/majong/reports/qa/unity-editmode.log
```
- Пути в `-testResults` и `-logFile` — только абсолютные: Unity считает `-testResults` от папки проекта, а `-logFile` — от текущей папки, относительные пути уводят файлы мимо `reports/`.
- Не добавляй `-quit` вместе с `-runTests` — Unity сам выйдет после тестов.
- `-testPlatform PlayMode` — для PlayMode. Фильтр: `-testFilter "Namespace.Class"`.
- Код выхода: 0 — все прошли, 2 — есть упавшие, иначе — ошибка запуска (смотри лог).
- Результат — NUnit XML: атрибуты `total`, `passed`, `failed` у корневого `test-run`; упавшие — `test-case` с `result="Failed"` и `<message>`.

## Свой код из командной строки
```
"$UNITY" -batchmode -quit -projectPath game -executeMethod TileMatch.LevelTools.SolverCli.Run \
  -logFile E:/projects/majong/reports/levels/solver.log -- <свои аргументы>
```
- Метод — `public static void` в Editor-сборке. Аргументы после `--` читай через `System.Environment.GetCommandLineArgs()`.
- Ошибку сообщай через `EditorApplication.Exit(1)`, иначе batchmode вернёт 0.

## Логи
- Ошибки компиляции: ищи в логе `error CS`. Пока они есть, тесты и методы не запускаются.
- Логи и XML кладутся в `reports/qa/` (тесты) или `reports/levels/` (солвер). Это рабочие файлы: в отчёт выписывай итоговые числа, а не весь лог.

## Нельзя
- Трогать `game/Library`, `Temp`, `Logs`, `UserSettings`.
- Ставить пакеты (Package Manager, npm) без разрешения владельца.
