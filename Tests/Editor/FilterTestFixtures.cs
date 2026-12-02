#nullable enable

using System;
using PostEnot.Toolkits.EventManagement;
using PostEnot.Toolkits.EventManagement.Filtering;

namespace PostEnot.EventBus.Editor.Tests
{
    /// <summary>Событие с числовым payload.</summary>
    [TypedEvent(MenuName = "Test/Event")]
    public readonly struct TestEvent
    {
        public TestEvent(int value) => Value = value;

        public readonly int Value { get; }
    }

    /// <summary>Второе событие: другой контекст, чтобы проверять применимость.</summary>
    [TypedEvent(MenuName = "Test/OtherEvent")]
    public readonly struct OtherTestEvent
    {
        public OtherTestEvent(string name) => Name = name;

        public readonly string Name { get; }
    }

    /// <summary>Состояние мира для контекста.</summary>
    public sealed class TestWorld
    {
        public int Day { get; set; }

        public string? Tag { get; set; }
    }

    /// <summary>Собственный контекст проекта: payload и мир типизированы, боксинга нет.</summary>
    public readonly struct TestContext : IFilterContext
    {
        public TestContext(TestEvent payload, TestWorld world)
        {
            Payload = payload;
            World = world;
        }

        public TestEvent Payload { get; }

        public TestWorld World { get; }

        public Type? EventType => typeof(TestEvent);
    }

    /// <summary>Второй контекст — под другое событие.</summary>
    public readonly struct OtherContext : IFilterContext
    {
        public OtherContext(OtherTestEvent payload) => Payload = payload;

        public OtherTestEvent Payload { get; }

        public Type? EventType => typeof(OtherTestEvent);
    }

    /// <summary>Логгер-шпион: считает исключения, которые поймал фильтр.</summary>
    public sealed class TestLogger : ILogger
    {
        public int Count { get; private set; }

        public Exception? Last { get; private set; }

        public void LogException(Exception exception)
        {
            Count += 1;
            Last = exception;
        }
    }

    /// <summary>Функции фильтра, которые сканирует реестр в тестах.</summary>
    public static class TestFilters
    {
        [FilterFunction(Description = "Always true")]
        public static bool AlwaysTrue(in TestContext context) => true;

        [FilterFunction]
        public static bool AlwaysFalse(in TestContext context) => false;

        [FilterFunction]
        public static bool ValueIs(in TestContext context, int value) => context.Payload.Value == value;

        [FilterFunction]
        public static bool LongIs(in TestContext context, long value) => value == 123L;

        [FilterFunction]
        public static bool UIntIs(in TestContext context, uint value) => value == 7u;

        [FilterFunction]
        public static bool ULongIs(in TestContext context, ulong value) => value == 9ul;

        [FilterFunction]
        public static bool FloatIs(in TestContext context, float value) => value > 0.5f;

        [FilterFunction]
        public static bool DoubleIs(in TestContext context, double value) => value > 0.5;

        [FilterFunction]
        public static bool TextIs(in TestContext context, string text) => text == "hello";

        [FilterFunction]
        public static bool CharIs(in TestContext context, char symbol) => symbol == 'A';

        [FilterFunction("day_is")]
        public static bool DayIs(in TestContext context, int day) => context.World.Day == day;

        [FilterFunction(Aliases = new[] { "tagged" })]
        public static bool HasTag(in TestContext context, string tag)
            => string.Equals(context.World.Tag, tag, StringComparison.Ordinal);

        [FilterFunction]
        public static bool InterfaceBased(in IFilterContext context) => context.EventType == typeof(TestEvent);

        [FilterFunction]
        public static bool Universal() => true;

        [FilterFunction]
        public static bool Throws(in TestContext context) => throw new InvalidOperationException("boom");

        [FilterFunction]
        public static bool OtherOnly(in OtherContext context) => true;

        [FilterFunction]
        private static bool PrivateFunction(in TestContext context) => true;

        [FilterFunction]
        public static int IntValue(in TestContext context) => 0;

        [FilterFunction]
        public static object UnsupportedReturnType(in TestContext context) => null!;

        [FilterFunction]
        public static bool TooManyParameters(
            in TestContext context,
            int a1,
            int a2,
            int a3,
            int a4,
            int a5,
            int a6,
            int a7)
            => true;

        [FilterFunction]
        public static int Count(in TestContext context) => context.Payload.Value;

        [FilterFunction]
        public static int Three(in TestContext context) => 3;

        [FilterFunction]
        public static int IntFortyTwo(in TestContext context) => 42;

        [FilterFunction]
        public static int Sum(in TestContext context, int left, int right) => left + right;

        [FilterFunction]
        public static string Name(in TestContext context) => "hello";

        [FilterFunction]
        public static double DoubleValue(in TestContext context) => 2.5;

        [FilterFunction]
        public static float FloatValue(in TestContext context) => 1.5f;

        [FilterFunction]
        public static char Marker(in TestContext context) => 'A';

        [FilterFunction]
        public static bool Gate(in TestContext context, bool flag) => flag;

        [FilterFunction]
        public static bool LongIsValue(in TestContext context, long value) => context.Payload.Value == value;

        [FilterFunction]
        public static bool DoubleIsValue(in TestContext context, double value) => Math.Abs(value - 2.5) < 0.001;

        [FilterFunction]
        public static bool DoublePositive(in TestContext context, double value) => value > 0.0;

        [FilterFunction]
        public static int ThrowingValue(in TestContext context)
            => throw new InvalidOperationException("value-boom");

        [FilterFunction]
        public static bool Generic<T>(in TestContext context) => true;

        [FilterFunction]
        public static bool RefParameter(in TestContext context, ref int value) => value > 0;

        [FilterFunction]
        public static bool EnumParameter(in TestContext context, DayOfWeek day) => day == DayOfWeek.Monday;

        [FilterFunction("dup")]
        public static bool DuplicateFirst(in TestContext context) => true;

        [FilterFunction("dup")]
        public static bool DuplicateSecond(in TestContext context) => true;

        [FilterFunction("bump", HasSideEffects = true, Description = "Changes state")]
        public static bool Bump(in TestContext context) => true;

        /// <summary>Сколько раз вызвали <see cref="Record"/>: проверка ленивости веток <c>if</c>.</summary>
        public static int RecordCount;

        [FilterFunction("record", HasSideEffects = true, Description = "Increments a counter")]
        public static bool Record(in TestContext context)
        {
            RecordCount += 1;
            return true;
        }

        [FilterFunction("all")]
        public static bool ReservedAll(in TestContext context) => true;

        [FilterFunction("if")]
        public static bool ReservedIf(in TestContext context) => true;

        [FilterFunction]
        public static bool Not(in TestContext context) => true;

        [FilterFunction(Aliases = new[] { "shared_alias" })]
        public static bool AliasFirst(in TestContext context) => true;

        [FilterFunction(Aliases = new[] { "shared_alias" })]
        public static bool AliasSecond(in TestContext context) => true;

        [FilterFunction(Aliases = new[] { "bad-alias" })]
        public static bool BadAlias(in TestContext context) => true;
    }

    /// <summary>Функции под готовый контекст пакета — для тестов каналов и рантайма.</summary>
    public static class EventContextFilters
    {
        [FilterFunction]
        public static bool EventValueIs(in EventContext<TestEvent> context, int value)
            => context.Payload.Value == value;

        [FilterFunction]
        public static bool EventAlwaysTrue(in EventContext<TestEvent> context) => true;

        [FilterFunction]
        public static bool EventDayIs(in EventContext<TestEvent> context, int day)
            => context.TryGetScope<TestWorld>(out TestWorld world) && (world.Day == day);
    }

    /// <summary>Общий стенд: реестр с функциями тестовой сборки.</summary>
    internal static class FilterTestHost
    {
        private static FilterRegistry? _registry;

        public static FilterRegistry Registry => _registry ??= CreateRegistry();

        public static FilterProgram<TContext> Compile<TContext>(string source, ILogger? logger = null)
            where TContext : IFilterContext
            => FilterCompiler.Compile<TContext>(source, Registry, logger);

        public static TestContext Context(int value, int day = 1, string? tag = null)
            => new(new TestEvent(value), new TestWorld { Day = day, Tag = tag });

        public static bool Pass(string source, in TestContext context)
            => Compile<TestContext>(source).Evaluate(context);

        private static FilterRegistry CreateRegistry()
        {
            // В этой сборке намеренно объявлены невалидные функции, поэтому ошибки сканирования
            // только собираются в диагностику: писать их в консоль здесь не нужно.
            var registry = new FilterRegistry { ErrorLogger = null };
            _ = registry.Scan(typeof(FilterTestHost).Assembly);
            registry.AddEventType(typeof(TestEvent), "Test/Event");
            registry.AddEventType(typeof(OtherTestEvent), "Test/OtherEvent");
            return registry;
        }
    }
}
