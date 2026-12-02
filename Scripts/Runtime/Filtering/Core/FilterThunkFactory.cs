#nullable enable

using System;
using System.Reflection;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Создаёт thunk'и значений: константы из литералов и защищённые вызовы
    /// (исключение внутри функции даёт <c>default</c> её типа и помечает функцию сломанной).
    /// </summary>
    internal static class FilterThunkFactory
    {
        /// <summary>Константный thunk: значение известно при связывании.</summary>
        public static Func<TContext, T> Const<TContext, T>(object? value)
            where TContext : IFilterContext
            => _ => (T)value!;

        /// <summary>Создаёт константный thunk по рантайм-типу значения.</summary>
        public static object CreateConst<TContext>(Type valueType, object? value)
            where TContext : IFilterContext
            => Invoke(nameof(Const), new[] { typeof(TContext), valueType }, new[] { value })!;

        /// <summary>Защищённый thunk: исключение логируется один раз, дальше возвращается <c>default</c>.</summary>
        public static Func<TContext, T> Protect<TContext, T>(Func<TContext, T> callback, ILogger? logger)
            where TContext : IFilterContext
        {
            bool isBroken = false;
            return context =>
            {
                if (isBroken)
                {
                    return default!;
                }
                try
                {
                    return callback(context);
                }
                catch (Exception exception)
                {
                    isBroken = true;
                    logger?.LogException(exception);
                    return default!;
                }
            };
        }

        /// <summary>Оборачивает thunk защитой по рантайм-типу результата.</summary>
        public static object CreateProtected<TContext>(Type returnType, object thunk, ILogger? logger)
            where TContext : IFilterContext
            => Invoke(nameof(Protect), new[] { typeof(TContext), returnType }, new[] { thunk, logger })!;

        /// <summary>
        /// Условный thunk ветвления: вычисляется только выбранная ветка.
        /// <paramref name="elseThunk"/> = <see langword="null"/> — форма без <c>else</c>, результат <c>default</c>.
        /// </summary>
        public static object CreateConditional<TContext>(
            Type resultType,
            Func<TContext, bool> condition,
            object thenThunk,
            object? elseThunk)
            where TContext : IFilterContext
            => Invoke(
                nameof(Conditional),
                new[] { typeof(TContext), resultType },
                new object?[] { condition, thenThunk, elseThunk })!;

        /// <summary>Ветвление по условию: невыбранная ветка не вызывается.</summary>
        public static Func<TContext, T> Conditional<TContext, T>(
            Func<TContext, bool> condition,
            Func<TContext, T> thenBranch,
            Func<TContext, T>? elseBranch)
            where TContext : IFilterContext
            => context => condition(context)
                ? thenBranch(context)
                : (elseBranch != null ? elseBranch(context) : default!);

        private static object? Invoke(string name, Type[] genericArguments, object?[] arguments)
        {
            MethodInfo method = typeof(FilterThunkFactory)
                .GetMethod(name, BindingFlags.Public | BindingFlags.Static)!
                .MakeGenericMethod(genericArguments);
            return method.Invoke(null, arguments);
        }
    }
}
