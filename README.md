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

С версии `0.3.0` ссылка отдаёт `EventType` — тип события, на который она настроена; это полезно, когда решение принимается по типу.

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

Язык предикатов, в котором есть ровно две вещи: **вызовы функций** и **литералы как в C#**. Операторов, переменных, арифметики и сравнений нет — предикаты комбинируют встроенные `all`, `any`, `none`, `not`.

### Быстрый старт

1. Опишите свой контекст — payload и состояние мира в нём типизированы, поэтому упаковки нет:

```csharp
public readonly struct ItemContext : IFilterContext
{
    public ItemContext(ItemTaken payload, WorldState world)
    {
        Payload = payload;
        World = world;
    }

    public ItemTaken Payload { get; }
    public WorldState World { get; }
    public Type? EventType => typeof(ItemTaken);
}
```

2. Объявите функции — обычные статические методы:

```csharp
public static class ItemFilters
{
    [FilterFunction("is_book", Category = "Items", Description = "Событие про книгу")]
    public static bool IsBook(in ItemContext context) => context.Payload.Item is Book;

    [FilterFunction("day_is", Category = "World")]
    public static bool DayIs(in ItemContext context, int day) => context.World.Day == day;
}
```

3. Соберите реестр и канал:

```csharp
var registry = new FilterRegistry();
registry.Scan(typeof(ItemFilters).Assembly);            // функции
registry.AddEventTypes(typeof(ItemFilters).Assembly);   // типы [TypedEvent] — для окна и применимости

var runtime = new FilterRuntime(registry, eventBus, logger);
var channel = runtime.CreateChannel<ItemContext>();
channel.When("all(is_book(), day_is(1))", () => tutorial.RequestShow());

eventBus.Register<ItemTaken>(payload => channel.Dispatch(new ItemContext(payload, world)));
```

Если мир не нужен, берите готовый контекст пакета: `runtime.Tap<ItemTaken>(scope)` вернёт `FilterChannel<EventContext<ItemTaken>>` и сам подпишется на шину.

4. В инспекторе — поле `FilterExpression`: тот же текст с проверкой ошибок под полем.

### Литералы

| Вид | Примеры |
|---|---|
| `bool` | `true`, `false` |
| `int` | `123`, `0x7B`, `0b1010`, `1_000` |
| `uint` | `7u`, `0x10u` |
| `long` | `123L` |
| `ulong` | `9ul`, `9UL` |
| `float` | `1.5f`, `1e3f` |
| `double` | `1.5`, `1e3`, `1.5d` |
| `string` | `"текст"`, `@"C:\path"`, экранирование `\\ \" \n \t \r \0 \uXXXX` |
| `char` | `'A'`, `'\n'`, `'\u0041'` |

Отрицательные числа — часть литерала: `-5`, `-1.5f`. Приводимость только расширяющая, как в C#: `int` → `long`/`float`/`double`, `long` → `float`/`double`, `float` → `double`, `char` → числа. Сужающих преобразований нет: `float_is(1.5)` — ошибка, нужно `1.5f`. `enum`-параметры не поддерживаются.

### Грамматика

```
expression ::= call
call       ::= identifier "(" [ argument { "," argument } ] ")"
argument   ::= literal | call
```

Корень — обязательно вызов, возвращающий `bool`. Вложенные вызовы разрешены у любых функций: значение вложенного вызова подставляется в параметр, если типы совместимы.

### Встроенные функции

| Функция | Арность | Смысл |
|---|---|---|
| `all(a, b, …)` | 0–256 | истина, когда истинны все; `all()` — истина |
| `any(a, b, …)` | 0–256 | истина, когда истинен хотя бы один; `any()` — ложь |
| `none(a, b, …)` | 0–256 | истина, когда ни один не истинен |
| `not(a)` | 1 | отрицание |
| `if(cond, then)` | 2 | `then`, если `cond`; иначе `false`. Вычисляется только взятая ветка |
| `if(cond, then, else)` | 3 | одно из двух значений; типы веток сводятся расширением |

### Правила функций проекта

- `public static`;
- первый параметр — тип, реализующий `IFilterContext` (обычно `in MyContext`); его можно не указывать, тогда функция не зависит от контекста;
- остальные параметры — `bool`, `int`, `uint`, `long`, `ulong`, `float`, `double`, `string`, `char`;
- результат — `bool` или один из тех же примитивов;
- имя — `snake_case` от имени метода (`IsBook` → `is_book`), точное C#-имя и `Aliases` тоже принимаются;
- по умолчанию функция считается чистой: не менять состояние и не отправлять события;
- функцию, которая всё же меняет состояние, помечают `[FilterFunction(..., HasSideEffects = true)]`.
  Компилятор чистоту не проверяет — пометка нужна читателю и редактору: такая функция подсвечивается
  отдельным цветом, а справка по каретке добавляет `[side effects]`.

> Аргументы вычисляются слева направо, но `all`/`any`/`none` останавливаются на первом решающем
> аргументе: функция с побочным эффектом внутри них может не выполниться. Для условного побочного
> эффекта используйте `if` — он вычисляет только взятую ветку.

### Имена функций и конфликты

- `all`, `any`, `none`, `not`, `if`, `true`, `false` зарезервированы: встроенные функции и литералы разбираются
  раньше реестра, поэтому функция с таким именем была бы недостижима из выражения. `Scan` отклоняет её
  с кодом `RESERVED_FUNCTION_NAME`.
- одно имя (каноническое, C#-имя метода или алиас) не могут занимать две функции с одинаковой арностью
  и контекстом — выражение не смогло бы выбрать одну. Код `DUPLICATE_FUNCTION`. Разные контексты при
  одном имени разрешены: их различает подбор перегрузки.
- алиасы проверяются теми же правилами, что и имена (идентификатор `snake_case`).
- ошибки сканирования пишутся в консоль Unity через `FilterRegistry.ErrorLogger`
  (по умолчанию `Debug.LogError`), чтобы конфликт не остался незамеченным. Присвойте `null`, чтобы
  отключить, — например, в сборке, где невалидные функции объявлены намеренно.

### Типизированные результаты и вложенные вызовы

Функция может вернуть не только `bool`, поэтому арифметика и строки живут в функциях проекта — операторы для этого не нужны:

```csharp
[FilterFunction("sum")]
public static int Sum(in ItemContext context, int left, int right) => left + right;

[FilterFunction("count")]
public static int Count(in ItemContext context) => context.World.Items.Count;
```

```text
value_is(sum(count(), 1))
all(is_book(), count_gt(2))
gate(sum(1, 2))
if(has_tag("intro"), progress_add(1), hands_free())
```

`if` — спецформа, а не обычная функция: ветки не вычисляются заранее, поэтому условный побочный
эффект пишется как `if(cond, action)` (без `else` действие обязано возвращать `bool`), а не как
`all(cond, action)` — `all` про конъюнкцию и вызов не гарантирует. Исключение внутри взятой ветки
даёт `default` её типа, то есть `if` отказывает «закрыто» (в отличие от `not(...)`).

Правила подстановки:

| Аргумент | Правило |
|---|---|
| литерал | расширяющие преобразования C#: `int` → `long`/`float`/`double`, `char` → числа, `float` → `double` |
| результат вызова | те же расширяющие преобразования; сужающих нет (`float_is(double_value())` — ошибка) |

Корень выражения обязан быть `bool`; value-функция в корне (`count()`) и в `all/any/none` (`all(count())`) — ошибка. Если функция бросает исключение, её результат равен `default` её типа (`0`, `'\0'`, `null`), исключение логируется один раз, функция помечается сломанной.

### Применимость

Один и тот же текст может подходить для одного контекста и не подходить для другого:

| Статус | Когда | Поведение |
|---|---|---|
| применимо | все вызовы разрешились под контекст | фильтр вычисляется |
| не применимо | имя функции есть, но она не принимает этот контекст | `IsApplicable == false`, вычисление даёт `false`, ошибок нет |
| ошибка | синтаксис, неизвестное имя, арность, тип литерала | `HasErrors`, диагностика с позицией |

### Стоимость

| Контекст функции | Упаковка |
|---|---|
| `in MyContext` (свой тип) | нет: ни контекста, ни payload |
| `in EventContext<TEvent>` (пакет) | нет; мир лежит как `object` |
| `in IFilterContext` (универсальная функция) | контекст упаковывается на каждом вызове |

Литералы превращаются в константные thunk'и, результаты вызовов — в thunk'и значений; вычисление не создаёт массива аргументов и не аллоцирует.

### Ограничения

- у пользовательской функции не больше 6 параметров, у `all`/`any`/`none` — до 256 аргументов; лексем не больше 2048; вложенность до 16;
- нет операторов, переменных, `null`, комментариев, доступа к полям;
- `FilterRuntime`/`FilterChannel` — главный поток; `Dispose` не вызывайте изнутри обработчика;
- исключение внутри функции логируется один раз, функция помечается сломанной и возвращает ложь;
- ошибки не бросаются: программа становится невалидной, текст ошибок — в `FilterProgram.Diagnostics`.

### Инструменты редактора

Поле `FilterExpression` в инспекторе:

- **подсвеченное превью** под полем: функции, встроенные, литералы и неизвестные имена разными цветами (тот же токенайзер, что у компилятора, поэтому подсветка не расходится с языком);
- **моноширинный шрифт** в поле ввода и в превью: берётся системный (Consolas, Cascadia Mono, Roboto Mono, Menlo, DejaVu Sans Mono, Courier New), в проект ничего не добавляется; подпись свойства остаётся шрифтом инспектора;
- функции с `HasSideEffects = true` подсвечиваются отдельным цветом: при чтении выражения видно, что количество и порядок вызовов имеют значение;
- **штатное поведение инспектора**: поле привязано к `SerializedProperty` (`BindProperty`), поэтому работают Undo, mixed value и контекстное меню свойства;
- **проверка с учётом контекста**, если на поле стоит атрибут:

```csharp
[SerializeField, FilterContext(typeof(ItemContext))]
private FilterExpression startFilter = new();
```

Без атрибута проверяются только синтаксис, имена, арность и типы; с атрибутом ещё и то, что выражение вообще применимо к этому контексту.

Для собственных редакторных инструментов есть `FilterHighlighting.Describe(текст, реестр)` — разбивает выражение на фрагменты с классами подсветки.

### Миграция 0.4.1

- Исправлено поле `FilterExpression` в списках и в классах с несколькими такими полями: дровер больше не хранит состояние, поэтому превью и ошибка принадлежат своему полю, а не последнему созданному. Состояние переехало в `FilterExpressionField` (один на свойство), `FilterExpressionDrawer` стал без состояния.

### Миграция 0.4.0

- Добавлена встроенная спецформа `if(cond, then[, else])`: ленивые ветки, сведение типов расширением,
  двухаргументная форма возвращает `bool` и означает «cond и then». Имя `if` зарезервировано.
- `[FilterFunction]` получил свойство `HasSideEffects` — декларация для подсветки и справки; компилятор её не проверяет.
- `FilterMethodInfo` отдаёт `HasSideEffects` и `RegistrationNames`; `FilterHighlightClass` — значение `SideEffectFunction`.
- Зарезервированные имена (`all`, `any`, `none`, `not`, `true`, `false`) и конфликты имён теперь диагностируются (`RESERVED_FUNCTION_NAME`, `DUPLICATE_FUNCTION`) и пишутся в консоль через `FilterRegistry.ErrorLogger`. Раньше такая функция молча регистрировалась и была недостижима из выражения.
- Алиасы проверяются теми же правилами, что и имена: алиас с недопустимыми символами больше не регистрируется молча.
- Поле `FilterExpression` и превью выражения выводятся моноширинным шрифтом: используется системный шрифт, ассеты в проект не добавляются.
- Из `FilterLiteral` удалены неиспользуемые `AsBool`/`AsInt`/`AsUInt`/`AsLong`/`AsULong`/`AsFloat`/`AsDouble`/`AsString`/`AsChar` и `TryConvertTo` (дублировали таблицу расширяющих преобразований), а также реализация `IEquatable`; из `FilterDiagnosticCodes` — неиспользуемые коды, из `FilterDiagnostics` — `Warning`.

### Миграция 0.3.0

Обратная совместимость полная — из 0.2.0 ничего не удалено. Добавлены:

- `TypedEvent.EventType` — тип выбранного события;
- `FilterContextAttribute` — контекст для проверки поля;
- `FilterHighlighting` — разбор выражения на фрагменты подсветки;
- функции фильтра могут возвращать примитивы, а не только `bool`; аргументами могут быть вложенные вызовы;
- пространство имён `PostEnot.Toolkits.EventManagement.Filtering`: `IFilterContext`, `EventContext<TEvent>`, `BoxedFilterContext`, `FilterRegistry`, `FilterCompiler`, `FilterProgram<TContext>`, `FilterChannel<TContext>`, `FilterRuntime`, `FilterExpression`, `[FilterFunction]`.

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
