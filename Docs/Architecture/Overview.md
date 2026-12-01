# Architecture — baseline v0.2

[AGENTS](../../AGENTS.md) · [ECS](ECS.md) · [Simulation](Simulation.md) · [CodingStandards](CodingStandards.md) · [Testing](Testing.md)

## Цели

Возможность запустить и проверить симуляцию без графики/сцены; постоянные NPC; один авторитетный владелец состояния; короткий путь к A. Не реализовывать полноценную layered/clean architecture, DI-фреймворк и шесть обязательных сборок до необходимости.

| Технология | Решение |
| --- | --- |
| Unity | 6.6; точная сборка из ProjectSettings/ProjectVersion.txt |
| Рендер | URP Universal 2D, ортографическая камера |
| Язык/платформа | C#, профиль выбранного Unity; PC/Windows |
| Ввод | Input System; действия, а не зашитые клавиши |
| Камера и анимация | Cinemachine по необходимости; модульная 2D-скелетная анимация, Unity 2D Animation — первый кандидат |
| AI | FSM и простые приоритеты |
| Данные | ScriptableObject authoring → runtime definitions; состояние отдельно |
| Simulation | В сцене P0 работает Pure C# reference на 20 Hz. Выбор для Prototype A предложен в [ADR-0003](Decisions/0003-p0-simulation-backend.md) |
| Представление | GameObjects, SpriteRenderer, Animator; отдельный эксперимент с instancing |

Не менять обязательные зависимости без согласования. Использовать установленный manifest и lock, а не предположения о версии пакета. Unity 6.7 LTS проверять в отдельной ветке после стабильного релиза: импорт, compile, тесты и тот же benchmark. Не строить MVP на экспериментальном CoreCLR или Physics Core 2D.

## Три стартовых модуля

```mermaid
flowchart TD
    P["Presentation / Bootstrap"] --> S["Simulation: state, clock, systems"]
    P --> C["Core: IDs, definitions, commands, read contracts"]
    S --> C
    S -. "snapshots / events" .-> P
```

Стрелки с полными линиями — ссылки сборок, пунктир — поток данных, не зависимость кода.

- **Core:** чистые C# ID, value types, определения, команды и минимальные read contracts. Без UnityEngine, Entity handles, сцен и UI.
- **Simulation:** авторитетное состояние, правила, очереди, системы, session/tick. Чистый C# для managed backend; при выборе Entities допустимы зависимости от DOTS в Simulation, но не GameObjects/Scene/UI. Не нужно делать все функции интерфейсами.
- **Presentation:** Unity input, player/camera, views, анимации, UI, authoring адаптеры и composition root. Инициализирует одну сессию, читает состояние, отправляет команды. Animator не наносит урон, UI не выдаёт хлам.

Persistence/Infrastructure, отдельный Editor и Bootstrap выделяются по реальной потребности; не обязаны быть самостоятельными сборками A. Порты хранения определяются на внутренней стороне при появлении сохранений; внешняя реализация не диктует правила. Не переносить игровую логику в «сервисы» ради схемы.

## Визуальные ассеты и art pipeline

Для совместимого героя принята гибридная анимация. Animator владеет локальными Transform костей и крепления переносимого предмета. При подхвате и переноске это крепление задаёт траекторию груза, а компонент внешности выбирает видимость предмета и рисунок ладони. После вычисления Animator компонент HumanoidV03 читает полный хеш состояния, фазу и прогресс перехода. Он хранит внешность экземпляра и за одно применение назначает спрайты и видимость всех слотов. Импорт и baker задают регистрацию и исходный порядок отрисовки. Компонент HumanoidV03 управляет перекрытием шарфа на экземпляре. В PickUp и Carry он помещает шарф за ближним рукавом, при выходе возвращает его к шее. Один SortingGroup и один визуальный корень отражают весь комплект с инструментом. Драйвер стенда отдельно перемещает корень при ходьбе. В Carry он использует изменение фазы Animator и длину цикла шага. Контракт профиля включает 16 исторических путей и локальные Transform в исходной позе. [ADR 0002](Decisions/0002-hybrid-humanoid-animation.md) · [Производство и проверки](../Development/CharacterAnimationPipeline.md).

Рабочее арт-направление и основной AI-инструментарий определены в [Concept.md](../GameDesign/Concept.md#визуальное-направление) и [Art Direction](../GameDesign/ArtDirection.md). Presentation остаётся независимым от выбранного backend симуляции.

- Составные персонажи: SpriteRenderer, SortingGroup и сменные спрайты/attachments. Unity 2D Animation, Sprite Library/Resolver и Animator — кандидаты для проверки на первом rig; версии и совместимость проверять по фактическим пакетам. Не считать наличие подходящей функции доказательством готовности сгенерированных спрайтов.
- Единый совместимый rig для группы гуманоидов: ракурс ¾, стабильные пропорции, pivot, точки крепления, раздельные ближние/дальние конечности, порядок слоёв и совместимые bone weights там, где нужна деформация. См. [ADR 0001](Decisions/0001-humanoid-visual-standard.md). Достаточно проверить один NPC, экипировку и Idle/Walk/Work. Смену профессии отображать из snapshot по тому же ID; не хранить HP, груз, профессию или фактическое наличие брони только в Animator/визуальном объекте.
- ChatGPT Images создаёт исходную графику; Codex автоматизирует воспроизводимую обработку (crop/alpha, slicing, масштаб, pivot, импорт, атласы и prefab через Unity Editor API), настройку и валидацию по мере необходимости. Не добавлять runtime-зависимость от внешней AI-службы. Исходники сохранять редактируемыми, если это допустимо лицензией; проверять происхождение и право публикации в открытом репозитории.
- Сырые исходники, эталоны и архивные концепты хранить вне Unity Assets/ в [ArtSource](../../ArtSource/README.md); только обработанные ресурсы и их .meta попадут в Assets. Не импортировать целые концепт-листы как готовый rig.
- Окружение: отдельные 2D-спрайты, тайлы и слои параллакса по потребности. Визуальное наполнение мусорных куч не является вторым источником запасов.
- MVP использует заглушки, если готовой графики нет. Не блокировать P0/Prototype A созданием полного набора анимаций, арт-пайплайна, пользовательских редакторов или 3D-генератора. Инструменты автоматизации добавлять после появления повторяющейся задачи.

## Предлагаемые пути

```text
Assets/_ScrapNation/
  Art/
  Audio/
  Prefabs/
  Scenes/
  Settings/
  Scripts/
    Core/
    Simulation/
      NPC/
      Resources/
      Economy/
      # Combat, Buildings, World... по мере появления
    Presentation/
      Bootstrap/
      Input/
      Views/
      UI/
      # Authoring, Persistence по мере необходимости
    Editor/
  Tests/
    EditMode/
    PlayMode/
Docs/
  GameDesign/
  Architecture/
```

Создавать только используемые папки. Namespace ScrapNation.Core, ScrapNation.Simulation.[Feature], ScrapNation.Presentation.[Feature]. Начальные asmdef по фактическим трём границам и отдельные тестовые/editor сборки, когда нужны. Core с noEngineReferences; для чистой managed Simulation тоже, если зависимости позволяют. При ECS изменить Simulation asmdef осознанно. Не допускать циклов. Если Unity лежит в подкаталоге, использовать реальный корень проекта.

## Authority и будущее

Один владелец состояния и команды/read models. В A–C локальный владелец. Если позднее будет онлайн, целевое направление server-authoritative, валидируемые команды и snapshots. Не делать сегодня транспорт, prediction, rollback, аккаунты или backend. Один backend симуляции не означает, что сеть уже готова.
