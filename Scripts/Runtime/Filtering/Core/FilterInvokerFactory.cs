#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Делегат функции с контекстом по ссылке и типизированным результатом.</summary>
    internal delegate TReturn FilterContextCallback<TContext, TReturn>(in TContext context)
        where TContext : IFilterContext;

    internal delegate TReturn FilterContextCallback<TContext, TReturn, T1>(in TContext context, T1 arg0)
        where TContext : IFilterContext;

    internal delegate TReturn FilterContextCallback<TContext, TReturn, T1, T2>(in TContext context, T1 arg0, T2 arg1)
        where TContext : IFilterContext;

    internal delegate TReturn FilterContextCallback<TContext, TReturn, T1, T2, T3>(
        in TContext context,
        T1 arg0,
        T2 arg1,
        T3 arg2)
        where TContext : IFilterContext;

    internal delegate TReturn FilterContextCallback<TContext, TReturn, T1, T2, T3, T4>(
        in TContext context,
        T1 arg0,
        T2 arg1,
        T3 arg2,
        T4 arg3)
        where TContext : IFilterContext;

    internal delegate TReturn FilterContextCallback<TContext, TReturn, T1, T2, T3, T4, T5>(
        in TContext context,
        T1 arg0,
        T2 arg1,
        T3 arg2,
        T4 arg3,
        T5 arg4)
        where TContext : IFilterContext;

    internal delegate TReturn FilterContextCallback<TContext, TReturn, T1, T2, T3, T4, T5, T6>(
        in TContext context,
        T1 arg0,
        T2 arg1,
        T3 arg2,
        T4 arg3,
        T5 arg4,
        T6 arg5)
        where TContext : IFilterContext;

    /// <summary>
    /// Строит thunk вызова <c>Func&lt;TContext, TReturn&gt;</c>: литералы и вложенные вызовы
    /// приходят как thunk'и аргументов, поэтому вычисление не аллоцирует.
    /// </summary>
    internal static class FilterInvokerFactory
    {
        /// <summary>Создаёт thunk вызова функции; <see langword="null"/>, если сигнатура не связалась.</summary>
        public static object? Create<TContext>(
            FilterMethodInfo method,
            object?[] argumentThunks)
            where TContext : IFilterContext
        {
            Type? contextType = method.ContextType;
            Delegate? callback;
            string wrapperName;

            if (contextType == null)
            {
                Type delegateType = MakeFreeFuncType(method.ReturnType, method.ParameterTypes);
                callback = TryCreateDelegate(method.Method, delegateType);
                wrapperName = $"WrapFree{argumentThunks.Length}";
            }
            else if (contextType == typeof(TContext))
            {
                Type delegateType = MakeContextDelegateType(typeof(TContext), method.ReturnType, method.ParameterTypes);
                callback = TryCreateDelegate(method.Method, delegateType);
                wrapperName = $"WrapContext{argumentThunks.Length}";
            }
            else
            {
                Type delegateType = MakeContextDelegateType(typeof(IFilterContext), method.ReturnType, method.ParameterTypes);
                callback = TryCreateDelegate(method.Method, delegateType);
                wrapperName = $"WrapBoxed{argumentThunks.Length}";
            }

            return callback == null ? null : Wrap<TContext>(wrapperName, method, argumentThunks, callback);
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

        private static object? Wrap<TContext>(
            string wrapperName,
            FilterMethodInfo method,
            object?[] argumentThunks,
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

            Type[] genericArguments = new Type[2 + method.ArgumentCount];
            genericArguments[0] = typeof(TContext);
            genericArguments[1] = method.ReturnType;
            for (int i = 0; i < method.ArgumentCount; i += 1)
            {
                genericArguments[i + 2] = method.ParameterTypes[i];
            }

            MethodInfo closed = wrapper.MakeGenericMethod(genericArguments);
            object?[] parameters = new object?[1 + argumentThunks.Length];
            parameters[0] = callback;
            Array.Copy(argumentThunks, 0, parameters, 1, argumentThunks.Length);
            return closed.Invoke(null, parameters);
        }

        private static Type MakeContextDelegateType(Type contextType, Type returnType, IReadOnlyList<Type> argumentTypes)
        {
            int arity = 2 + argumentTypes.Count;
            Type definition = arity switch
            {
                2 => typeof(FilterContextCallback<,>),
                3 => typeof(FilterContextCallback<,,>),
                4 => typeof(FilterContextCallback<,,,>),
                5 => typeof(FilterContextCallback<,,,,>),
                6 => typeof(FilterContextCallback<,,,,,>),
                7 => typeof(FilterContextCallback<,,,,,,>),
                8 => typeof(FilterContextCallback<,,,,,,,>),
                _ => throw new InvalidOperationException($"Too many parameters: {arity}.")
            };

            Type[] parameters = new Type[arity];
            parameters[0] = contextType;
            parameters[1] = returnType;
            for (int i = 0; i < argumentTypes.Count; i += 1)
            {
                parameters[i + 2] = argumentTypes[i];
            }
            return definition.MakeGenericType(parameters);
        }

        private static Type MakeFreeFuncType(Type returnType, IReadOnlyList<Type> argumentTypes)
        {
            int arity = 1 + argumentTypes.Count;
            if (arity == 1)
            {
                return typeof(Func<>).MakeGenericType(returnType);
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
                _ => throw new InvalidOperationException($"Too many parameters: {arity}.")
            };

            Type[] parameters = new Type[arity];
            for (int i = 0; i < argumentTypes.Count; i += 1)
            {
                parameters[i] = argumentTypes[i];
            }
            parameters[arity - 1] = returnType;
            return definition.MakeGenericType(parameters);
        }

        private static Func<TContext, TReturn> WrapContext0<TContext, TReturn>(
            FilterContextCallback<TContext, TReturn> callback)
            where TContext : IFilterContext
            => context => callback(context);

        private static Func<TContext, TReturn> WrapContext1<TContext, TReturn, T1>(
            FilterContextCallback<TContext, TReturn, T1> callback,
            Func<TContext, T1> arg0)
            where TContext : IFilterContext
            => context => callback(context, arg0(context));

        private static Func<TContext, TReturn> WrapContext2<TContext, TReturn, T1, T2>(
            FilterContextCallback<TContext, TReturn, T1, T2> callback,
            Func<TContext, T1> arg0,
            Func<TContext, T2> arg1)
            where TContext : IFilterContext
            => context => callback(context, arg0(context), arg1(context));

        private static Func<TContext, TReturn> WrapContext3<TContext, TReturn, T1, T2, T3>(
            FilterContextCallback<TContext, TReturn, T1, T2, T3> callback,
            Func<TContext, T1> arg0,
            Func<TContext, T2> arg1,
            Func<TContext, T3> arg2)
            where TContext : IFilterContext
            => context => callback(context, arg0(context), arg1(context), arg2(context));

        private static Func<TContext, TReturn> WrapContext4<TContext, TReturn, T1, T2, T3, T4>(
            FilterContextCallback<TContext, TReturn, T1, T2, T3, T4> callback,
            Func<TContext, T1> arg0,
            Func<TContext, T2> arg1,
            Func<TContext, T3> arg2,
            Func<TContext, T4> arg3)
            where TContext : IFilterContext
            => context => callback(context, arg0(context), arg1(context), arg2(context), arg3(context));

        private static Func<TContext, TReturn> WrapContext5<TContext, TReturn, T1, T2, T3, T4, T5>(
            FilterContextCallback<TContext, TReturn, T1, T2, T3, T4, T5> callback,
            Func<TContext, T1> arg0,
            Func<TContext, T2> arg1,
            Func<TContext, T3> arg2,
            Func<TContext, T4> arg3,
            Func<TContext, T5> arg4)
            where TContext : IFilterContext
            => context => callback(context, arg0(context), arg1(context), arg2(context), arg3(context), arg4(context));

        private static Func<TContext, TReturn> WrapContext6<TContext, TReturn, T1, T2, T3, T4, T5, T6>(
            FilterContextCallback<TContext, TReturn, T1, T2, T3, T4, T5, T6> callback,
            Func<TContext, T1> arg0,
            Func<TContext, T2> arg1,
            Func<TContext, T3> arg2,
            Func<TContext, T4> arg3,
            Func<TContext, T5> arg4,
            Func<TContext, T6> arg5)
            where TContext : IFilterContext
            => context => callback(
                context,
                arg0(context),
                arg1(context),
                arg2(context),
                arg3(context),
                arg4(context),
                arg5(context));

        private static Func<TContext, TReturn> WrapBoxed0<TContext, TReturn>(
            FilterContextCallback<IFilterContext, TReturn> callback)
            where TContext : IFilterContext
            => context => callback(context);

        private static Func<TContext, TReturn> WrapBoxed1<TContext, TReturn, T1>(
            FilterContextCallback<IFilterContext, TReturn, T1> callback,
            Func<TContext, T1> arg0)
            where TContext : IFilterContext
            => context => callback(context, arg0(context));

        private static Func<TContext, TReturn> WrapBoxed2<TContext, TReturn, T1, T2>(
            FilterContextCallback<IFilterContext, TReturn, T1, T2> callback,
            Func<TContext, T1> arg0,
            Func<TContext, T2> arg1)
            where TContext : IFilterContext
            => context => callback(context, arg0(context), arg1(context));

        private static Func<TContext, TReturn> WrapBoxed3<TContext, TReturn, T1, T2, T3>(
            FilterContextCallback<IFilterContext, TReturn, T1, T2, T3> callback,
            Func<TContext, T1> arg0,
            Func<TContext, T2> arg1,
            Func<TContext, T3> arg2)
            where TContext : IFilterContext
            => context => callback(context, arg0(context), arg1(context), arg2(context));

        private static Func<TContext, TReturn> WrapBoxed4<TContext, TReturn, T1, T2, T3, T4>(
            FilterContextCallback<IFilterContext, TReturn, T1, T2, T3, T4> callback,
            Func<TContext, T1> arg0,
            Func<TContext, T2> arg1,
            Func<TContext, T3> arg2,
            Func<TContext, T4> arg3)
            where TContext : IFilterContext
            => context => callback(context, arg0(context), arg1(context), arg2(context), arg3(context));

        private static Func<TContext, TReturn> WrapBoxed5<TContext, TReturn, T1, T2, T3, T4, T5>(
            FilterContextCallback<IFilterContext, TReturn, T1, T2, T3, T4, T5> callback,
            Func<TContext, T1> arg0,
            Func<TContext, T2> arg1,
            Func<TContext, T3> arg2,
            Func<TContext, T4> arg3,
            Func<TContext, T5> arg4)
            where TContext : IFilterContext
            => context => callback(
                context,
                arg0(context),
                arg1(context),
                arg2(context),
                arg3(context),
                arg4(context));

        private static Func<TContext, TReturn> WrapBoxed6<TContext, TReturn, T1, T2, T3, T4, T5, T6>(
            FilterContextCallback<IFilterContext, TReturn, T1, T2, T3, T4, T5, T6> callback,
            Func<TContext, T1> arg0,
            Func<TContext, T2> arg1,
            Func<TContext, T3> arg2,
            Func<TContext, T4> arg3,
            Func<TContext, T5> arg4,
            Func<TContext, T6> arg5)
            where TContext : IFilterContext
            => context => callback(
                context,
                arg0(context),
                arg1(context),
                arg2(context),
                arg3(context),
                arg4(context),
                arg5(context));

        private static Func<TContext, TReturn> WrapFree0<TContext, TReturn>(Func<TReturn> callback)
            where TContext : IFilterContext
            => _ => callback();

        private static Func<TContext, TReturn> WrapFree1<TContext, TReturn, T1>(
            Func<T1, TReturn> callback,
            Func<TContext, T1> arg0)
            where TContext : IFilterContext
            => context => callback(arg0(context));

        private static Func<TContext, TReturn> WrapFree2<TContext, TReturn, T1, T2>(
            Func<T1, T2, TReturn> callback,
            Func<TContext, T1> arg0,
            Func<TContext, T2> arg1)
            where TContext : IFilterContext
            => context => callback(arg0(context), arg1(context));

        private static Func<TContext, TReturn> WrapFree3<TContext, TReturn, T1, T2, T3>(
            Func<T1, T2, T3, TReturn> callback,
            Func<TContext, T1> arg0,
            Func<TContext, T2> arg1,
            Func<TContext, T3> arg2)
            where TContext : IFilterContext
            => context => callback(arg0(context), arg1(context), arg2(context));

        private static Func<TContext, TReturn> WrapFree4<TContext, TReturn, T1, T2, T3, T4>(
            Func<T1, T2, T3, T4, TReturn> callback,
            Func<TContext, T1> arg0,
            Func<TContext, T2> arg1,
            Func<TContext, T3> arg2,
            Func<TContext, T4> arg3)
            where TContext : IFilterContext
            => context => callback(arg0(context), arg1(context), arg2(context), arg3(context));

        private static Func<TContext, TReturn> WrapFree5<TContext, TReturn, T1, T2, T3, T4, T5>(
            Func<T1, T2, T3, T4, T5, TReturn> callback,
            Func<TContext, T1> arg0,
            Func<TContext, T2> arg1,
            Func<TContext, T3> arg2,
            Func<TContext, T4> arg3,
            Func<TContext, T5> arg4)
            where TContext : IFilterContext
            => context => callback(arg0(context), arg1(context), arg2(context), arg3(context), arg4(context));

        private static Func<TContext, TReturn> WrapFree6<TContext, TReturn, T1, T2, T3, T4, T5, T6>(
            Func<T1, T2, T3, T4, T5, T6, TReturn> callback,
            Func<TContext, T1> arg0,
            Func<TContext, T2> arg1,
            Func<TContext, T3> arg2,
            Func<TContext, T4> arg3,
            Func<TContext, T5> arg4,
            Func<TContext, T6> arg5)
            where TContext : IFilterContext
            => context => callback(
                arg0(context),
                arg1(context),
                arg2(context),
                arg3(context),
                arg4(context),
                arg5(context));
    }
}
