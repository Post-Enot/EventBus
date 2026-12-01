#nullable enable

using System;
using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Проверка выражения без привязки к конкретному контексту: синтаксис, имена функций,
    /// арность и приводимость литералов. Используется редактором, чтобы показывать ошибки
    /// до запуска и не зависеть от типа события.
    /// </summary>
    internal sealed class FilterValidator
    {
        private readonly FilterRegistry _registry;
        private readonly FilterDiagnostics _diagnostics;

        private FilterValidator(FilterRegistry registry, FilterDiagnostics diagnostics)
        {
            _registry = registry;
            _diagnostics = diagnostics;
        }

        public static IReadOnlyList<FilterDiagnostic> Validate(string? source, FilterRegistry registry)
        {
            if (registry == null)
            {
                throw new ArgumentNullException(nameof(registry));
            }

            var diagnostics = new FilterDiagnostics();
            string text = source ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text))
            {
                diagnostics.Error(
                    FilterDiagnosticCodes.EmptyExpression,
                    "Выражение пустое: нужна хотя бы одна функция.",
                    0,
                    text.Length);
                return diagnostics.Items;
            }

            List<FilterToken> tokens = FilterTokenizer.Tokenize(text, diagnostics);
            FilterCallAst? root = FilterParser.Parse(tokens, diagnostics);
            if ((root != null) && !diagnostics.HasErrors)
            {
                new FilterValidator(registry, diagnostics).Walk(root);
            }
            return diagnostics.Items;
        }

        private void Walk(FilterCallAst call)
        {
            switch (call.Name)
            {
                case "all":
                case "any":
                case "none":
                    WalkBoolArguments(call);
                    return;
                case "not":
                    WalkNot(call);
                    return;
                default:
                    WalkMethod(call);
                    return;
            }
        }

        private void WalkBoolArguments(FilterCallAst call)
        {
            for (int i = 0; i < call.Arguments.Count; i += 1)
            {
                FilterArgumentAst argument = call.Arguments[i];
                if (argument.IsCall)
                {
                    Walk(argument.Call!);
                    continue;
                }
                if (argument.Literal.Kind != FilterLiteralKind.Bool)
                {
                    _diagnostics.Error(
                        FilterDiagnosticCodes.ExpectedBool,
                        $"Аргумент {i + 1} функции '{call.Name}' должен быть логическим.",
                        call.Start,
                        call.Length);
                }
            }
        }

        private void WalkNot(FilterCallAst call)
        {
            if (call.Arguments.Count != 1)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ArityMismatch,
                    $"'{call.Name}' ждёт ровно 1 аргумент, передано {call.Arguments.Count}.",
                    call.Start,
                    call.Length);
                return;
            }

            FilterArgumentAst argument = call.Arguments[0];
            if (argument.IsCall)
            {
                Walk(argument.Call!);
                return;
            }
            if (argument.Literal.Kind != FilterLiteralKind.Bool)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ExpectedBool,
                    "Аргумент 'not' должен быть логическим.",
                    call.Start,
                    call.Length);
            }
        }

        private void WalkMethod(FilterCallAst call)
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
                return;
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
                    $"Функция '{call.Name}' не принимает {call.Arguments.Count} аргумент(ов).",
                    call.Start,
                    call.Length);
                return;
            }

            string? error = null;
            for (int c = 0; c < byArity.Count; c += 1)
            {
                FilterMethodInfo candidate = byArity[c];
                bool matches = true;
                for (int i = 0; i < call.Arguments.Count; i += 1)
                {
                    FilterArgumentAst argument = call.Arguments[i];
                    if (argument.IsCall)
                    {
                        matches = false;
                        error = $"Аргумент {i + 1} функции '{call.Name}' должен быть литералом: "
                            + "комбинировать предикаты умеют только all/any/none/not.";
                        break;
                    }
                    if (!argument.Literal.TryConvertTo(candidate.ParameterTypes[i], out _))
                    {
                        matches = false;
                        error = $"Аргумент {i + 1} функции '{call.Name}': литерал {argument.Literal.Kind} "
                            + $"не приводится к {candidate.ParameterTypes[i].Name}.";
                        break;
                    }
                }
                if (matches)
                {
                    return;
                }
            }

            _diagnostics.Error(
                FilterDiagnosticCodes.ArgumentType,
                error ?? $"Не удалось подобрать перегрузку '{call.Name}' под литералы.",
                call.Start,
                call.Length);
        }
    }
}
