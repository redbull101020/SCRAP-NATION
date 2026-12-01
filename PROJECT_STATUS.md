# SCRAP NATION — Project status

Последняя актуализация: 2026-12-01. Оперативный срез состояния, не журнал истории.

| Параметр | Состояние |
| --- | --- |
| Стадия | P0 — Technical Foundation |
| Концепция | Pre-GDD v0.2, базовые спецификации готовы |
| Unity | Universal 2D, редактор [6000.6.11f1](ProjectSettings/ProjectVersion.txt), ревизия `34837772f4f8` |
| Проект в main | [Assets](Assets/), [Packages](Packages/) и [ProjectSettings](ProjectSettings/) хранятся вместе с документацией. Версии зависимостей зафиксированы в [packages-lock.json](Packages/packages-lock.json). |
| Backend симуляции | Не выбран; решение после P0 ECS-spike |
| Арт-направление | Закреплены [гибридная анимация](Docs/Architecture/Decisions/0002-hybrid-humanoid-animation.md) и [пайплайн героя](Docs/Development/CharacterAnimationPipeline.md). В исправленной V03 один совместимый rig обслуживает два комплекта и пять действий, включая [подъём и перенос фонаря](Docs/Development/Benchmarks/003-cargo-actions.md). Позы подхвата и шага пересняты для просмотра при [64, 96 и 160 px](Docs/Development/Benchmarks/HumanoidPolish/poses.jpg). Добавлен [стенд с тремя независимыми персонажами в окружении](Docs/Development/Benchmarks/005-ensemble-in-environment.md). Художественный статус — Candidate. |
| Импорт и компиляция | Unity 6000.6.11f1 дважды собрала текущую V03 в диагностической копии. Подтверждены 16 исторических Transform и все пути клипов Idle/Walk/Work. |
| Play Mode и автоматические тесты | Полный прогон — 13/13 EditMode и 11/11 PlayMode, включая два входа с отключённым Domain Reload. В обоих комплектах и направлениях горизонтальный зазор между запястьями при подхвате составил 67,28–69,84 авторского px. Проверены хват, опора, переход PickUp → Carry, пересечение маршрутов, смена экипировки и повтор. [Результаты и ограничения стенда](Docs/Development/Benchmarks/005-ensemble-in-environment.md). |
| Играбельный билд / плейтесты | Не подтверждены |

## Текущая цель

Проверить на минимальном цикле P0, что сборщик может взять ресурс из конечной кучи и доставить его в ломбард без потерь и двойного начисления.

## Следующий шаг

Начать с героя и камеры на плоской сцене, инициализации игровой сессии и фиксированного тика. Затем подключить кучу, сборщика и ломбард и покрыть передачу последней единицы ресурса EditMode-тестом.

Параллельный арт-шаг — утвердить лицо и оценить колено, рукав и читаемость рабочего действия на высоте 64 px. [До и после](Docs/Development/Benchmarks/HumanoidAssemblyV03Revision/revision.png) · [Игровой масштаб](Docs/Development/Benchmarks/HumanoidAssemblyV03Revision/readability.png).

## Блокеры и открытые решения

- В Git сохранены Force Text, Visible Meta Files и метаданные ассетов. В открытом редакторе после перезагрузки сборок снова активируется Unity Version Control. Все 18 файлов `.meta` проверены, их GUID уникальны.
- Выбор backend и результаты измерений пока отсутствуют; см. [ECS](Docs/Architecture/ECS.md).

## Источники

[README](README.md) · [AGENTS](AGENTS.md) · [План MVP](Docs/GameDesign/MVP.md) · [Правила документации](Docs/DocumentationPolicy.md) · [GitHub Issues](https://github.com/redbull101020/SCRAP-NATION/issues)

Обновлять только при изменении стадии, цели, блокеров, принятого решения или фактического статуса проверок. Историю, список задач и результаты экспериментов хранить в их собственных источниках.
