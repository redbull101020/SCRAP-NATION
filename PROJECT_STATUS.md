# SCRAP NATION — Project status

Последняя актуализация: 2026-12-01. Оперативный срез состояния, не журнал истории.

| Параметр | Состояние |
| --- | --- |
| Стадия | P0 — Technical Foundation |
| Концепция | Pre-GDD v0.2, базовые спецификации готовы |
| Unity | Universal 2D, редактор [6000.6.11f1](ProjectSettings/ProjectVersion.txt), ревизия `34837772f4f8` |
| Проект в main | [Assets](Assets/), [Packages](Packages/) и [ProjectSettings](ProjectSettings/) хранятся вместе с документацией. Версии зависимостей зафиксированы в [packages-lock.json](Packages/packages-lock.json). |
| Backend симуляции | Для Prototype A утверждён Pure C#. Сцена P0 уже использует этот backend. [ADR-0003, Accepted](Docs/Architecture/Decisions/0003-p0-simulation-backend.md). |
| Арт-направление | Закреплены [гибридная анимация](Docs/Architecture/Decisions/0002-hybrid-humanoid-animation.md) и [пайплайн героя](Docs/Development/CharacterAnimationPipeline.md). В исправленной V03 один совместимый rig обслуживает два комплекта и пять действий, включая [подъём и перенос фонаря](Docs/Development/Benchmarks/003-cargo-actions.md). Позы подхвата и шага пересняты для просмотра при [64, 96 и 160 px](Docs/Development/Benchmarks/HumanoidPolish/poses.jpg). Добавлен [стенд с тремя независимыми персонажами в окружении](Docs/Development/Benchmarks/005-ensemble-in-environment.md). Художественный статус — Candidate. |
| Импорт и компиляция | Unity 6000.6.11f1 скомпилировала P0 и собрала Windows x64 Development Player. Игровая сцена использует один C# backend. |
| Автоматические проверки | 17/17 EditMode и 15/15 PlayMode. Новый тест на сцене P0 подтвердил восстановление позиции, позы и груза сборщика при повторном включении на паузе, сохранение фаз активных персонажей и привязку к новой сессии после перезапуска. В регрессию входят два входа с отключённым Domain Reload и проверки V03. [Исходный прогон P0](Docs/Development/Benchmarks/P0Salvage/qa.json). |
| Играбельный билд / плейтесты | Windows Player доставил 12/12 и перезапустил сессию. Доступны [видео с HUD](Docs/Development/Benchmarks/P0Salvage/delivery.mp4) и [отчёт](Docs/Development/Benchmarks/006-p0-salvage.md). Пользовательский плейтест остаётся открытым. |

## Текущая цель

Проверить с игроком, различимы ли подбор хлама, прибытие и последняя сдача у двух автономных сборщиков. Правила учёта и технический проход проверены на конечной куче.

## Следующий шаг

Провести пользовательский плейтест доставки, затем добавить видимое улучшение в Prototype A.

Параллельный арт-шаг — утвердить лицо и оценить колено, рукав и читаемость рабочего действия на высоте 64 px. [До и после](Docs/Development/Benchmarks/HumanoidAssemblyV03Revision/revision.png) · [Игровой масштаб](Docs/Development/Benchmarks/HumanoidAssemblyV03Revision/readability.png).

## Блокеры и открытые решения

- В Git сохранены Force Text, Visible Meta Files и метаданные ассетов. В открытом редакторе после перезагрузки сборок снова активируется Unity Version Control. Все 18 файлов `.meta` проверены, их GUID уникальны.

## Источники

[README](README.md) · [AGENTS](AGENTS.md) · [План MVP](Docs/GameDesign/MVP.md) · [Правила документации](Docs/DocumentationPolicy.md) · [GitHub Issues](https://github.com/redbull101020/SCRAP-NATION/issues)

Обновлять только при изменении стадии, цели, блокеров, принятого решения или фактического статуса проверок. Историю, список задач и результаты экспериментов хранить в их собственных источниках.
