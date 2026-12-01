# SCRAP NATION — Project status

Последняя актуализация: 2026-12-02. Оперативный срез состояния, не журнал истории.

| Параметр | Состояние |
| --- | --- |
| Стадия | Prototype A «Живая свалка» технически готов к внешнему плейтесту. |
| Концепция | Pre-GDD v0.2, базовые спецификации готовы |
| Unity | Universal 2D, редактор [6000.6.11f1](ProjectSettings/ProjectVersion.txt), ревизия `34837772f4f8` |
| Проект в main | [Assets](Assets/), [Packages](Packages/) и [ProjectSettings](ProjectSettings/) хранятся вместе с документацией. Версии зависимостей зафиксированы в [packages-lock.json](Packages/packages-lock.json). |
| Backend симуляции | Для Prototype A утверждён Pure C#. Сцена P0 уже использует этот backend. [ADR-0003, Accepted](Docs/Architecture/Decisions/0003-p0-simulation-backend.md). |
| Арт-направление | Закреплены [гибридная анимация](Docs/Architecture/Decisions/0002-hybrid-humanoid-animation.md) и [пайплайн героя](Docs/Development/CharacterAnimationPipeline.md). В исправленной V03 один совместимый rig обслуживает два комплекта и пять действий, включая [подъём и перенос фонаря](Docs/Development/Benchmarks/003-cargo-actions.md). Позы подхвата и шага пересняты для просмотра при [64, 96 и 160 px](Docs/Development/Benchmarks/HumanoidPolish/poses.jpg). Добавлен [стенд с тремя независимыми персонажами в окружении](Docs/Development/Benchmarks/005-ensemble-in-environment.md). Художественный статус — Candidate. |
| Импорт и компиляция | Unity 6000.6.11f1 собрала и запустила Windows x64 Development Player для Prototype A. [Сцена и управление](README.md#запуск-живой-свалки). |
| Автоматические проверки | 23/23 EditMode и 16/16 PlayMode. Обе профессии, ввод и влияние приоритета, сохранение материала, восстановление экипировки на паузе, перезапуск, два входа без Domain Reload и регрессия P0/V03. [Сводка](Docs/Development/Benchmarks/LivingJunkyard/qa.json). |
| Играбельный билд / плейтесты | В Windows Player обе улучшенные профессии сдали новый груз, третье развитие произошло на 4:28,5. Отдельно пройдены исчерпание и перезапуск. [Кадры, журнал и ограничения](Docs/Development/Benchmarks/007-living-junkyard.md). Результатов с участниками пока нет. |

## Текущая цель

Проверить H1 и H2 на короткой сессии: замечает ли игрок развитие знакомого жителя, пытается ли повторить его и связывает ли результат со своим выбором площадки или приоритета.

## Следующий шаг

Передать Windows-сборку внешним участникам. Записать самостоятельные действия, объяснения игроков и события их сессий по критериям [MVP](Docs/GameDesign/MVP.md).

Параллельный арт-шаг — утвердить лицо и оценить колено, рукав и читаемость рабочего действия на высоте 64 px. [До и после](Docs/Development/Benchmarks/HumanoidAssemblyV03Revision/revision.png) · [Игровой масштаб](Docs/Development/Benchmarks/HumanoidAssemblyV03Revision/readability.png).

## Блокеры и открытые решения

- В Git сохранены Force Text, Visible Meta Files и метаданные ассетов. В открытом редакторе после перезагрузки сборок снова активируется Unity Version Control. Все 18 файлов `.meta` проверены, их GUID уникальны.

## Источники

[README](README.md) · [AGENTS](AGENTS.md) · [План MVP](Docs/GameDesign/MVP.md) · [Правила документации](Docs/DocumentationPolicy.md) · [GitHub Issues](https://github.com/redbull101020/SCRAP-NATION/issues)

Обновлять только при изменении стадии, цели, блокеров, принятого решения или фактического статуса проверок. Историю, список задач и результаты экспериментов хранить в их собственных источниках.
