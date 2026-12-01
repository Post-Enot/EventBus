#nullable enable

using System;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Встроенная функция <c>all(...)</c>: истина, когда истинны все аргументы.</summary>
    internal sealed class FilterAllTarget : IFilterCallTarget
    {
        public static readonly FilterAllTarget Instance = new();

        private FilterAllTarget()
        {
        }

        public FilterValueKind ResultKind => FilterValueKind.Bool;

        public FilterValue Invoke(in FilterContext context, FilterValue[] arguments)
        {
            for (int i = 0; i < arguments.Length; i += 1)
            {
                if (!arguments[i].AsBool())
                {
                    return FilterValue.False;
                }
            }
            return FilterValue.True;
        }
    }

    /// <summary>Встроенная функция <c>any(...)</c>: истина, когда истинен хотя бы один аргумент.</summary>
    internal sealed class FilterAnyTarget : IFilterCallTarget
    {
        public static readonly FilterAnyTarget Instance = new();

        private FilterAnyTarget()
        {
        }

        public FilterValueKind ResultKind => FilterValueKind.Bool;

        public FilterValue Invoke(in FilterContext context, FilterValue[] arguments)
        {
            for (int i = 0; i < arguments.Length; i += 1)
            {
                if (arguments[i].AsBool())
                {
                    return FilterValue.True;
                }
            }
            return FilterValue.False;
        }
    }

    /// <summary>Встроенная функция <c>none(...)</c>: истина, когда ни один аргумент не истинен.</summary>
    internal sealed class FilterNoneTarget : IFilterCallTarget
    {
        public static readonly FilterNoneTarget Instance = new();

        private FilterNoneTarget()
        {
        }

        public FilterValueKind ResultKind => FilterValueKind.Bool;

        public FilterValue Invoke(in FilterContext context, FilterValue[] arguments)
        {
            for (int i = 0; i < arguments.Length; i += 1)
            {
                if (arguments[i].AsBool())
                {
                    return FilterValue.False;
                }
            }
            return FilterValue.True;
        }
    }

    /// <summary>Встроенная функция <c>not(x)</c>.</summary>
    internal sealed class FilterNotTarget : IFilterCallTarget
    {
        public static readonly FilterNotTarget Instance = new();

        private FilterNotTarget()
        {
        }

        public FilterValueKind ResultKind => FilterValueKind.Bool;

        public FilterValue Invoke(in FilterContext context, FilterValue[] arguments)
            => FilterValue.FromBool(!arguments[0].AsBool());
    }

    /// <summary>Встроенная функция <c>event_is('Имя')</c>: сравнение типа события, разрешённое на этапе компиляции.</summary>
    internal sealed class FilterEventIsTarget : IFilterCallTarget
    {
        private readonly Type _eventType;

        public FilterEventIsTarget(Type eventType) => _eventType = eventType;

        public FilterValueKind ResultKind => FilterValueKind.Bool;

        public FilterValue Invoke(in FilterContext context, FilterValue[] arguments)
            => FilterValue.FromBool(context.EventType == _eventType);
    }

    /// <summary>Встроенная функция <c>event_name()</c>: короткое имя текущего события.</summary>
    internal sealed class FilterEventNameTarget : IFilterCallTarget
    {
        public static readonly FilterEventNameTarget Instance = new();

        private FilterEventNameTarget()
        {
        }

        public FilterValueKind ResultKind => FilterValueKind.String;

        public FilterValue Invoke(in FilterContext context, FilterValue[] arguments)
            => FilterValue.FromString(context.EventType?.Name ?? string.Empty);
    }

    /// <summary>
    /// Вызов пользовательской функции через <see cref="FilterMethodInfo"/>.
    /// Исключение внутри функции логируется один раз, функция помечается сломанной и возвращает ложь.
    /// </summary>
    internal sealed class FilterMethodCallTarget : IFilterCallTarget
    {
        private readonly FilterMethodInfo _method;
        private readonly ILogger? _logger;
        private bool _isBroken;

        public FilterMethodCallTarget(FilterMethodInfo method, ILogger? logger)
        {
            _method = method;
            _logger = logger;
        }

        public FilterValueKind ResultKind => FilterValueKind.Bool;

        public FilterValue Invoke(in FilterContext context, FilterValue[] arguments)
        {
            if (_isBroken)
            {
                return FilterValue.False;
            }

            try
            {
                return _method.Invoke(context, arguments);
            }
            catch (Exception exception)
            {
                _isBroken = true;
                _logger?.LogException(exception);
                return FilterValue.False;
            }
        }
    }
}
