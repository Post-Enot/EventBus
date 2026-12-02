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
        private FilterValidator(FilterRegistry registry, FilterDiagnostics diagnostics)
        {
            _registry = registry;
            _diagnostics = diagnostics;
        }

        private readonly FilterRegistry _registry;
        private readonly FilterDiagnostics _diagnostics;

        public static IReadOnlyList<FilterDiagnostic> Validate(string? source, FilterRegistry registry)
        {
            if (registry == null)
            {
                throw new ArgumentNullException(nameof(registry));
            }

            FilterDiagnostics diagnostics = new();
            string text = source ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text))
            {
                diagnostics.Error(
                    FilterDiagnosticCodes.EmptyExpression,
                    "The expression is empty: at least one function call is required.",
                    0,
                    text.Length);
                return diagnostics.Items;
            }

            List<FilterToken> tokens = FilterTokenizer.Tokenize(text, diagnostics);
            FilterCallAst? root = FilterParser.Parse(tokens, diagnostics);
            if ((root != null) && !diagnostics.HasErrors)
            {
                FilterValidator validator = new(registry, diagnostics);
                Type? type = validator.Walk(root);
                if ((type != null) && (type != typeof(bool)))
                {
                    diagnostics.Error(
                        FilterDiagnosticCodes.ExpectedBool,
                        $"The expression returns {type.Name}, but must be boolean.",
                        root.Start,
                        root.Length);
                }
            }
            return diagnostics.Items;
        }

        private Type? Walk(FilterCallAst call) => call.Name switch
            {
                "all" or "any" or "none" => WalkVariadic(call),
                "not" => WalkNot(call),
                "if" => WalkIf(call),
                _ => WalkMethod(call),
            };

        private Type? WalkIf(FilterCallAst call)
        {
            if ((call.Arguments.Count < 2) || (call.Arguments.Count > 3))
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ArityMismatch,
                    $"'{call.Name}' expects 2 or 3 arguments, got {call.Arguments.Count}.",
                    call.Start,
                    call.Length);
                return null;
            }

            Type? conditionType = WalkArgument(call, 0);
            if (conditionType == null)
            {
                return null;
            }
            if (conditionType != typeof(bool))
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ExpectedBool,
                    $"'if' expects a boolean condition, got {conditionType.Name}.",
                    call.Start,
                    call.Length);
                return null;
            }

            Type? thenType = WalkArgument(call, 1);
            if (thenType == null)
            {
                return null;
            }
            if (call.Arguments.Count == 2)
            {
                if (thenType != typeof(bool))
                {
                    _diagnostics.Error(
                        FilterDiagnosticCodes.ExpectedBool,
                        $"'if' without an else branch needs a boolean action, got {thenType.Name}: "
                        + "add a third argument to return a value.",
                        call.Start,
                        call.Length);
                    return null;
                }
                return typeof(bool);
            }

            Type? elseType = WalkArgument(call, 2);
            if (elseType == null)
            {
                return null;
            }
            Type? unifiedType = FilterArgumentConversions.UnifyTypes(thenType, elseType);
            if (unifiedType == null)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ArgumentType,
                    $"Branches of 'if' have incompatible types: {thenType.Name} and {elseType.Name}.",
                    call.Start,
                    call.Length);
                return null;
            }
            return unifiedType;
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
                        $"Argument {i + 1} of '{call.Name}' must be boolean, got {type.Name}.",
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
                    $"'not' expects exactly 1 argument, got {call.Arguments.Count}.",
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
                    $"'not' expects a boolean value, got {type.Name}.",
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
                string message = $"Unknown function '{call.Name}'.";
                string? suggestion = FilterNaming.Suggest(call.Name, _registry.FunctionNames);
                if (suggestion != null)
                {
                    message += $" Did you mean '{suggestion}'?";
                }
                _diagnostics.Error(FilterDiagnosticCodes.UnknownFunction, message, call.Start, call.Length);
                return null;
            }

            Type[] argumentTypes = new Type[call.Arguments.Count];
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
                    $"Function '{call.Name}': {resolution.Error}",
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
