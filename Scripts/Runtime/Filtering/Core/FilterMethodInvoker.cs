#nullable enable

using System;
using System.Reflection;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Быстрый вызов функции без параметров: контекст передаётся по ссылке.</summary>
    internal delegate bool FilterMethodCallback(in FilterContext context);

    /// <summary>Быстрый вызов функции без параметров: контекст передаётся по значению.</summary>
    internal delegate bool FilterMethodValueCallback(FilterContext context);

    /// <summary>Вызывает разрешённый статический метод фильтра.</summary>
    internal abstract class FilterMethodInvoker
    {
        public abstract bool Invoke(in FilterContext context, FilterValue[] arguments, out FilterValue result);
    }

    /// <summary>Быстрый путь для метода <c>bool M(in FilterContext)</c>.</summary>
    internal sealed class FilterMethodDelegateInvoker : FilterMethodInvoker
    {
        private readonly FilterMethodCallback _callback;

        public FilterMethodDelegateInvoker(FilterMethodCallback callback) => _callback = callback;

        public override bool Invoke(in FilterContext context, FilterValue[] arguments, out FilterValue result)
        {
            result = FilterValue.FromBool(_callback(context));
            return true;
        }
    }

    /// <summary>Быстрый путь для метода <c>bool M(FilterContext)</c>.</summary>
    internal sealed class FilterMethodValueDelegateInvoker : FilterMethodInvoker
    {
        private readonly FilterMethodValueCallback _callback;

        public FilterMethodValueDelegateInvoker(FilterMethodValueCallback callback) => _callback = callback;

        public override bool Invoke(in FilterContext context, FilterValue[] arguments, out FilterValue result)
        {
            result = FilterValue.FromBool(_callback(context));
            return true;
        }
    }

    /// <summary>Универсальный путь через рефлексию: функции с аргументами и без <c>in</c>-контекста.</summary>
    internal sealed class FilterMethodReflectionInvoker : FilterMethodInvoker
    {
        private readonly MethodInfo _method;
        private readonly Type[] _parameterTypes;
        private readonly object?[] _arguments;

        public FilterMethodReflectionInvoker(MethodInfo method, Type[] parameterTypes)
        {
            _method = method;
            _parameterTypes = parameterTypes;
            _arguments = new object?[parameterTypes.Length + 1];
            _arguments[0] = null;
        }

        public override bool Invoke(in FilterContext context, FilterValue[] arguments, out FilterValue result)
        {
            _arguments[0] = context;
            for (int i = 0; i < arguments.Length; i += 1)
            {
                _arguments[i + 1] = Convert(arguments[i], _parameterTypes[i]);
            }
            object? raw = _method.Invoke(null, _arguments);
            result = raw is bool value ? FilterValue.FromBool(value) : FilterValue.False;
            return true;
        }

        private static object? Convert(FilterValue value, Type parameterType)
        {
            if (parameterType == typeof(bool))
            {
                return value.AsBool();
            }
            if (parameterType == typeof(int))
            {
                return value.AsInt();
            }
            if (parameterType == typeof(long))
            {
                return (long)value.AsInt();
            }
            if (parameterType == typeof(float))
            {
                return value.AsFloat();
            }
            if (parameterType == typeof(double))
            {
                return (double)value.AsFloat();
            }
            if (parameterType == typeof(string))
            {
                return value.AsString();
            }
            if (parameterType.IsEnum)
            {
                if (value.Kind == FilterValueKind.Int)
                {
                    return Enum.ToObject(parameterType, value.AsInt());
                }
                return Enum.Parse(parameterType, value.AsString(), ignoreCase: true);
            }
            return value.AsObject();
        }
    }
}
