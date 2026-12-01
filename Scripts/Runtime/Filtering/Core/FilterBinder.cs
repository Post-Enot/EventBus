#nullable enable

using System;
using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Связывает разобранное выражение с реестром для конкретного типа контекста:
    /// разрешает имена, проверяет арность и типы литералов, собирает предикат.
    /// </summary>
    /// <remarks>
    /// Пользовательские функции принимают только литералы; комбинируют предикаты
    /// встроенные <c>all</c>, <c>any</c>, <c>none</c>, <c>not</c>.
    /// </remarks>
    internal sealed class FilterBinder<TContext>
        where TContext : IFilterContext
    {
        private enum VariadicKind
        {
            All,
            Any,
            None
        }

        private readonly FilterRegistry _registry;
        private readonly FilterDiagnostics _diagnostics;
        private readonly ILogger? _logger;

        public FilterBinder(FilterRegistry registry, FilterDiagnostics diagnostics, ILogger? logger)
        {
            _registry = registry;
            _diagnostics = diagnostics;
            _logger = logger;
        }

        /// <summary>Для этого контекста нашлась хотя бы одна подходящая функция на каждый вызов.</summary>
        public bool IsApplicable { get; private set; } = true;

        public Func<TContext, bool>? Bind(FilterCallAst root) => BindCall(root);

        private Func<TContext, bool>? BindCall(FilterCallAst call)
        {
            switch (call.Name)
            {
                case "all":
                    return BindVariadic(call, VariadicKind.All);
                case "any":
                    return BindVariadic(call, VariadicKind.Any);
                case "none":
                    return BindVariadic(call, VariadicKind.None);
                case "not":
                    return BindNot(call);
                default:
                    return BindMethod(call);
            }
        }

        private Func<TContext, bool>? BindVariadic(FilterCallAst call, VariadicKind kind)
        {
            var children = new List<Func<TContext, bool>>(call.Arguments.Count);
            for (int i = 0; i < call.Arguments.Count; i += 1)
            {
                Func<TContext, bool>? child = BindBoolArgument(call, call.Arguments[i], i);
                if (child == null)
                {
                    return null;
                }
                children.Add(child);
            }

            Func<TContext, bool>[] predicates = children.ToArray();
            return kind switch
            {
                VariadicKind.All => context =>
                {
                    for (int i = 0; i < predicates.Length; i += 1)
                    {
                        if (!predicates[i](context))
                        {
                            return false;
                        }
                    }
                    return true;
                },
                VariadicKind.Any => context =>
                {
                    for (int i = 0; i < predicates.Length; i += 1)
                    {
                        if (predicates[i](context))
                        {
                            return true;
                        }
                    }
                    return false;
                },
                _ => context =>
                {
                    for (int i = 0; i < predicates.Length; i += 1)
                    {
                        if (predicates[i](context))
                        {
                            return false;
                        }
                    }
                    return true;
                }
            };
        }

        private Func<TContext, bool>? BindBoolArgument(FilterCallAst call, FilterArgumentAst argument, int index)
        {
            if (argument.IsCall)
            {
                return BindCall(argument.Call!);
            }
            if (argument.Literal.Kind != FilterLiteralKind.Bool)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ExpectedBool,
                    $"Аргумент {index + 1} функции '{call.Name}' должен быть логическим.",
                    call.Start,
                    call.Length);
                return null;
            }

            bool value = argument.Literal.AsBool();
            return _ => value;
        }

        private Func<TContext, bool>? BindNot(FilterCallAst call)
        {
            if (call.Arguments.Count != 1)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ArityMismatch,
                    $"'{call.Name}' ждёт ровно 1 аргумент, передано {call.Arguments.Count}.",
                    call.Start,
                    call.Length);
                return null;
            }

            Func<TContext, bool>? child = BindBoolArgument(call, call.Arguments[0], 0);
            return child == null ? null : context => !child(context);
        }

        private Func<TContext, bool>? BindMethod(FilterCallAst call)
        {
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
                return null;
            }

            var byArity = new List<FilterMethodInfo>();
            for (int i = 0; i < candidates.Count; i += 1)
            {
                if (candidates[i].ArgumentCount == call.Arguments.Count)
                {
                    byArity.Add(candidates[i]);
                }
            }
            if (byArity.Count == 0)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ArityMismatch,
                    DescribeArity(call.Name, call.Arguments.Count, candidates),
                    call.Start,
                    call.Length);
                return null;
            }

            FilterMethodInfo? best = null;
            int bestScore = -1;
            bool contextApplicable = false;
            string? conversionError = null;

            for (int i = 0; i < byArity.Count; i += 1)
            {
                FilterMethodInfo candidate = byArity[i];
                int contextRank = ContextRank(candidate.ContextType);
                if (contextRank < 0)
                {
                    continue;
                }
                contextApplicable = true;
                if (!TryConvertArguments(candidate, call, out _, out string? error))
                {
                    conversionError ??= error;
                    continue;
                }

                int score = (contextRank * 100) + CountExactMatches(candidate, call);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            if (best == null)
            {
                if (!contextApplicable)
                {
                    IsApplicable = false;
                    return null;
                }
                _diagnostics.Error(
                    FilterDiagnosticCodes.ArgumentType,
                    conversionError ?? $"Не удалось подобрать перегрузку '{call.Name}' под литералы.",
                    call.Start,
                    call.Length);
                return null;
            }

            _ = TryConvertArguments(best, call, out object?[] converted, out _);
            Func<TContext, bool>? predicate = FilterInvokerFactory.Create<TContext>(best, converted, _logger);
            if (predicate == null)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.InvalidFunctionSignature,
                    $"Не удалось связать вызов '{best.SignatureWithContext}'.",
                    call.Start,
                    call.Length);
                return null;
            }
            return predicate;
        }

        private static int ContextRank(Type? contextType)
        {
            if (contextType == null)
            {
                return 1;
            }
            if (contextType == typeof(TContext))
            {
                return 3;
            }
            return contextType.IsAssignableFrom(typeof(TContext)) ? 2 : -1;
        }

        private static int CountExactMatches(FilterMethodInfo method, FilterCallAst call)
        {
            int count = 0;
            for (int i = 0; i < call.Arguments.Count; i += 1)
            {
                FilterArgumentAst argument = call.Arguments[i];
                if (!argument.IsCall && IsExactMatch(argument.Literal.Kind, method.ParameterTypes[i]))
                {
                    count += 1;
                }
            }
            return count;
        }

        private static bool IsExactMatch(FilterLiteralKind kind, Type parameterType) => kind switch
        {
            FilterLiteralKind.Bool => parameterType == typeof(bool),
            FilterLiteralKind.Int => parameterType == typeof(int),
            FilterLiteralKind.UInt => parameterType == typeof(uint),
            FilterLiteralKind.Long => parameterType == typeof(long),
            FilterLiteralKind.ULong => parameterType == typeof(ulong),
            FilterLiteralKind.Float => parameterType == typeof(float),
            FilterLiteralKind.Double => parameterType == typeof(double),
            FilterLiteralKind.String => parameterType == typeof(string),
            FilterLiteralKind.Char => parameterType == typeof(char),
            _ => false
        };

        private static bool TryConvertArguments(
            FilterMethodInfo method,
            FilterCallAst call,
            out object?[] converted,
            out string? error)
        {
            converted = new object?[method.ArgumentCount];
            error = null;
            for (int i = 0; i < call.Arguments.Count; i += 1)
            {
                FilterArgumentAst argument = call.Arguments[i];
                if (argument.IsCall)
                {
                    error = $"Аргумент {i + 1} функции '{call.Name}' должен быть литералом: "
                        + "комбинировать предикаты умеют только all/any/none/not.";
                    return false;
                }

                Type parameterType = method.ParameterTypes[i];
                if (!argument.Literal.TryConvertTo(parameterType, out object? value))
                {
                    error = $"Аргумент {i + 1} функции '{call.Name}': литерал {argument.Literal.Kind} "
                        + $"не приводится к {parameterType.Name}.";
                    return false;
                }
                converted[i] = value;
            }
            return true;
        }

        private static string DescribeArity(string name, int argumentCount, IReadOnlyList<FilterMethodInfo> candidates)
        {
            var arities = new List<string>(candidates.Count);
            for (int i = 0; i < candidates.Count; i += 1)
            {
                string arity = candidates[i].ArgumentCount.ToString();
                if (!arities.Contains(arity))
                {
                    arities.Add(arity);
                }
            }
            return $"Функция '{name}' не принимает {argumentCount} аргумент(ов). Доступные варианты: {string.Join(", ", arities)}.";
        }
    }
}
