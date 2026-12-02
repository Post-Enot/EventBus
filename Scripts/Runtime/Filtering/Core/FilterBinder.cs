#nullable enable

using System;
using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Связывает разобранное выражение с реестром для конкретного типа контекста.
    /// Узел выражения — thunk <c>Func&lt;TContext, T&gt;</c>, поэтому аргументом функции
    /// может быть и литерал, и другой вызов любого поддерживаемого типа.
    /// </summary>
    internal sealed class FilterBinder<TContext> where TContext : IFilterContext
    {
        #region Inner
        private enum VariadicKind
        {
            All,
            Any,
            None
        }

        private readonly struct BoundNode
        {
            public BoundNode(Type type, object thunk)
            {
                Type = type;
                Thunk = thunk;
            }

            public Type Type { get; }
            public object Thunk { get; }
        }
        #endregion

        public FilterBinder(FilterRegistry registry, FilterDiagnostics diagnostics, ILogger? logger)
        {
            _registry = registry;
            _diagnostics = diagnostics;
            _logger = logger;
        }

        /// <summary>Для этого контекста нашлась хотя бы одна подходящая функция на каждый вызов.</summary>
        public bool IsApplicable { get; private set; } = true;

        private readonly FilterRegistry _registry;
        private readonly FilterDiagnostics _diagnostics;
        private readonly ILogger? _logger;

        public Func<TContext, bool>? Bind(FilterCallAst root)
        {
            BoundNode? node = BindCall(root);
            if ((node == null) || _diagnostics.HasErrors)
            {
                return null;
            }
            if (node.Value.Type != typeof(bool))
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ExpectedBool,
                    "The expression must be boolean: only a function returning bool can be the root.",
                    root.Start,
                    root.Length);
                return null;
            }
            return (Func<TContext, bool>)node.Value.Thunk;
        }

        private BoundNode? BindCall(FilterCallAst call) => call.Name switch
        {
            "all" => BindVariadic(call, VariadicKind.All),
            "any" => BindVariadic(call, VariadicKind.Any),
            "none" => BindVariadic(call, VariadicKind.None),
            "not" => BindNot(call),
            "if" => BindIf(call),
            _ => BindMethod(call),
        };

        /// <summary>
        /// <c>if(condition, then[, else])</c>: вычисляется только взятая ветка, поэтому
        /// функцию с побочным эффектом можно вызывать условно. Ветки сводятся расширением
        /// так же, как аргументы функций; двухаргументная форма возвращает <c>bool</c>
        /// и означает «condition и then».
        /// </summary>
        private BoundNode? BindIf(FilterCallAst call)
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

            BoundNode? condition = BindArgument(call, 0);
            if (condition == null)
            {
                return null;
            }
            if (condition.Value.Type != typeof(bool))
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ExpectedBool,
                    $"'if' expects a boolean condition, got {condition.Value.Type.Name}.",
                    call.Start,
                    call.Length);
                return null;
            }

            BoundNode? thenBranch = BindArgument(call, 1);
            if (thenBranch == null)
            {
                return null;
            }

            Func<TContext, bool> conditionThunk = (Func<TContext, bool>)condition.Value.Thunk;
            if (call.Arguments.Count == 2)
            {
                if (thenBranch.Value.Type != typeof(bool))
                {
                    _diagnostics.Error(
                        FilterDiagnosticCodes.ExpectedBool,
                        $"'if' without an else branch needs a boolean action, got {thenBranch.Value.Type.Name}: "
                        + "add a third argument to return a value.",
                        call.Start,
                        call.Length);
                    return null;
                }

                object shortCircuit = FilterThunkFactory.CreateConditional<TContext>(
                    typeof(bool),
                    conditionThunk,
                    thenBranch.Value.Thunk,
                    null);
                return new BoundNode(typeof(bool), shortCircuit);
            }

            BoundNode? elseBranch = BindArgument(call, 2);
            if (elseBranch == null)
            {
                return null;
            }

            Type? unifiedType = FilterArgumentConversions.UnifyTypes(thenBranch.Value.Type, elseBranch.Value.Type);
            if (unifiedType == null)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ArgumentType,
                    $"Branches of 'if' have incompatible types: {thenBranch.Value.Type.Name} "
                    + $"and {elseBranch.Value.Type.Name}.",
                    call.Start,
                    call.Length);
                return null;
            }

            if (!TryWidenBranch(thenBranch.Value, unifiedType, out object thenThunk))
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ArgumentType,
                    $"The then-branch of 'if' cannot be converted to {unifiedType.Name}.",
                    call.Start,
                    call.Length);
                return null;
            }
            if (!TryWidenBranch(elseBranch.Value, unifiedType, out object elseThunk))
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ArgumentType,
                    $"The else-branch of 'if' cannot be converted to {unifiedType.Name}.",
                    call.Start,
                    call.Length);
                return null;
            }

            object conditional = FilterThunkFactory.CreateConditional<TContext>(
                unifiedType,
                conditionThunk,
                thenThunk,
                elseThunk);
            return new BoundNode(unifiedType, conditional);
        }

        private static bool TryWidenBranch(BoundNode branch, Type target, out object thunk)
        {
            if (branch.Type == target)
            {
                thunk = branch.Thunk;
                return true;
            }
            if (FilterArgumentConversions.TryWiden<TContext>(branch.Thunk, branch.Type, target, out object? widened)
                && (widened != null))
            {
                thunk = widened;
                return true;
            }
            // Значение out осмысленно только при true: при false ветка не расширяется.
            thunk = null!;
            return false;
        }

        private BoundNode? BindVariadic(FilterCallAst call, VariadicKind kind)
        {
            List<Func<TContext, bool>> children = new(call.Arguments.Count);
            for (int i = 0; i < call.Arguments.Count; i += 1)
            {
                BoundNode? node = BindArgument(call, i);
                if (node == null)
                {
                    return null;
                }
                if (node.Value.Type != typeof(bool))
                {
                    _diagnostics.Error(
                        FilterDiagnosticCodes.ExpectedBool,
                        $"Argument {i + 1} of '{call.Name}' must be boolean, "
                        + $"got {node.Value.Type.Name}.",
                        call.Start,
                        call.Length);
                    return null;
                }
                children.Add((Func<TContext, bool>)node.Value.Thunk);
            }

            Func<TContext, bool>[] predicates = children.ToArray();
            Func<TContext, bool> predicate = kind switch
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
            return new BoundNode(typeof(bool), predicate);
        }

        private BoundNode? BindNot(FilterCallAst call)
        {
            if (call.Arguments.Count != 1)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ArityMismatch,
                    $"'{call.Name}' expects exactly 1 argument, got {call.Arguments.Count}.",
                    call.Start,
                    call.Length);
                return null;
            }

            BoundNode? child = BindArgument(call, 0);
            if (child == null)
            {
                return null;
            }
            if (child.Value.Type != typeof(bool))
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ExpectedBool,
                    $"'not' expects a boolean value, got {child.Value.Type.Name}.",
                    call.Start,
                    call.Length);
                return null;
            }

            Func<TContext, bool> inner = (Func<TContext, bool>)child.Value.Thunk;
            return new BoundNode(typeof(bool), (Func<TContext, bool>)(context => !inner(context)));
        }

        private BoundNode? BindArgument(FilterCallAst call, int index)
        {
            FilterArgumentAst argument = call.Arguments[index];
            return argument.IsCall ? BindCall(argument.Call!) : BindLiteral(argument);
        }

        private BoundNode? BindLiteral(FilterArgumentAst argument)
        {
            FilterLiteral literal = argument.Literal;
            Type type = FilterArgumentConversions.GetLiteralType(literal.Kind);
            object thunk = FilterThunkFactory.CreateConst<TContext>(type, literal.ToBoxedValue());
            return new BoundNode(type, thunk);
        }

        private BoundNode? BindMethod(FilterCallAst call)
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

            BoundNode[] nodes = new BoundNode[call.Arguments.Count];
            Type[] argumentTypes = new Type[call.Arguments.Count];
            for (int i = 0; i < call.Arguments.Count; i += 1)
            {
                BoundNode? node = BindArgument(call, i);
                if (node == null)
                {
                    return null;
                }
                nodes[i] = node.Value;
                argumentTypes[i] = node.Value.Type;
            }

            FilterOverloadResolver.Result resolution = FilterOverloadResolver.Resolve(
                candidates,
                argumentTypes,
                typeof(TContext));
            if (resolution.Method == null)
            {
                if (!resolution.ContextApplicable)
                {
                    IsApplicable = false;
                    return null;
                }
                _diagnostics.Error(
                    resolution.IsArityMismatch
                        ? FilterDiagnosticCodes.ArityMismatch
                        : FilterDiagnosticCodes.ArgumentType,
                    $"Function '{call.Name}': {resolution.Error}",
                    call.Start,
                    call.Length);
                return null;
            }

            FilterMethodInfo method = resolution.Method;
            object?[] thunks = new object?[method.ArgumentCount];
            for (int i = 0; i < method.ArgumentCount; i += 1)
            {
                Type parameterType = method.ParameterTypes[i];
                if (nodes[i].Type == parameterType)
                {
                    thunks[i] = nodes[i].Thunk;
                    continue;
                }
                if (!FilterArgumentConversions.TryWiden<TContext>(nodes[i].Thunk, nodes[i].Type, parameterType, out object? widened))
                {
                    _diagnostics.Error(
                        FilterDiagnosticCodes.ArgumentType,
                        $"Argument {i + 1}: {nodes[i].Type.Name} is not convertible to {parameterType.Name}.",
                        call.Start,
                        call.Length);
                    return null;
                }
                thunks[i] = widened;
            }

            object? thunk = FilterInvokerFactory.Create<TContext>(method, thunks);
            if (thunk == null)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.InvalidFunctionSignature,
                    $"Failed to bind the call '{method.SignatureWithContext}'.",
                    call.Start,
                    call.Length);
                return null;
            }

            object protectedThunk = FilterThunkFactory.CreateProtected<TContext>(
                method.ReturnType,
                thunk,
                _logger);
            return new BoundNode(method.ReturnType, protectedThunk);
        }
    }
}
