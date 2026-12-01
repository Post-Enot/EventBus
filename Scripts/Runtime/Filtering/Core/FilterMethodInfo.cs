#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Разрешённая функция фильтра: как она называется в языке, какой контекст принимает
    /// и какие у неё параметры после контекста.
    /// </summary>
    public sealed class FilterMethodInfo
    {
        internal FilterMethodInfo(
            MethodInfo method,
            string name,
            string? description,
            string? category,
            string[] aliases,
            Type? contextType,
            Type[] parameterTypes)
        {
            Method = method;
            Name = name;
            Description = description;
            Category = category;
            Aliases = aliases;
            ContextType = contextType;
            ParameterTypes = parameterTypes;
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

        /// <summary>Тип первого параметра-контекста или <see langword="null"/> для контекст-свободной функции.</summary>
        public Type? ContextType { get; }

        /// <summary>Функция принимает контекст первым параметром.</summary>
        public bool HasContext => ContextType != null;

        /// <summary>Типы параметров после контекста — столько аргументов ждёт выражение.</summary>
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

        /// <summary>Подпись с указанием контекста — для окна и подсказок.</summary>
        public string SignatureWithContext
        {
            get
            {
                string context = ContextType != null ? $"in {ContextType.Name}" : "без контекста";
                return ParametersOnly.Length == 0 ? $"{Name}({context})" : $"{Name}({context}; {ParametersOnly})";
            }
        }

        private string ParametersOnly
        {
            get
            {
                var builder = new StringBuilder();
                for (int i = 0; i < ParameterTypes.Count; i += 1)
                {
                    if (i > 0)
                    {
                        builder.Append(", ");
                    }
                    builder.Append(ParameterTypes[i].Name);
                }
                return builder.ToString();
            }
        }

        /// <inheritdoc />
        public override string ToString() => SignatureWithContext;
    }
}
