#nullable enable

using System;
using PostEnot.Toolkits.EventManagement;
using PostEnot.Toolkits.EventManagement.Filtering;

namespace PostEnot.EventBus.Editor.Tests
{
    /// <summary>Событие для проверки подстановки аргументов из payload.</summary>
    [TypedEvent(MenuName = "Test/Event")]
    public readonly struct TestEvent
    {
        public TestEvent(int value) => Value = value;

        public readonly int Value { get; }
    }

    /// <summary>Второе событие: нужно, чтобы проверять «не тот тип» в event_is.</summary>
    [TypedEvent(MenuName = "Test/OtherEvent")]
    public readonly struct OtherTestEvent
    {
        public OtherTestEvent(string name) => Name = name;

        public readonly string Name { get; }
    }

    /// <summary>Корень состояния проекта-потребителя для pull-режима.</summary>
    public sealed class TestScope
    {
        public int Day { get; set; }

        public string? Tag { get; set; }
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
        [FilterFunction(Description = "Всегда истина")]
        public static bool AlwaysTrue(in FilterContext context) => true;

        [FilterFunction]
        public static bool AlwaysFalse(in FilterContext context) => false;

        [FilterFunction]
        public static bool ValueIs(in FilterContext context, int value)
            => context.TryGetPayload<TestEvent>(out TestEvent @event) && (@event.Value == value);

        [FilterFunction]
        public static bool NameIs(in FilterContext context, string name)
            => context.TryGetPayload<OtherTestEvent>(out OtherTestEvent @event)
            && string.Equals(@event.Name, name, StringComparison.Ordinal);

        [FilterFunction("day_is")]
        public static bool DayIs(in FilterContext context, int day)
            => context.TryGetScope<TestScope>(out TestScope scope) && (scope.Day == day);

        [FilterFunction(Aliases = new[] { "tagged" })]
        public static bool HasTag(in FilterContext context, string tag)
            => context.TryGetScope<TestScope>(out TestScope scope)
            && string.Equals(scope.Tag, tag, StringComparison.Ordinal);

        [FilterFunction]
        public static bool Throws(in FilterContext context)
            => throw new InvalidOperationException("boom");

        [FilterFunction]
        public static bool WithOptionalContext(in FilterContext context) => true;

        [FilterFunction]
        private static bool PrivateFunction(in FilterContext context) => true;

        [FilterFunction]
        public static int WrongReturnType(in FilterContext context) => 0;

        [FilterFunction]
        public static bool NoContext() => true;

        [FilterFunction]
        public static bool Generic<T>(in FilterContext context) => true;

        [FilterFunction]
        public static bool RefParameter(in FilterContext context, ref int value) => value > 0;

        [FilterFunction("dup")]
        public static bool DuplicateFirst(in FilterContext context) => true;

        [FilterFunction("dup")]
        public static bool DuplicateSecond(in FilterContext context) => true;
    }

    /// <summary>Общий стенд: реестр с функциями тестовой сборки и известными событиями.</summary>
    internal static class FilterTestHost
    {
        private static FilterRegistry? _registry;

        public static FilterRegistry Registry => _registry ??= CreateRegistry();

        public static FilterProgram Compile(string source) => FilterCompiler.Compile(source, Registry);

        public static FilterProgram Compile(string source, ILogger? logger) => FilterCompiler.Compile(source, Registry, logger);

        public static bool Pass(string source, FilterContext context) => Compile(source).Evaluate(context);

        public static FilterContext ForEvent(int value)
            => FilterContext.FromEvent(typeof(TestEvent), new TestEvent(value), new TestScope { Day = 1 });

        public static FilterContext ForScope(int day, string? tag = null)
            => FilterContext.FromScope(new TestScope { Day = day, Tag = tag });

        private static FilterRegistry CreateRegistry()
        {
            var registry = new FilterRegistry();
            _ = registry.Scan(typeof(FilterTestHost).Assembly);
            registry.AddEventType(typeof(TestEvent), "Test/Event");
            registry.AddEventType(typeof(OtherTestEvent), "Test/OtherEvent");
            return registry;
        }
    }
}
