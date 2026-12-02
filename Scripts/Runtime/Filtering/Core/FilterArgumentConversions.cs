#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Правила приведения аргументов: расширяющие преобразования C# между примитивами.
    /// Работает и для литералов, и для результатов вложенных вызовов.
    /// </summary>
    internal static class FilterArgumentConversions
    {
        private static readonly Dictionary<(Type From, Type To), MethodInfo> Widening = new()
        {
            [(typeof(int), typeof(long))] = Get(nameof(IntToLong)),
            [(typeof(int), typeof(float))] = Get(nameof(IntToFloat)),
            [(typeof(int), typeof(double))] = Get(nameof(IntToDouble)),
            [(typeof(uint), typeof(long))] = Get(nameof(UIntToLong)),
            [(typeof(uint), typeof(ulong))] = Get(nameof(UIntToULong)),
            [(typeof(uint), typeof(float))] = Get(nameof(UIntToFloat)),
            [(typeof(uint), typeof(double))] = Get(nameof(UIntToDouble)),
            [(typeof(long), typeof(float))] = Get(nameof(LongToFloat)),
            [(typeof(long), typeof(double))] = Get(nameof(LongToDouble)),
            [(typeof(ulong), typeof(float))] = Get(nameof(ULongToFloat)),
            [(typeof(ulong), typeof(double))] = Get(nameof(ULongToDouble)),
            [(typeof(char), typeof(int))] = Get(nameof(CharToInt)),
            [(typeof(char), typeof(uint))] = Get(nameof(CharToUInt)),
            [(typeof(char), typeof(long))] = Get(nameof(CharToLong)),
            [(typeof(char), typeof(ulong))] = Get(nameof(CharToULong)),
            [(typeof(char), typeof(float))] = Get(nameof(CharToFloat)),
            [(typeof(char), typeof(double))] = Get(nameof(CharToDouble)),
            [(typeof(float), typeof(double))] = Get(nameof(FloatToDouble))
        };

        /// <summary>Допустимо ли неявное расширяющее преобразование (или совпадение типов).</summary>
        public static bool CanConvert(Type from, Type to)
        {
            if (from == to)
            {
                return true;
            }
            if (from == typeof(int))
            {
                return (to == typeof(long)) || (to == typeof(float)) || (to == typeof(double));
            }
            if (from == typeof(uint))
            {
                return (to == typeof(long)) || (to == typeof(ulong)) || (to == typeof(float)) || (to == typeof(double));
            }
            if (from == typeof(long))
            {
                return (to == typeof(float)) || (to == typeof(double));
            }
            if (from == typeof(ulong))
            {
                return (to == typeof(float)) || (to == typeof(double));
            }
            if (from == typeof(char))
            {
                return (to == typeof(int)) || (to == typeof(uint)) || (to == typeof(long))
                    || (to == typeof(ulong)) || (to == typeof(float)) || (to == typeof(double));
            }
            if (from == typeof(float))
            {
                return to == typeof(double);
            }
            return false;
        }

        /// <summary>Точное совпадение типов (предпочтительнее расширения при выборе перегрузки).</summary>
        public static bool IsExact(Type from, Type to) => from == to;

        /// <summary>
        /// Общий тип двух значений: совпадающий либо расширение одной из сторон (ветки <c>if</c>).
        /// <see langword="null"/> — типы несовместимы.
        /// </summary>
        public static Type? UnifyTypes(Type left, Type right)
        {
            if (left == right)
            {
                return left;
            }
            if (CanConvert(left, right))
            {
                return right;
            }
            if (CanConvert(right, left))
            {
                return left;
            }
            return null;
        }

        /// <summary>Оборачивает thunk расширяющим преобразованием.</summary>
        /// <returns><see langword="false"/>, если преобразование не поддерживается.</returns>
        public static bool TryWiden<TContext>(object thunk, Type from, Type to, out object? converted)
            where TContext : IFilterContext
        {
            if (from == to)
            {
                converted = thunk;
                return true;
            }
            if (!Widening.TryGetValue((from, to), out MethodInfo? method))
            {
                converted = null;
                return false;
            }

            converted = method.MakeGenericMethod(typeof(TContext)).Invoke(null, new[] { thunk });
            return converted != null;
        }

        /// <summary>Тип C#-литерала по его виду.</summary>
        public static Type GetLiteralType(FilterLiteralKind kind) => kind switch
        {
            FilterLiteralKind.Bool => typeof(bool),
            FilterLiteralKind.Int => typeof(int),
            FilterLiteralKind.UInt => typeof(uint),
            FilterLiteralKind.Long => typeof(long),
            FilterLiteralKind.ULong => typeof(ulong),
            FilterLiteralKind.Float => typeof(float),
            FilterLiteralKind.Double => typeof(double),
            FilterLiteralKind.String => typeof(string),
            FilterLiteralKind.Char => typeof(char),
            _ => typeof(object)
        };

        private static MethodInfo Get(string name)
            => typeof(FilterArgumentConversions).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!;

        private static Func<TContext, long> IntToLong<TContext>(Func<TContext, int> value)
            where TContext : IFilterContext
            => context => value(context);

        private static Func<TContext, float> IntToFloat<TContext>(Func<TContext, int> value)
            where TContext : IFilterContext
            => context => value(context);

        private static Func<TContext, double> IntToDouble<TContext>(Func<TContext, int> value)
            where TContext : IFilterContext
            => context => value(context);

        private static Func<TContext, long> UIntToLong<TContext>(Func<TContext, uint> value)
            where TContext : IFilterContext
            => context => value(context);

        private static Func<TContext, ulong> UIntToULong<TContext>(Func<TContext, uint> value)
            where TContext : IFilterContext
            => context => value(context);

        private static Func<TContext, float> UIntToFloat<TContext>(Func<TContext, uint> value)
            where TContext : IFilterContext
            => context => value(context);

        private static Func<TContext, double> UIntToDouble<TContext>(Func<TContext, uint> value)
            where TContext : IFilterContext
            => context => value(context);

        private static Func<TContext, float> LongToFloat<TContext>(Func<TContext, long> value)
            where TContext : IFilterContext
            => context => value(context);

        private static Func<TContext, double> LongToDouble<TContext>(Func<TContext, long> value)
            where TContext : IFilterContext
            => context => value(context);

        private static Func<TContext, float> ULongToFloat<TContext>(Func<TContext, ulong> value)
            where TContext : IFilterContext
            => context => value(context);

        private static Func<TContext, double> ULongToDouble<TContext>(Func<TContext, ulong> value)
            where TContext : IFilterContext
            => context => value(context);

        private static Func<TContext, int> CharToInt<TContext>(Func<TContext, char> value)
            where TContext : IFilterContext
            => context => value(context);

        private static Func<TContext, uint> CharToUInt<TContext>(Func<TContext, char> value)
            where TContext : IFilterContext
            => context => value(context);

        private static Func<TContext, long> CharToLong<TContext>(Func<TContext, char> value)
            where TContext : IFilterContext
            => context => value(context);

        private static Func<TContext, ulong> CharToULong<TContext>(Func<TContext, char> value)
            where TContext : IFilterContext
            => context => value(context);

        private static Func<TContext, float> CharToFloat<TContext>(Func<TContext, char> value)
            where TContext : IFilterContext
            => context => value(context);

        private static Func<TContext, double> CharToDouble<TContext>(Func<TContext, char> value)
            where TContext : IFilterContext
            => context => value(context);

        private static Func<TContext, double> FloatToDouble<TContext>(Func<TContext, float> value)
            where TContext : IFilterContext
            => context => value(context);
    }
}
