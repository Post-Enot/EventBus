#nullable enable

using System;
using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Проверка выражения без привязки к конкретному контексту: синтаксис, имена, арность,
    /// совместимость типов аргументов и логический корень. Используется редактором.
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
                var validator = new FilterValidator(registry, diagnostics);
                Type? type = validator.Walk(root);
                if ((type != null) && (type != typeof(bool)))
                {
                    diagnostics.Error(
                        FilterDiagnosticCodes.ExpectedBool,
                        $"Выражение возвращает {type.Name}, а должно быть логическим.",
                        root.Start,
                        root.Length);
                }
            }
            return diagnostics.Items;
        }

        private Type? Walk(FilterCallAst call)
        {
            switch (call.Name)
            {
                case "all":
                case "any":
                case "none":
                    return WalkVariadic(call);
                case "not":
                    return WalkNot(call);
                default:
                    return WalkMethod(call);
            }
        }

        private Type? WalkVariadic(FilterCallAst call)
        {
            for (int i = 0; i < call.Arguments.Count; i += 1)
            {
                Type? type = WalkArgument(call, i);
                if (type == null)
                {
                    return null;
                }
                if (type != typeof(bool))
                {
                    _diagnostics.Error(
                        FilterDiagnosticCodes.ExpectedBool,
                        $"Аргумент {i + 1} функции '{call.Name}' должен быть логическим, получен {type.Name}.",
                        call.Start,
                        call.Length);
                    return null;
                }
            }
            return typeof(bool);
        }

        private Type? WalkNot(FilterCallAst call)
        {
            if (call.Arguments.Count != 1)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ArityMismatch,
                    $"'not' ждёт ровно 1 аргумент, передано {call.Arguments.Count}.",
                    call.Start,
                    call.Length);
                return null;
            }

            Type? type = WalkArgument(call, 0);
            if (type == null)
            {
                return null;
            }
            if (type != typeof(bool))
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ExpectedBool,
                    $"'not' ждёт логическое значение, получен {type.Name}.",
                    call.Start,
                    call.Length);
                return null;
            }
            return typeof(bool);
        }

        private Type? WalkMethod(FilterCallAst call)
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

            var argumentTypes = new Type[call.Arguments.Count];
            for (int i = 0; i < call.Arguments.Count; i += 1)
            {
                Type? type = WalkArgument(call, i);
                if (type == null)
                {
                    return null;
                }
                argumentTypes[i] = type;
            }

            FilterOverloadResolver.Result resolution = FilterOverloadResolver.Resolve(
                candidates,
                argumentTypes,
                contextType: null);
            if (resolution.Method == null)
            {
                _diagnostics.Error(
                    resolution.IsArityMismatch
                        ? FilterDiagnosticCodes.ArityMismatch
                        : FilterDiagnosticCodes.ArgumentType,
                    $"Функция '{call.Name}': {resolution.Error}",
                    call.Start,
                    call.Length);
                return null;
            }
            return resolution.Method.ReturnType;
        }

        private Type? WalkArgument(FilterCallAst call, int index)
        {
            FilterArgumentAst argument = call.Arguments[index];
            return argument.IsCall
                ? Walk(argument.Call!)
                : FilterArgumentConversions.GetLiteralType(argument.Literal.Kind);
        }
    }
}
