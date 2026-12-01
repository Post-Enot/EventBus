#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Делегат функции с контекстом, передаваемым по ссылке (совпадает с <c>in</c>-параметром).</summary>
    internal delegate bool FilterContextCallback<TContext>(in TContext context)
        where TContext : IFilterContext;

    internal delegate bool FilterContextCallback<TContext, T1>(in TContext context, T1 arg0)
        where TContext : IFilterContext;

    internal delegate bool FilterContextCallback<TContext, T1, T2>(in TContext context, T1 arg0, T2 arg1)
        where TContext : IFilterContext;

    internal delegate bool FilterContextCallback<TContext, T1, T2, T3>(in TContext context, T1 arg0, T2 arg1, T3 arg2)
        where TContext : IFilterContext;

    internal delegate bool FilterContextCallback<TContext, T1, T2, T3, T4>(
        in TContext context,
        T1 arg0,
        T2 arg1,
        T3 arg2,
        T4 arg3)
        where TContext : IFilterContext;

    internal delegate bool FilterContextCallback<TContext, T1, T2, T3, T4, T5>(
        in TContext context,
        T1 arg0,
        T2 arg1,
        T3 arg2,
        T4 arg3,
        T5 arg4)
        where TContext : IFilterContext;

    internal delegate bool FilterContextCallback<TContext, T1, T2, T3, T4, T5, T6>(
        in TContext context,
        T1 arg0,
        T2 arg1,
        T3 arg2,
        T4 arg3,
        T5 arg4,
        T6 arg5)
        where TContext : IFilterContext;

    /// <summary>
    /// Строит предикат <c>Func&lt;TContext, bool&gt;</c> для вызова функции фильтра.
    /// Литеральные аргументы «запекаются» в замыкание при связывании, поэтому вызов
    /// на горячем пути не создаёт массива аргументов и не боксит контекст.
    /// </summary>
    internal static class FilterInvokerFactory
    {
        /// <summary>Создаёт предикат вызова; <see langword="null"/>, если сигнатура не связалась.</summary>
        public static Func<TContext, bool>? Create<TContext>(
            FilterMethodInfo method,
            object?[] arguments,
            ILogger? logger)
            where TContext : IFilterContext
        {
            Func<TContext, bool>? predicate;
            Type? contextType = method.ContextType;
            if (contextType == null)
            {
                predicate = CreateFree<TContext>(method, arguments);
            }
            else if (contextType == typeof(TContext))
            {
                predicate = CreateWithContext<TContext>(method, arguments);
            }
            else
            {
                predicate = CreateBoxed<TContext>(method, arguments);
            }

            return predicate == null ? null : Protect(predicate, logger);
        }

        private static Func<TContext, bool>? CreateWithContext<TContext>(FilterMethodInfo method, object?[] arguments)
            where TContext : IFilterContext
        {
            Type delegateType = MakeContextDelegateType(typeof(TContext), method.ParameterTypes);
            Delegate? callback = TryCreateDelegate(method.Method, delegateType);
            return callback == null ? null : Wrap<TContext>($"WrapContext{arguments.Length}", method, arguments, callback);
        }

        private static Func<TContext, bool>? CreateBoxed<TContext>(FilterMethodInfo method, object?[] arguments)
            where TContext : IFilterContext
        {
            Type delegateType = MakeContextDelegateType(typeof(IFilterContext), method.ParameterTypes);
            Delegate? callback = TryCreateDelegate(method.Method, delegateType);
            return callback == null ? null : Wrap<TContext>($"WrapBoxed{arguments.Length}", method, arguments, callback);
        }

        private static Func<TContext, bool>? CreateFree<TContext>(FilterMethodInfo method, object?[] arguments)
            where TContext : IFilterContext
        {
            Type delegateType = MakeFreeFuncType(method.ParameterTypes);
            Delegate? callback = TryCreateDelegate(method.Method, delegateType);
            return callback == null ? null : Wrap<TContext>($"WrapFree{arguments.Length}", method, arguments, callback);
        }

        private static Delegate? TryCreateDelegate(MethodInfo target, Type delegateType)
        {
            try
            {
                return target.CreateDelegate(delegateType);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static Func<TContext, bool>? Wrap<TContext>(
            string wrapperName,
            FilterMethodInfo method,
            object?[] arguments,
            Delegate callback)
            where TContext : IFilterContext
        {
            MethodInfo? wrapper = typeof(FilterInvokerFactory).GetMethod(
                wrapperName,
                BindingFlags.NonPublic | BindingFlags.Static);
            if (wrapper == null)
            {
                return null;
            }

            var genericArguments = new Type[1 + method.ArgumentCount];
            genericArguments[0] = typeof(TContext);
            for (int i = 0; i < method.ArgumentCount; i += 1)
            {
                genericArguments[i + 1] = method.ParameterTypes[i];
            }

            MethodInfo closed = wrapper.MakeGenericMethod(genericArguments);
            var parameters = new object?[1 + arguments.Length];
            parameters[0] = callback;
            Array.Copy(arguments, 0, parameters, 1, arguments.Length);
            return closed.Invoke(null, parameters) as Func<TContext, bool>;
        }

        private static Type MakeContextDelegateType(Type contextType, IReadOnlyList<Type> argumentTypes)
        {
            int arity = 1 + argumentTypes.Count;
            Type definition = arity switch
            {
                1 => typeof(FilterContextCallback<>),
                2 => typeof(FilterContextCallback<,>),
                3 => typeof(FilterContextCallback<,,>),
                4 => typeof(FilterContextCallback<,,,>),
                5 => typeof(FilterContextCallback<,,,,>),
                6 => typeof(FilterContextCallback<,,,,,>),
                7 => typeof(FilterContextCallback<,,,,,,>),
                _ => throw new InvalidOperationException($"Слишком много параметров: {arity}.")
            };

            var parameters = new Type[arity];
            parameters[0] = contextType;
            for (int i = 0; i < argumentTypes.Count; i += 1)
            {
                parameters[i + 1] = argumentTypes[i];
            }
            return definition.MakeGenericType(parameters);
        }

        private static Type MakeFreeFuncType(IReadOnlyList<Type> argumentTypes)
        {
            int arity = argumentTypes.Count + 1;
            if (arity == 1)
            {
                return typeof(Func<bool>);
            }

            Type definition = arity switch
            {
                2 => typeof(Func<,>),
                3 => typeof(Func<,,>),
                4 => typeof(Func<,,,>),
                5 => typeof(Func<,,,,>),
                6 => typeof(Func<,,,,,>),
                7 => typeof(Func<,,,,,,>),
                8 => typeof(Func<,,,,,,,>),
                _ => throw new InvalidOperationException($"Слишком много параметров: {arity}.")
            };

            var parameters = new Type[arity];
            for (int i = 0; i < argumentTypes.Count; i += 1)
            {
                parameters[i] = argumentTypes[i];
            }
            parameters[arity - 1] = typeof(bool);
            return definition.MakeGenericType(parameters);
        }

        private static Func<TContext, bool> Protect<TContext>(Func<TContext, bool> callback, ILogger? logger)
            where TContext : IFilterContext
        {
            bool isBroken = false;
            return context =>
            {
                if (isBroken)
                {
                    return false;
                }
                try
                {
                    return callback(context);
                }
                catch (Exception exception)
                {
                    isBroken = true;
                    logger?.LogException(exception);
                    return false;
                }
            };
        }

        private static Func<TContext, bool> WrapContext0<TContext>(FilterContextCallback<TContext> callback)
            where TContext : IFilterContext
            => context => callback(context);

        private static Func<TContext, bool> WrapContext1<TContext, T1>(
            FilterContextCallback<TContext, T1> callback,
            T1 arg0)
            where TContext : IFilterContext
            => context => callback(context, arg0);

        private static Func<TContext, bool> WrapContext2<TContext, T1, T2>(
            FilterContextCallback<TContext, T1, T2> callback,
            T1 arg0,
            T2 arg1)
            where TContext : IFilterContext
            => context => callback(context, arg0, arg1);

        private static Func<TContext, bool> WrapContext3<TContext, T1, T2, T3>(
            FilterContextCallback<TContext, T1, T2, T3> callback,
            T1 arg0,
            T2 arg1,
            T3 arg2)
            where TContext : IFilterContext
            => context => callback(context, arg0, arg1, arg2);

        private static Func<TContext, bool> WrapContext4<TContext, T1, T2, T3, T4>(
            FilterContextCallback<TContext, T1, T2, T3, T4> callback,
            T1 arg0,
            T2 arg1,
            T3 arg2,
            T4 arg3)
            where TContext : IFilterContext
            => context => callback(context, arg0, arg1, arg2, arg3);

        private static Func<TContext, bool> WrapContext5<TContext, T1, T2, T3, T4, T5>(
            FilterContextCallback<TContext, T1, T2, T3, T4, T5> callback,
            T1 arg0,
            T2 arg1,
            T3 arg2,
            T4 arg3,
            T5 arg4)
            where TContext : IFilterContext
            => context => callback(context, arg0, arg1, arg2, arg3, arg4);

        private static Func<TContext, bool> WrapContext6<TContext, T1, T2, T3, T4, T5, T6>(
            FilterContextCallback<TContext, T1, T2, T3, T4, T5, T6> callback,
            T1 arg0,
            T2 arg1,
            T3 arg2,
            T4 arg3,
            T5 arg4,
            T6 arg5)
            where TContext : IFilterContext
            => context => callback(context, arg0, arg1, arg2, arg3, arg4, arg5);

        private static Func<TContext, bool> WrapBoxed0<TContext>(FilterContextCallback<IFilterContext> callback)
            where TContext : IFilterContext
            => context => callback(context);

        private static Func<TContext, bool> WrapBoxed1<TContext, T1>(
            FilterContextCallback<IFilterContext, T1> callback,
            T1 arg0)
            where TContext : IFilterContext
            => context => callback(context, arg0);

        private static Func<TContext, bool> WrapBoxed2<TContext, T1, T2>(
            FilterContextCallback<IFilterContext, T1, T2> callback,
            T1 arg0,
            T2 arg1)
            where TContext : IFilterContext
            => context => callback(context, arg0, arg1);

        private static Func<TContext, bool> WrapBoxed3<TContext, T1, T2, T3>(
            FilterContextCallback<IFilterContext, T1, T2, T3> callback,
            T1 arg0,
            T2 arg1,
            T3 arg2)
            where TContext : IFilterContext
            => context => callback(context, arg0, arg1, arg2);

        private static Func<TContext, bool> WrapBoxed4<TContext, T1, T2, T3, T4>(
            FilterContextCallback<IFilterContext, T1, T2, T3, T4> callback,
            T1 arg0,
            T2 arg1,
            T3 arg2,
            T4 arg3)
            where TContext : IFilterContext
            => context => callback(context, arg0, arg1, arg2, arg3);

        private static Func<TContext, bool> WrapBoxed5<TContext, T1, T2, T3, T4, T5>(
            FilterContextCallback<IFilterContext, T1, T2, T3, T4, T5> callback,
            T1 arg0,
            T2 arg1,
            T3 arg2,
            T4 arg3,
            T5 arg4)
            where TContext : IFilterContext
            => context => callback(context, arg0, arg1, arg2, arg3, arg4);

        private static Func<TContext, bool> WrapBoxed6<TContext, T1, T2, T3, T4, T5, T6>(
            FilterContextCallback<IFilterContext, T1, T2, T3, T4, T5, T6> callback,
            T1 arg0,
            T2 arg1,
            T3 arg2,
            T4 arg3,
            T5 arg4,
            T6 arg5)
            where TContext : IFilterContext
            => context => callback(context, arg0, arg1, arg2, arg3, arg4, arg5);

        private static Func<TContext, bool> WrapFree0<TContext>(Func<bool> callback)
            where TContext : IFilterContext
            => _ => callback();

        private static Func<TContext, bool> WrapFree1<TContext, T1>(Func<T1, bool> callback, T1 arg0)
            where TContext : IFilterContext
            => _ => callback(arg0);

        private static Func<TContext, bool> WrapFree2<TContext, T1, T2>(Func<T1, T2, bool> callback, T1 arg0, T2 arg1)
            where TContext : IFilterContext
            => _ => callback(arg0, arg1);

        private static Func<TContext, bool> WrapFree3<TContext, T1, T2, T3>(
            Func<T1, T2, T3, bool> callback,
            T1 arg0,
            T2 arg1,
            T3 arg2)
            where TContext : IFilterContext
            => _ => callback(arg0, arg1, arg2);

        private static Func<TContext, bool> WrapFree4<TContext, T1, T2, T3, T4>(
            Func<T1, T2, T3, T4, bool> callback,
            T1 arg0,
            T2 arg1,
            T3 arg2,
            T4 arg3)
            where TContext : IFilterContext
            => _ => callback(arg0, arg1, arg2, arg3);

        private static Func<TContext, bool> WrapFree5<TContext, T1, T2, T3, T4, T5>(
            Func<T1, T2, T3, T4, T5, bool> callback,
            T1 arg0,
            T2 arg1,
            T3 arg2,
            T4 arg3,
            T5 arg4)
            where TContext : IFilterContext
            => _ => callback(arg0, arg1, arg2, arg3, arg4);

        private static Func<TContext, bool> WrapFree6<TContext, T1, T2, T3, T4, T5, T6>(
            Func<T1, T2, T3, T4, T5, T6, bool> callback,
            T1 arg0,
            T2 arg1,
            T3 arg2,
            T4 arg3,
            T5 arg4,
            T6 arg5)
            where TContext : IFilterContext
            => _ => callback(arg0, arg1, arg2, arg3, arg4, arg5);
    }
}
