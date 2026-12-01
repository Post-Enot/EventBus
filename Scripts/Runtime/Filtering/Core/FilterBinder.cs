#nullable enable

using System;
using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Разрешает имена функций и проверяет типы аргументов после разбора.
    /// Ключевое правило: <c>event</c> — не значение, а маркер первого аргумента функции с контекстом.
    /// </summary>
    internal sealed class FilterBinder
    {
        private readonly FilterRegistry _registry;
        private readonly FilterDiagnostics _diagnostics;
        private readonly ILogger? _logger;

        public FilterBinder(FilterRegistry registry, FilterDiagnostics diagnostics, ILogger? logger)
        {
            _registry = registry;
            _diagnostics = diagnostics;
            _logger = logger;
        }

        /// <summary>В выражении используется <c>event</c> — без контекста события фильтр не сработает.</summary>
        public bool RequiresEvent { get; private set; }

        public FilterNode? Bind(FilterNode root)
        {
            if (!TryBind(root))
            {
                return null;
            }
            if (GetKind(root) != FilterValueKind.Bool)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ExpectedBool,
                    "Выражение должно быть логическим: результатом функции или сравнением.",
                    0,
                    0);
                return null;
            }
            return _diagnostics.HasErrors ? null : root;
        }

        private bool TryBind(FilterNode node)
        {
            switch (node)
            {
                case FilterLiteralNode:
                    return true;
                case FilterEventNode:
                    _diagnostics.Error(
                        FilterDiagnosticCodes.InvalidEventUsage,
                        "'event' допустим только первым аргументом функции: is_book(event).",
                        0,
                        0);
                    return false;
                case FilterNotNode not:
                    return TryBindNot(not);
                case FilterBinaryNode binary:
                    return TryBindBinary(binary);
                case FilterCallNode call:
                    return TryBindCall(call);
                default:
                    return false;
            }
        }

        private bool TryBindNot(FilterNotNode node)
        {
            if (!TryBind(node.Operand))
            {
                return false;
            }
            return RequireBool(node.Operand, "оператор '!'");
        }

        private bool TryBindBinary(FilterBinaryNode node)
        {
            if (!TryBind(node.Left) || !TryBind(node.Right))
            {
                return false;
            }

            FilterValueKind left = GetKind(node.Left);
            FilterValueKind right = GetKind(node.Right);
            switch (node.Operator)
            {
                case FilterBinaryOperator.And:
                case FilterBinaryOperator.Or:
                    return RequireBool(node.Left, "логический оператор")
                        && RequireBool(node.Right, "логический оператор");
                case FilterBinaryOperator.Equal:
                case FilterBinaryOperator.NotEqual:
                    if (!AreComparable(left, right))
                    {
                        _diagnostics.Error(
                            FilterDiagnosticCodes.ArgumentType,
                            $"Нельзя сравнить {Describe(left)} и {Describe(right)}.",
                            0,
                            0);
                        return false;
                    }
                    return true;
                default:
                    if (!IsNumber(left) || !IsNumber(right))
                    {
                        _diagnostics.Error(
                            FilterDiagnosticCodes.ArgumentType,
                            "Сравнение порядка требует чисел с обеих сторон.",
                            0,
                            0);
                        return false;
                    }
                    return true;
            }
        }

        private bool TryBindCall(FilterCallNode call)
        {
            bool explicitEvent = (call.Arguments.Count > 0) && call.Arguments[0] is FilterEventNode;
            if (explicitEvent)
            {
                RequiresEvent = true;
            }

            if (IsBuiltinName(call.Name))
            {
                if (explicitEvent)
                {
                    _diagnostics.Error(
                        FilterDiagnosticCodes.InvalidEventUsage,
                        $"'{call.Name}' не принимает 'event': контекст подставляется автоматически.",
                        call.Start,
                        call.Length);
                    return false;
                }
                return BindBuiltin(call);
            }

            IReadOnlyList<FilterMethodInfo> candidates = _registry.GetMethods(call.Name);
            if (candidates.Count == 0)
            {
                string message = $"Неизвестная функция '{call.Name}'.";
                string? suggestion = FilterNaming.Suggest(call.Name, _registry.FunctionNames);
                if (suggestion != null)
                {
                    message += $" Возможно, вы имели в виду '{suggestion}'.";
                }
                _diagnostics.Error(FilterDiagnosticCodes.UnknownFunction, message, call.Start, call.Length);
                return false;
            }

            int valueCount = explicitEvent ? call.Arguments.Count - 1 : call.Arguments.Count;
            FilterMethodInfo? match = null;
            for (int i = 0; i < candidates.Count; i += 1)
            {
                if (candidates[i].ArgumentCount != valueCount)
                {
                    continue;
                }
                if (match != null)
                {
                    _diagnostics.Error(
                        FilterDiagnosticCodes.AmbiguousFunction,
                        $"Функция '{call.Name}' с {valueCount} аргумент(ами) объявлена несколько раз.",
                        call.Start,
                        call.Length);
                    return false;
                }
                match = candidates[i];
            }

            if (match == null)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ArityMismatch,
                    DescribeArity(call.Name, valueCount, candidates),
                    call.Start,
                    call.Length);
                return false;
            }

            if (explicitEvent)
            {
                call.RemoveFirstArgument();
            }

            for (int i = 0; i < valueCount; i += 1)
            {
                FilterNode argument = call.Arguments[i];
                if (argument is FilterEventNode)
                {
                    _diagnostics.Error(
                        FilterDiagnosticCodes.InvalidEventUsage,
                        "'event' можно передать только первым аргументом.",
                        call.Start,
                        call.Length);
                    return false;
                }
                if (!TryBind(argument))
                {
                    return false;
                }
                FilterValueKind kind = GetKind(argument);
                Type parameterType = match.ParameterTypes[i];
                if (!IsKindAssignable(kind, parameterType))
                {
                    _diagnostics.Error(
                        FilterDiagnosticCodes.ArgumentType,
                        $"Аргумент {i + 1} функции '{call.Name}': ожидался {parameterType.Name}, "
                        + $"передан {Describe(kind)}.",
                        call.Start,
                        call.Length);
                    return false;
                }
            }

            call.Target = new FilterMethodCallTarget(match, _logger);
            call.ArgumentBuffer = new FilterValue[valueCount];
            return true;
        }

        private bool BindBuiltin(FilterCallNode call)
        {
            switch (call.Name)
            {
                case "all":
                    return BindVariadic(call, FilterAllTarget.Instance, requireAtLeastOne: false);
                case "any":
                    return BindVariadic(call, FilterAnyTarget.Instance, requireAtLeastOne: false);
                case "none":
                    return BindVariadic(call, FilterNoneTarget.Instance, requireAtLeastOne: false);
                case "not":
                    return BindNot(call);
                case "event_is":
                    return BindEventIs(call);
                case "event_name":
                    return BindEventName(call);
                default:
                    return false;
            }
        }

        private bool BindVariadic(FilterCallNode call, IFilterCallTarget target, bool requireAtLeastOne)
        {
            if (requireAtLeastOne && (call.Arguments.Count == 0))
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ArityMismatch,
                    $"'{call.Name}' ждёт хотя бы один аргумент.",
                    call.Start,
                    call.Length);
                return false;
            }

            for (int i = 0; i < call.Arguments.Count; i += 1)
            {
                FilterNode argument = call.Arguments[i];
                if (argument is FilterEventNode)
                {
                    _diagnostics.Error(
                        FilterDiagnosticCodes.InvalidEventUsage,
                        "'event' передаётся только в предметные функции, не в all/any/none.",
                        call.Start,
                        call.Length);
                    return false;
                }
                if (!TryBind(argument) || !RequireBool(argument, $"аргумент {i + 1} '{call.Name}'"))
                {
                    return false;
                }
            }

            call.Target = target;
            call.ArgumentBuffer = new FilterValue[call.Arguments.Count];
            return true;
        }

        private bool BindNot(FilterCallNode call)
        {
            if (call.Arguments.Count != 1)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ArityMismatch,
                    $"'{call.Name}' ждёт ровно 1 аргумент, передано {call.Arguments.Count}.",
                    call.Start,
                    call.Length);
                return false;
            }
            if (!TryBind(call.Arguments[0]) || !RequireBool(call.Arguments[0], "not"))
            {
                return false;
            }
            call.Target = FilterNotTarget.Instance;
            call.ArgumentBuffer = new FilterValue[1];
            return true;
        }

        private bool BindEventIs(FilterCallNode call)
        {
            if (call.Arguments.Count != 1)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ArityMismatch,
                    "event_is ждёт одно строковое имя события: event_is('Gameplay/ItemTaken').",
                    call.Start,
                    call.Length);
                return false;
            }

            if ((call.Arguments[0] is not FilterLiteralNode literal)
                || (literal.Value.Kind != FilterValueKind.String))
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ArgumentType,
                    "event_is ждёт строковый литерал с именем события.",
                    call.Start,
                    call.Length);
                return false;
            }

            string name = literal.Value.AsString();
            IReadOnlyList<Type> events = _registry.GetEventTypes(name);
            if (events.Count == 0)
            {
                var known = new List<string>(_registry.EventTypes.Count);
                for (int i = 0; i < _registry.EventTypes.Count; i += 1)
                {
                    known.Add(_registry.GetEventName(_registry.EventTypes[i]));
                }
                string message = $"Неизвестное событие '{name}'.";
                string? suggestion = FilterNaming.Suggest(name, known);
                if (suggestion != null)
                {
                    message += $" Возможно, вы имели в виду '{suggestion}'.";
                }
                _diagnostics.Error(FilterDiagnosticCodes.UnknownEvent, message, call.Start, call.Length);
                return false;
            }
            if (events.Count > 1)
            {
                var names = new List<string>(events.Count);
                for (int i = 0; i < events.Count; i += 1)
                {
                    names.Add(events[i].FullName ?? events[i].Name);
                }
                _diagnostics.Error(
                    FilterDiagnosticCodes.AmbiguousEvent,
                    $"Имя '{name}' подходит нескольким событиям: {string.Join(", ", names)}. "
                    + "Укажите полное имя.",
                    call.Start,
                    call.Length);
                return false;
            }

            RequiresEvent = true;
            call.ClearArguments();
            call.Target = new FilterEventIsTarget(events[0]);
            call.ArgumentBuffer = Array.Empty<FilterValue>();
            return true;
        }

        private bool BindEventName(FilterCallNode call)
        {
            if (call.Arguments.Count != 0)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ArityMismatch,
                    "event_name не принимает аргументов.",
                    call.Start,
                    call.Length);
                return false;
            }
            RequiresEvent = true;
            call.Target = FilterEventNameTarget.Instance;
            call.ArgumentBuffer = Array.Empty<FilterValue>();
            return true;
        }

        private bool RequireBool(FilterNode node, string where)
        {
            FilterValueKind kind = GetKind(node);
            if (kind == FilterValueKind.Bool)
            {
                return true;
            }
            _diagnostics.Error(
                FilterDiagnosticCodes.ExpectedBool,
                $"Ожидалось логическое значение в {where}, получено {Describe(kind)}.",
                0,
                0);
            return false;
        }

        private static FilterValueKind GetKind(FilterNode node) => node switch
        {
            FilterLiteralNode literal => literal.Value.Kind,
            FilterCallNode call => call.Target?.ResultKind ?? FilterValueKind.Null,
            FilterNotNode => FilterValueKind.Bool,
            FilterBinaryNode => FilterValueKind.Bool,
            _ => FilterValueKind.Null
        };

        private static bool IsNumber(FilterValueKind kind)
            => (kind == FilterValueKind.Int) || (kind == FilterValueKind.Float);

        private static bool AreComparable(FilterValueKind left, FilterValueKind right)
        {
            if (left == right)
            {
                return left != FilterValueKind.Null;
            }
            return IsNumber(left) && IsNumber(right);
        }

        private static bool IsKindAssignable(FilterValueKind kind, Type parameterType)
        {
            if (parameterType == typeof(bool))
            {
                return kind == FilterValueKind.Bool;
            }
            if (parameterType == typeof(string))
            {
                return kind == FilterValueKind.String;
            }
            if (parameterType == typeof(int))
            {
                return kind == FilterValueKind.Int;
            }
            if (parameterType == typeof(long))
            {
                return kind == FilterValueKind.Int;
            }
            if ((parameterType == typeof(float)) || (parameterType == typeof(double)))
            {
                return IsNumber(kind);
            }
            if (parameterType.IsEnum)
            {
                return (kind == FilterValueKind.String) || (kind == FilterValueKind.Int);
            }
            if (!parameterType.IsValueType)
            {
                return (kind == FilterValueKind.Object) || (kind == FilterValueKind.Null)
                    || (kind == FilterValueKind.String);
            }
            return false;
        }

        private static string Describe(FilterValueKind kind) => kind switch
        {
            FilterValueKind.Null => "пустое значение",
            FilterValueKind.Bool => "bool",
            FilterValueKind.Int => "целое",
            FilterValueKind.Float => "дробное",
            FilterValueKind.String => "строка",
            FilterValueKind.Object => "объект",
            _ => kind.ToString()
        };

        private static string DescribeArity(
            string name,
            int valueCount,
            IReadOnlyList<FilterMethodInfo> candidates)
        {
            var expected = new List<string>(candidates.Count);
            for (int i = 0; i < candidates.Count; i += 1)
            {
                expected.Add(candidates[i].ArgumentCount.ToString());
            }
            string variants = string.Join(", ", expected);
            return $"Функция '{name}' не принимает {valueCount} аргумент(ов). Доступные варианты: {variants}.";
        }

        private static bool IsBuiltinName(string name)
            => (name == "all") || (name == "any") || (name == "none")
            || (name == "not") || (name == "event_is") || (name == "event_name");
    }
}
