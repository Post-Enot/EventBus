#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Разрешённая функция фильтра: имя, контекст, параметры после контекста и тип результата.
    /// </summary>
    public sealed class FilterMethodInfo
    {
        internal FilterMethodInfo(
            MethodInfo method,
            string name,
            string? description,
            string? category,
            string[] aliases,
            bool hasSideEffects,
            Type? contextType,
            Type returnType,
            Type[] parameterTypes)
        {
            Method = method;
            Name = name;
            Description = description;
            Category = category;
            Aliases = aliases;
            HasSideEffects = hasSideEffects;
            ContextType = contextType;
            ReturnType = returnType;
            ParameterTypes = parameterTypes;
            _registrationNames = BuildRegistrationNames(name, method.Name, aliases);
        }

        private readonly string[] _registrationNames;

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
        /// <summary>Функция объявлена как меняющая состояние: <c>[FilterFunction(HasSideEffects = true)]</c>.</summary>
        public bool HasSideEffects { get; }
        /// <summary>Тип первого параметра-контекста или <see langword="null"/> для контекст-свободной функции.</summary>
        public Type? ContextType { get; }
        /// <summary>Функция принимает контекст первым параметром.</summary>
        public bool HasContext => ContextType != null;
        /// <summary>Тип результата функции.</summary>
        public Type ReturnType { get; }
        /// <summary>Типы параметров после контекста — столько аргументов ждёт выражение.</summary>
        public IReadOnlyList<Type> ParameterTypes { get; }
        /// <summary>Сколько аргументов принимает функция в выражении.</summary>
        public int ArgumentCount => ParameterTypes.Count;
        /// <summary>Тип, в котором объявлен метод.</summary>
        public Type DeclaringType => Method.DeclaringType!;
        /// <summary>Все имена, под которыми функция ищется в реестре: каноническое, C#-имя и алиасы, без повторов.</summary>
        public IReadOnlyList<string> RegistrationNames => _registrationNames;
        /// <summary>Подпись для редакторного окна.</summary>
        public string Signature => $"{Name}({ParametersOnly}): {ReturnType.Name}";

        /// <summary>Подпись с указанием контекста — для окна и подсказок.</summary>
        public string SignatureWithContext
        {
            get
            {
                string context = ContextType != null ? $"in {ContextType.Name}" : "no context";
                return ParametersOnly.Length == 0
                    ? $"{Name}({context}): {ReturnType.Name}"
                    : $"{Name}({context}; {ParametersOnly}): {ReturnType.Name}";
            }
        }

        private string ParametersOnly
        {
            get
            {
                StringBuilder builder = new();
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

        private static string[] BuildRegistrationNames(string name, string displayName, string[] aliases)
        {
            List<string> names = new(aliases.Length + 2) { name };
            if (!string.Equals(displayName, name, StringComparison.OrdinalIgnoreCase))
            {
                names.Add(displayName);
            }
            for (int i = 0; i < aliases.Length; i += 1)
            {
                string alias = aliases[i];
                if (string.IsNullOrWhiteSpace(alias))
                {
                    continue;
                }
                bool isKnown = false;
                for (int j = 0; j < names.Count; j += 1)
                {
                    if (string.Equals(names[j], alias, StringComparison.OrdinalIgnoreCase))
                    {
                        isKnown = true;
                        break;
                    }
                }
                if (!isKnown)
                {
                    names.Add(alias);
                }
            }
            return names.ToArray();
        }
    }
}
