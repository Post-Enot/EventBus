#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Разрешённая функция фильтра: как она называется в языке, какие принимает аргументы
    /// и как вызывается. Создаётся <see cref="FilterRegistry"/> при сканировании.
    /// </summary>
    public sealed class FilterMethodInfo
    {
        private readonly FilterMethodInvoker _invoker;

        internal FilterMethodInfo(
            MethodInfo method,
            string name,
            string? description,
            string? category,
            string[] aliases,
            Type[] parameterTypes,
            FilterMethodInvoker invoker)
        {
            Method = method;
            Name = name;
            Description = description;
            Category = category;
            Aliases = aliases;
            ParameterTypes = parameterTypes;
            _invoker = invoker;
        }

        /// <summary>Имя, под которым функция доступна в выражении.</summary>
        public string Name { get; }

        /// <summary>Имя C#-метода.</summary>
        public string DisplayName => Method.Name;

        /// <summary>Метод, реализующий функцию.</summary>
        public MethodInfo Method { get; }

        /// <summary>Описание из атрибута.</summary>
        public string? Description { get; }

        /// <summary>Категория из атрибута.</summary>
        public string? Category { get; }

        /// <summary>Дополнительные имена.</summary>
        public IReadOnlyList<string> Aliases { get; }

        /// <summary>Типы параметров после контекста — ровно столько аргументов ждёт выражение.</summary>
        public IReadOnlyList<Type> ParameterTypes { get; }

        /// <summary>Сколько аргументов принимает функция в выражении.</summary>
        public int ArgumentCount => ParameterTypes.Count;

        /// <summary>Тип, в котором объявлен метод.</summary>
        public Type DeclaringType => Method.DeclaringType!;

        /// <summary>Подпись для редакторного окна.</summary>
        public string Signature
        {
            get
            {
                var builder = new StringBuilder(Name);
                builder.Append('(');
                for (int i = 0; i < ParameterTypes.Count; i += 1)
                {
                    if (i > 0)
                    {
                        builder.Append(", ");
                    }
                    builder.Append(ParameterTypes[i].Name);
                }
                builder.Append(')');
                return builder.ToString();
            }
        }

        internal FilterValue Invoke(in FilterContext context, FilterValue[] arguments)
        {
            _ = _invoker.Invoke(context, arguments, out FilterValue result);
            return result;
        }
    }
}
