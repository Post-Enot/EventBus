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
                    "Выражение должно быть логическим: корнем может быть только функция, возвращающая bool.",
                    root.Start,
                    root.Length);
                return null;
            }
            return (Func<TContext, bool>)node.Value.Thunk;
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

        private BoundNode? BindCall(FilterCallAst call)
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

        private BoundNode? BindVariadic(FilterCallAst call, VariadicKind kind)
        {
            var children = new List<Func<TContext, bool>>(call.Arguments.Count);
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
                        $"Аргумент {i + 1} функции '{call.Name}' должен быть логическим, "
                        + $"получен {node.Value.Type.Name}.",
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
                    $"'{call.Name}' ждёт ровно 1 аргумент, передано {call.Arguments.Count}.",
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
                    $"'not' ждёт логическое значение, получен {child.Value.Type.Name}.",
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
                string message = $"Неизвестная функция '{call.Name}'.";
                string? suggestion = FilterNaming.Suggest(call.Name, _registry.FunctionNames);
                if (suggestion != null)
                {
                    message += $" Возможно, вы имели в виду '{suggestion}'.";
                }
                _diagnostics.Error(FilterDiagnosticCodes.UnknownFunction, message, call.Start, call.Length);
                return null;
            }

            var nodes = new BoundNode[call.Arguments.Count];
            var argumentTypes = new Type[call.Arguments.Count];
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
                    $"Функция '{call.Name}': {resolution.Error}",
                    call.Start,
                    call.Length);
                return null;
            }

            FilterMethodInfo method = resolution.Method;
            var thunks = new object?[method.ArgumentCount];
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
                        $"Аргумент {i + 1}: {nodes[i].Type.Name} не приводится к {parameterType.Name}.",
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
                    $"Не удалось связать вызов '{method.SignatureWithContext}'.",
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
