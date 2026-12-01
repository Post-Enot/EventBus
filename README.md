# Event Bus

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](https://opensource.org/licenses/MIT)
[![Unity](https://img.shields.io/badge/Unity-6000.0.0%2B-blue)](https://unity.com/)

**Типизированная шина событий** для Unity с поддержкой вложенных вызовов, безопасной модификацией во время отправки, гибким управлением подписками и встроенным логированием ошибок.

**Особенности:**

1. Строго типизированная шина событий.
2. Удобный API для контроля жизненного цикла регистраций обратных вызовов.
3. Корректная работа с отключённым `Domain Reload`.
4. Сериализуемые ссылки на события: `TypedEvent` (выбор в инспекторе) и `TypedEventRedirector` (перенаправление в `UnityEvent`).

## 📦 Установка

### Через Unity Package Manager (рекомендуется)
1. Скопировать URL этого репозитория.
2. В Unity: **Window → Package Manager → + → Add package from git URL…**
3. Вставить ссылку и подтвердить.

## 🚀 Быстрый старт

### 1. Создай шину событий

Один из простейших способов работы с шиной событий заключается в создании `EventBusReference`. Для этого:


**Assets → Create → Post Enot → Event Bus Reference**.


Данный `ScriptableObject` инкапсулирует логику создания и настройки шины событий; его также удобно назначать через интерфейс и `SerializedField`-поля.

### 2. Создай событие (контекст)
```csharp
public readonly struct PlayerDiedEvent
{
    public readonly string PlayerName { get; }
    public readonly int Score { get; }
    
    public PlayerDiedEvent(string name, int score)
    {
        PlayerName = name;
        Score = score;
    }
}
```

### 3. Получи ссылку на шину

```csharp
[SerializeField] private EventBusReference _eventBusReference;
```

### 4. Подпишись на события через `IEventReceiver`

```csharp
private IEventReceiver _receiver;

private void Awake() => _receiver = _eventBusReference.EventBus.CreateReceiver().Register<PlayerDiedEvent>(OnPlayerDied);

private void OnEnable() => _receiver.Enable();

private void OnDisable() => _receiver.Disable();

private void OnDestroy() => _receiver.UnregisterAll();

private void OnPlayerDied(PlayerDiedEvent context)
    => Debug.Log($"Игрок: {context.PlayerName} умер со счётом: {context.Score}.");
```

### 5. Вызови событие

```csharp
PlayerDiedEvent context = new("Hero", 42);
_eventBus.Invoke(context);
```

### `EventBus`, `IEventBus`

`EventBus` - основной тип, инкапсулирующий логику изменения и хранения обратных вызовов. Вы можете создать шину событий вручную, используя конструктор и передав стандартный логгер:

```csharp
ILogger logger = UnityEngine.Debug.unityLogger;
IEventBus eventBus = new EventBus(logger);
```

Вы можете и вовсе не передавать логгер: это не повлияет на работоспособность шины и не приведёт к выбросу исключений, однако крайне не рекомендуется, так как в этом случае вы не увидите
логи о выброшенных исключениях во время обратных вызовов событий.

### `ILogger`, `UnityLoggerWrapper`, выброс исключений

Данные интерфейс создан исключительно с целью предоставления подмены используемого шиной событий логгера. Под капотом `UnityLoggerWrapper` просто обворачивает вызовы `UnityEngine.ILogger`.

На данный момент единственное место, где используется логгирование - обратные вызовы событий при `Invoke`. Для того, чтобы исключение, возникшее при обработке одного обратного вызова не предотвращало обрбаотку оставшихся обратных вызовов, при выбросе исключения оно ловится и логгируется с помощью `ILogger.LogException(exception)`.

### `EventBusReference`

Предоставляет простой встроенный механизм для протягивания зависимостей между компонентами. `EventBusReference` реализует ленивую инициализацию `EventBus` с использованием `UnityLoggerWrapper` в качестве логгера по умолчанию. Корректно работает с отключённым `Domain Reload`, сбрасывая состояние.

### События, типы событий

Шина событий полностью реализована на основе типизации событий через контекстный тип.

Контекстным типом может быть как структура, так и класс, в зависимости от потребностей; на данный момент использование `ref struct` в качестве контекстного типа невозможно.
Контекстный тип не имеет каких-либо иных ограничений и может содержать как поля и свойства, так и методы; тем не менее, большую часть времени вы скорее всего будете
использовать пустые типы.

**Пример:**

```csharp
// Пустой тип события.
public readonly struct Event { }

// Тип события, содержащий данные.
public readonly struct EventWithContext
{
    public EventWithContext(string? message) => Message = message;

    public readonly string? Message { get; }
}
```

### Обратные вызовы событий, `EventCallback`

В рамках данного пакета обратный вызов события - делегат, обрабатываемый при вызове события. Пакет предоставляет два делегата: `EventCallback` и `EventCallback<TEvent>`,
для обратных вызовов принимающих и не принимающих контекст соответственно.

**Пример:**
```csharp
eventBus.Register<GameEvent>(CallbackHandlerWithoutArgs);
eventBus.Register<GameEvent>(CallbackHandlerWithArgs);

private void CallbackHandlerWithoutArgs() { /* ... */ }

private void CallbackHandlerWithArgs(GameEvent context) { /* ... */ }
```

### Вызов событий

Вызов события возможен как с передачей, так и без передачи контекста.

```csharp
// Вызов с передачей контекста.
GameEvent context = new(arg0, arg1);
eventBus.Invoke(context);

// Вызов без передачи контекста.
eventBus.Invoke<GameEvent>();
```

Под капотом при вызове события без передачи контекста он всё же создаётся, с вызовом стандартного конструктора. Происходит примерно следующее:

```csharp
public void Invoke<TEvent>() where TEvent : new()
{
    TEvent context = new();
    Invoke(context);
}
```

В связи с этим вызов события без передачи контекста возможен только в том случае, если тип события имеет открытый конструктор без параметров.

### Жизненный цикл обратных вызовов

Контроль над жизненным циклом обратных вызовов полностью ложится на плечи пользователя: шина событий не использует внутри механизмы, схожие с `WeakReference` из соображений производительности.
Настоятельно рекомендуется контролировать и проверять моменты создания и отмены регистрации обратных вызовов событий.

### Манипуляторы событий: `IEventReceiver`

Порой вам необходимо обработать множество событий в одном компоненте. При использовании исключительно шины событий это может выглядеть следующим образом:

```csharp
[SerializeField] private IEventBusReference _eventBusReference;

private IEventBus EventBus => _eventBusReference.EventBus;

private void OnEnable()
{
    EventBus.Register<Event0>(OnEvent0);
    EventBus.Register<Event1>(OnEvent1);
    EventBus.Register<Event2>(OnEvent2);
    // ...
    EventBus.Register<EventN>(OnEventN);
}

private void OnDisable() => UnsubscribeFromEvents();

private void OnDestroy()
{
    if (!enabled)
    {
        return;
    }
    UnsubscribeFromEvents();
}

private void UnsubscribeFromEvents()
{
    EventBus.Unregister<Event0>(OnEvent0);
    EventBus.Unregister<Event1>(OnEvent1);
    EventBus.Unregister<Event2>(OnEvent2);
    // ...
    EventBus.Unregister<EventN>(OnEventN);
}

```

Код получается излишне шаблонным и громоздким. С целью упрощения контроля жизненного цикла обработчиков событий были создан манипулятор `IEventReceiver`. Он реализует логику хранения и обработки обратных вызовов событий. При использовании `IEventReceiver` код, представленный выше, превращается в следующий:

```csharp
[SerializeField] private IEventBusReference _eventBusReference;

private IEventReceiver _receiver;

private void Awake() _receiver = _eventBusReference.EventBus
        .CreateReceiver()
        .Register<Event0>(OnEvent0)
        .Register<Event1>(OnEvent1)
        .Register<Event2>(OnEvent2)
        // ...
        .Register<EventN>(OnEventN);

private void OnEnable() => _receiver.Enable();

private void OnDisable() => _receiver.Disable();

private void OnDestroy() => _receiver.UnregisterAll();
```

### Манипуляторы событий: `IEventInvoker`

`IEventInvoker` представляет собой класс-обёртку, предоставляя методы для вызова событий. Наиболее полезен для написания чистого кода и передачи классам/методам минимально необходимой логики, когда им необходимо вызывать события, но не управлять жизненным циклом обратных вызовов.

### Манипуляторы событий: `IEventBroker`

Представляет собой объединение `IEventReceiver` и `IEventInvoker`.

## Ссылки на события

### `TypedEvent` и `TypedEvent<TEvent>`

Позволяют хранить в компоненте или `ScriptableObject` ссылку на тип события, выбираемую в инспекторе, и подписываться на неё обычным C#-колбэком. Удобно, когда событие выбирает дизайнер, а обработчик пишет программист.

```csharp
[SerializeField] private TypedEvent onPlayerDied;

private void OnEnable() => onPlayerDied.Register(eventBus, OnPlayerDied);

private void OnDisable() => _ = onPlayerDied.Unregister(eventBus, OnPlayerDied);

private void OnPlayerDied() { /* ... */ }
```

В инспекторе у поля `TypedEvent` — пункт `<None>` и все типы, помеченные атрибутом `[TypedEvent]` (события ввода генератор размечает автоматически). Обратный вызов — `EventCallback` без параметров: полезная нагрузка события в него не передаётся, поэтому ссылка подходит для события любого типа.

Типизированный вариант `TypedEvent<TEvent>` не требует `[TypedEvent]` и не показывает пикер: тип известен из кода. Он поддерживает и подписку без контекста, и подписку с контекстом:

```csharp
var onPlayerDied = new TypedEvent<PlayerDiedEvent>();

onPlayerDied.Register(eventBus, () => { /* без контекста */ });
onPlayerDied.Register(eventBus, context => { /* context — PlayerDiedEvent */ });
```

Один экземпляр `TypedEvent<TEvent>` допускает несколько подписчиков; `Unregister` снимает ровно переданный колбэк. `TypedEvent` (без generic) — инспекторная обёртка: внутри `[SerializeReference] ITypedEvent`, редакторный пикер создаёт `TypedEvent<TEvent>`.

С версии `0.3.0` ссылка умеет подписку с контекстом: `Register(eventBus, EventContextCallback callback)` передаёт `(Type eventType, object? payload)`, а свойства `EventType` и `SupportsContext` позволяют проверить выбор. На этом построен язык фильтров — см. «Фильтрация событий».

### `TypedEventRedirector` и `TypedEventRedirector<TEvent>`

Если событие нужно перенаправить в `UnityEvent` (вызов методов из инспектора), используйте `TypedEventRedirector`:

```csharp
[SerializeField] private TypedEventRedirector onPlayerDied;

private void OnEnable() => onPlayerDied.Register(eventBus);

private void OnDisable() => onPlayerDied.Unregister(eventBus);
```

В инспекторе — пикер события и `UnityEvent`; у типизированного `TypedEventRedirector<TEvent>` — `UnityEvent<TEvent>` с контекстом события. `IsRegistered` и `ClearCallbacks` работают как раньше.

### Миграция 0.2.0

Версия `0.2.0` ломает обратную совместимость:

- `TypedEvent` теперь — ссылка на событие с C#-колбэком (`ITypedEvent` + `TypedEvent<TEvent>`).
- Прежний `TypedEvent` (пикер + `UnityEvent`) переименован в `TypedEventRedirector`; прежний `TypedEvent<TEvent>` — в `TypedEventRedirector<TEvent>`; `ITypedEvent` — в `ITypedEventRedirector`.
- Сериализованные ссылки не мигрируют автоматически: managed reference хранит имя типа. Старые поля `TypedEvent`/`TypedEvent<TEvent>` нужно переназначить на `TypedEventRedirector`/`TypedEventRedirector<TEvent>` и заново выбрать события в инспекторе.

## Фильтрация событий

Язык предикатов для событий: вместо отдельного события на каждый случай (`BookTaken`, `MugTaken`, …) достаточно одного события с полезной нагрузкой и выражения в инспекторе.

### Быстрый старт

1. Объявите функцию — обычный статический метод с атрибутом:

```csharp
public static class ItemFilters
{
    [FilterFunction("is_item", Category = "Items", Description = "Событие произошло с предметом")]
    public static bool IsItem(in FilterContext context) => context.TryGetPayload<ItemTaken>(out _);

    [FilterFunction("is_book", Category = "Items")]
    public static bool IsBook(in FilterContext context)
        => context.TryGetPayload<ItemTaken>(out ItemTaken taken) && taken.Item is Book;
}
```

2. Соберите реестр и рантайм — один раз на игру:

```csharp
var registry = new FilterRegistry();
registry.Scan(typeof(ItemFilters).Assembly);          // методы с [FilterFunction]
registry.AddEventTypes(typeof(ItemFilters).Assembly); // типы с [TypedEvent] — для event_is

var runtime = new FilterRuntime(registry, eventBus, scope: worldState, logger: logger);
runtime.AddTap<ItemTaken>();
runtime.EventReceived += context =>
{
    if (runtime.Evaluate("all(is_item(event), is_book(event))", context)) { /* ... */ }
};
```

3. В инспекторе — поле `FilterExpression`: тот же текст, с проверкой ошибок прямо под полем.

### Грамматика

| Приоритет | Оператор | Смысл |
|---|---|---|
| 1 | `\|\|` | или |
| 2 | `&&` | и |
| 3 | `==`, `!=` | равенство |
| 4 | `<`, `<=`, `>`, `>=` | порядок (только числа) |
| 5 | `!` | отрицание |

Литералы: `true`, `false`, целые и дробные числа, строки в одинарных или двойных кавычках (экранирование `\\`, `\'`, `\"`, `\n`, `\t`). `event` — маркер первого аргумента функции: его можно передать явно (`is_book(event)`) или опустить (`is_book()`), контекст подставляется и так.

### Встроенные функции

| Функция | Смысл |
|---|---|
| `all(a, b, …)` | истина, когда истинны все аргументы; `all()` — истина |
| `any(a, b, …)` | истина, если истинен хотя бы один; `any()` — ложь |
| `none(a, b, …)` | истина, когда ни один не истинен |
| `not(a)` | отрицание |
| `event_is('Имя')` | тип события совпал; имя — меню-имя (`Gameplay/ItemTaken`), короткое или полное |
| `event_name()` | короткое имя текущего события (строка, для сравнений) |

### Правила функций проекта

- `public static`, возврат `bool`, первый параметр — `in FilterContext` (передаётся автоматически);
- дальше — `bool`, `int`, `long`, `float`, `double`, `string`, `enum`;
- имя — `snake_case` от имени метода (`IsBook` → `is_book`); точное C#-имя и `Aliases` тоже принимаются;
- функция должна быть чистой: не менять состояние и не отправлять события — она вызывается внутри обработки события шины;
- исключение внутри функции логируется один раз, функция помечается сломанной и возвращает ложь.

### Ограничения

- `FilterRuntime`/`EventTap` — главный поток; `Dispose` не вызывайте изнутри обработчика.
- `AddTap(Type)` и `AddTapsFromAssembly(Assembly)` используют рефлексию: это путь для Mono/JIT и редактора. Для IL2CPP используйте `AddTap<TEvent>()` или `TypedEvent` из инспектора.
- Лимиты парсера: 256 узлов, 16 уровней вложенности, 16 аргументов, 256 лексем — защита от «случайного» гиганта в поле.
- Ошибка в выражении не бросается: программа становится невалидной, всегда возвращает ложь, а текст ошибки читается из `FilterProgram.Diagnostics`.

### Инструменты редактора

- `Tools/PostEnot/Event Filters` — список функций (с категориями и подписями), проверка выражения и последние события, если рантайм подключён через `FilterConsoleWindow.Attach`.
- Поле `FilterExpression` проверяет синтаксис и типы на лету и предупреждает, если выражение использует событие (в условиях без события оно всегда даст ложь).

### Миграция 0.3.0

Обратная совместимость полная — версия только добавляет:

- `EventContextCallback`, `ITypedEventContext`;
- `TypedEvent.EventType`, `TypedEvent.SupportsContext`, `TypedEvent.Register(IEventBus, EventContextCallback)` и парный `Unregister`;
- пространство имён `PostEnot.Toolkits.EventManagement.Filtering` (реестр, компилятор, рантайм, `FilterExpression`);
- `TypedEvent<TEvent>` реализует `ITypedEventContext`, старые подписки `EventCallback`/`EventCallback<TEvent>` не изменились.

## Интеграция с системой ввода Unity Input System

Пакет предоставляет **инкрементальный генератор исходного кода**, предназначенный для автоматического оборачивания событий, сгенерированных из **Input Actions Asset**.  
Генератор создаёт строго типизированные структуры событий и класс-обёртку, избавляя от необходимости ручного написания однотипного кода подписки/отписки и обеспечивая полную совместимость с шиной событий пакета.

### Использование

1. **Настройка ассета.**
Создайте Input Actions Asset и сгенерируйте C# класс (через опцию *Generate C# Class* в инспекторе ассета).  
Полученный класс будет `public partial` и реализовывать `IInputActionCollection2`.
```csharp
// Пример сгенерированного файла.
public partial class PlayerInputActions : IInputActionCollection2, IDisposable
{
    // сгенерированные поля и методы...
}
```
Важно: всё содержимое сгенерированного файла перезаписывается при каждой повторной генерации, и все вносимые в него изменения будут стираться.

2. **Пометьте сгенерированный класс атрибутом.**
**Создайте отдельный файл** (например, `PlayerInputActions.WrapEvents.cs`) и поместите в него атрибут `[WrapInputEvents]` для того же partial-класса:
```csharp
using PostEnot.Toolkits.EventManagement.Input;

[WrapInputEvents]
public partial class PlayerInputActions { }
```
Таким образом атрибут не будет потерян при изменении `Input Action Asset`.

Атрибут имеет четыре необязательных свойства, позволяющих управлять именами и пространствами имён генерируемых классов:

* `EventsNamespace` – пространство имён для класса событий. По умолчанию совпадает с пространством имён исходного класса.
* `EventsClassName` – имя класса событий. По умолчанию `ИмяИсходногоКласса_Events`.
* `WrapperNamespace` – пространство имён для класса-обёртки. По умолчанию пространство имён исходного класса.
* `WrapperClassName` – имя класса-обёртки. По умолчанию `ИмяИсходногоКласса_Wrapper`.

3. **Включите переадрессацию событий ввода в шину событий.**

После компиляции в проекте автоматически появятся два новых файла:
PlayerInputActions_Events.g.cs – статический класс с вложенными структурами событий для каждой карты и фазы.
PlayerInputActions_Wrapper.g.cs – класс-обёртка, наследующий от `InputActionsWrapperBase<PlayerInputActions>`.

После генерации достаточно создать экземпляр обёртки, передав ссылку на `PlayerInputActions` и источник событий (`IEventInvoker`).
Например, в `MonoBehaviour`:

```csharp
public sealed class PlayerInputActionsAdapter : MonoBehaviour
{
    #region Inspector
    [SerializeField] private EventBusReference eventBusReference;
    #endregion

    private PlayerInputActions _inputActions;
    private PlayerInputActions_Wrapper _wrapper;

    private void Awake()
    {
        _inputActions = new PlayerInputActions();
        IEventInvoker invoker = eventBusReference.EventBus.CreateInvoker();
        _wrapper = new PlayerInputActions_Wrapper(_inputActions, invoker);
    }

    private void OnEnable() => _inputActions.Enable();

    private void OnDisable() => _inputActions.Disable();

    private void OnDestroy() => _wrapper.Dispose();
}
```

## Важные особенности реализации

### Порядок обратных вызовов событий

Обратные вызовы одного и того же события происходят в порядке их регистрации, вне зависимости оттого, принимает обработчик контекст или нет.

**Пример:**

```csharp
_broker
    .Register<Event>(OnEvent0)
    .Register<Event>(OnEvent1)
    .Register<Event>(OnEvent2);

_broker.Invoke<Event>();

private void OnEvent0() => Debug.Log("Event Handling 0 Complete.");

private void OnEvent1(Event context) => Debug.Log("Event Handling 1 Complete.");

private void OnEvent2() => Debug.Log("Event Handling 2 Complete.");

/* Результат вызова:
 * Event Handling 0 Complete.
 * Event Handling 1 Complete.
 * Event Handling 2 Complete.
 */

```

### Множественные регистрации обратных вызовов

Шина событий предоставляет возможность множественной регистрации одного и того же обратного вызова на одно и то же событие; тем не менее, это не является предпочтительной практикой.
При множественных регистраций одного и того же обратного вызова на одно и то же событие важно помнить, что методы `Unregister` всегда отменяют наиболее раннюю регистрацию.

### Создание и отмена регистраций при активном вызове

Если обработчик события вызывает методы создания/отмены регистрации на то же событие, обработка которого происходит в данный момент, то:

1. Отмена регистрации произойдёт моментально.
2. Создание регистрации будет отложено до конца обработки события.

**Пример моментальной отмены регистрации:**

```csharp
_broker.Register<Event>(OnEvent0);
_broker.Register<Event>(OnEvent1);

_broker.Invoke<Event>();

// ...

private void OnEvent0()
{
    _broker.Unregister<Event>(OnEvent1);
    Debug.Log("Event Handling 0 Complete.");
}

private void OnEvent1() => Debug.Log("Event Handling 1 Complete.");

/* Результат:
 * Event Handling 0 Complete.
 */
```

**Пример отложенного создания регистрации:**

```csharp
_broker.Register<Event>(OnEvent0);

_broker.Invoke<Event>();

// ...

private void OnEvent0()
{
    _broker.Register<Event>(OnEvent1);
    Debug.Log("Event Handling 0 Complete.");
}

private void OnEvent1() => Debug.Log("Event Handling 1 Complete.");

/* Результат:
 * Event Handling 0 Complete.
 */
```
