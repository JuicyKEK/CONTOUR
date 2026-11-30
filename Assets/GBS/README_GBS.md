# GBS — Graphical Branching System (v4.1)

Визуальный граф сюжета для Unity: основной сюжет, его этапы, побочные микро-сюжеты и сюжетные
нападения монстров собираются графами в окне `UnityDev → GBS → Open Graph`.

Отдельный модуль: папку `GBS` можно перенести в другой проект через `.unitypackage`
(`UnityDev → GBS → Export Package...`). Модуль не ссылается на код игры.

Подробные руководства:
- `Documentation/GBS_MANUAL_RU.md` — полная инструкция на русском (ноды, шаги, ключи, рецепты)
- `Documentation/GBS_MANUAL_EN.md` — the same manual in English

## Коротко

- **Ноды:** Start, Story, End, Condition, Boolean Operation, Graph Completed.
- **Действия и условия** — встроенные шаги прямо в нодах (`GBSAction` / `GBSCondition`,
  `[SerializeReference]`), без SO-ассета на каждый. Свой шаг — `[Serializable]` класс-наследник,
  сам появляется в меню ноды (путь — атрибут `GBSMenu`).
- **Состояние сюжета** — сигналы и флаги по ключам (`StoryState`), сохраняется вместе с прогрессом.
  Ключи выбираются из каталога `StoryKeyCatalogSO` (поле с `[StoryKey]` — выпадающий список и
  проверка опечаток).
- **Связь со сценой:** мир → сюжет — `StorySignalEmitter`, `StoryTriggerZone`, `IStoryState` в коде;
  сюжет → мир — `StorySceneReactions` (ключ → UnityEvent).
- **Исходы графов:** у End-нод есть ключ исхода; `Graph Completed` ветвит по исходу (flow и bool на каждый исход),
  условие `Story State/Graph Outcome Is` проверяет исход любого графа — в том числе пройденного давно или на другой сцене.
- **Сцена:** `GBSStarter` (графы, общий прогресс и исходы, отдаёт `IStoryState`, `IGBSGraphProgressProvider`,
  `IGBSGraphProgressRecorder`, `IGBSProgressSave`).

## Структура

```
Runtime/   (сборка GBS)          — модель графа, шаги, исполнение, состояние сюжета, ключи, сейвы, интерфейсы сервисов
External/  (сборка GBS.External) — GBSStarter и JuicyDI-компоненты сцены: реакции, эмиттер, триггер-зона, подсказка, камеры, катсцены, затемнение
Editor/    (сборка GBS.Editor)   — окно графа, ноды, выбор ключей, экспорт пакета
Documentation/                   — руководства
```

Данные проекта (графы, каталоги ключей) лежат вне модуля; новые по умолчанию создаются в `Assets/GBSData`.

## Зависимости

Ставятся в проект до импорта пакета:

| Что | Зачем | Как получить |
|-----|-------|--------------|
| JuicyDI (`Assets/JuicyDI`, сборка `JuicyDI`) | `[JDIMonoController]`, `[Inject]`, `ISequence` у компонентов сцены | Перенести папку `JuicyDI` из проекта-источника |
| UniTask (сборка `UniTask`) | асинхронные шаги | UPM: `https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask` или .unitypackage с GitHub |
| TextMeshPro (`Unity.TextMeshPro`) | `StoryHintView` | `com.unity.ugui` 2.x (в Unity 6 входит в пакет) |

Встроенные модули Unity: UI Toolkit и GraphView (редактор), Director (катсцены).

## Подключение в проекте

1. Импортировать пакет, поставить на сцену объект с `GBSStarter` и положить графы в его список `Graphs`.
2. Сохранения: `GBSStarter` отдаёт `IGBSProgressSave` (`SaveProgress`, `DeleteSave`, `HasSave`) —
   подключите его к своей системе сохранений (в CONTOUR это `GBSSaveParticipant` → `GameSaveController`).
3. Свои шаги проекта (управление игроком, сохранение игры, ввод, NPC...) — классы-наследники `GBSAction` /
   `GBSCondition` в коде проекта: модуль находит их сам.
