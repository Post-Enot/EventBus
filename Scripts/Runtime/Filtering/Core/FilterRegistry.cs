#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Реестр функций фильтра и известных типов событий. Сканирует сборки по атрибуту
    /// <see cref="FilterFunctionAttribute"/> и разрешает имена, использованные в выражениях.
    /// </summary>
    /// <remarks>
    /// Экземпляр реестра — обычный объект без статики: его создаёт и хранит проект-потребитель,
    /// поэтому доменная перезагрузка не оставляет устаревшего состояния.
    /// </remarks>
    public sealed class FilterRegistry
    {
        /// <summary>Сколько параметров (без контекста) может быть у функции.</summary>
        public const int MaxFunctionArguments = 6;

        private readonly List<FilterMethodInfo> _methods = new();
        private readonly Dictionary<string, List<FilterMethodInfo>> _methodsByName = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<FilterDiagnostic> _scanDiagnostics = new();
        private readonly List<Type> _eventTypes = new();
        private readonly Dictionary<Type, string> _eventNames = new();
        private readonly HashSet<Type> _registeredEvents = new();

        /// <summary>Все зарегистрированные функции.</summary>
        public IReadOnlyList<FilterMethodInfo> Methods => _methods;

        /// <summary>Проблемы, найденные при последнем сканировании сборок.</summary>
        public IReadOnlyList<FilterDiagnostic> ScanDiagnostics => _scanDiagnostics;

        /// <summary>Известные типы событий (для редакторного окна и сведений о применимости).</summary>
        public IReadOnlyList<Type> EventTypes => _eventTypes;

        /// <summary>Имена всех функций — для подсказок и редакторного окна.</summary>
        public IReadOnlyList<string> FunctionNames
        {
            get
            {
                var names = new List<string>(_methods.Count);
                for (int i = 0; i < _methods.Count; i += 1)
                {
                    names.Add(_methods[i].Name);
                }
                return names;
            }
        }

        /// <summary>Сканирует сборку и добавляет найденные функции.</summary>
        /// <param name="assembly">Сборка проекта-потребителя.</param>
        /// <returns>Диагностики по методам, которые не удалось зарегистрировать.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="assembly"/> равен <see langword="null"/>.</exception>
        public IReadOnlyList<FilterDiagnostic> Scan(Assembly assembly)
        {
            if (assembly == null)
            {
                throw new ArgumentNullException(nameof(assembly));
            }

            var diagnostics = new List<FilterDiagnostic>();
            Type[] types = GetTypes(assembly);
            for (int i = 0; i < types.Length; i += 1)
            {
                Type type = types[i];
                if (type == null)
                {
                    continue;
                }

                MethodInfo[] methods;
                try
                {
                    methods = type.GetMethods(
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.DeclaredOnly);
                }
                catch (Exception)
                {
                    continue;
                }

                for (int j = 0; j < methods.Length; j += 1)
                {
                    MethodInfo method = methods[j];
                    if (!method.IsDefined(typeof(FilterFunctionAttribute), inherit: false))
                    {
                        continue;
                    }
                    FilterMethodInfo? info = CreateMethod(method, diagnostics);
                    if (info != null)
                    {
                        AddMethod(info, diagnostics);
                    }
                }
            }

            _scanDiagnostics.AddRange(diagnostics);
            return diagnostics;
        }

        /// <summary>
        /// Сканирует все загруженные сборки: функции по атрибуту и известные типы событий.
        /// Для редактора и тестов; в рантайме лучше явный список сборок.
        /// </summary>
        public IReadOnlyList<FilterDiagnostic> ScanAppDomain()
        {
            var diagnostics = new List<FilterDiagnostic>();
#pragma warning disable UAC0005 // AppDomain-перебор нужен только как удобство редактора/тестов; в рантайме вызывается явный Scan(Assembly).
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
#pragma warning restore UAC0005
            for (int i = 0; i < assemblies.Length; i += 1)
            {
                Assembly assembly = assemblies[i];
                string? name = assembly.GetName().Name;
                if (string.IsNullOrEmpty(name)
                    || name.StartsWith("Unity", StringComparison.Ordinal)
                    || name.StartsWith("System", StringComparison.Ordinal)
                    || name.StartsWith("Microsoft", StringComparison.Ordinal)
                    || name.StartsWith("mscorlib", StringComparison.Ordinal)
                    || name.StartsWith("netstandard", StringComparison.Ordinal)
                    || name.StartsWith("nunit", StringComparison.Ordinal)
                    || name.EndsWith("Tests", StringComparison.Ordinal))
                {
                    // Тестовые сборки намеренно содержат невалидные функции — в редакторский реестр они не нужны.
                    continue;
                }
                diagnostics.AddRange(Scan(assembly));
                AddEventTypes(assembly);
            }
            return diagnostics;
        }

        /// <summary>Добавляет известные типы событий из сборки (все, помеченные <see cref="TypedEventAttribute"/>).</summary>
        /// <exception cref="ArgumentNullException"><paramref name="assembly"/> равен <see langword="null"/>.</exception>
        public void AddEventTypes(Assembly assembly)
        {
            if (assembly == null)
            {
                throw new ArgumentNullException(nameof(assembly));
            }

            Type[] types = GetTypes(assembly);
            for (int i = 0; i < types.Length; i += 1)
            {
                Type type = types[i];
                if ((type == null) || type.IsAbstract || type.IsGenericTypeDefinition || type.ContainsGenericParameters)
                {
                    continue;
                }
                TypedEventAttribute? attribute = type.GetCustomAttribute<TypedEventAttribute>(inherit: false);
                if (attribute == null)
                {
                    continue;
                }
                AddEventType(type, attribute.MenuName);
            }
        }

        /// <summary>Добавляет один тип события.</summary>
        /// <param name="type">Тип события.</param>
        /// <param name="menuName">Имя из <see cref="TypedEventAttribute.MenuName"/>; если пусто, берётся имя типа.</param>
        /// <exception cref="ArgumentNullException"><paramref name="type"/> равен <see langword="null"/>.</exception>
        public void AddEventType(Type type, string? menuName = null)
        {
            if (type == null)
            {
                throw new ArgumentNullException(nameof(type));
            }
            if (!_registeredEvents.Add(type))
            {
                return;
            }

            _eventTypes.Add(type);
            _eventNames[type] = string.IsNullOrWhiteSpace(menuName) ? type.Name : menuName!;
        }

        /// <summary>Функции с указанным именем (без учёта регистра), возможно с разной арностью.</summary>
        public IReadOnlyList<FilterMethodInfo> GetMethods(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return Array.Empty<FilterMethodInfo>();
            }
            return _methodsByName.TryGetValue(name, out List<FilterMethodInfo>? list)
                ? list
                : Array.Empty<FilterMethodInfo>();
        }

        /// <summary>Отображаемое имя типа события.</summary>
        public string GetEventName(Type type)
        {
            if (type == null)
            {
                return string.Empty;
            }
            return _eventNames.TryGetValue(type, out string? name) ? name : type.Name;
        }

        private void AddMethod(FilterMethodInfo info, List<FilterDiagnostic> diagnostics)
        {
            IReadOnlyList<FilterMethodInfo> existing = GetMethods(info.Name);
            for (int i = 0; i < existing.Count; i += 1)
            {
                if ((existing[i].ArgumentCount == info.ArgumentCount)
                    && (existing[i].ContextType == info.ContextType))
                {
                    diagnostics.Add(new FilterDiagnostic(
                        FilterSeverity.Error,
                        FilterDiagnosticCodes.DuplicateFunction,
                        $"Функция '{info.SignatureWithContext}' уже объявлена в {existing[i].DeclaringType.Name}.",
                        0,
                        0));
                    return;
                }
            }

            _methods.Add(info);
            RegisterName(info.Name, info);
            if (!string.Equals(info.DisplayName, info.Name, StringComparison.OrdinalIgnoreCase))
            {
                // Точное C#-имя тоже принимается: IsBook(...) работает наравне с is_book(...).
                RegisterName(info.DisplayName, info);
            }

            IReadOnlyList<string> aliases = info.Aliases;
            for (int i = 0; i < aliases.Count; i += 1)
            {
                string alias = aliases[i];
                if (string.IsNullOrWhiteSpace(alias) || string.Equals(alias, info.Name, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                RegisterName(alias, info);
            }
        }

        private void RegisterName(string name, FilterMethodInfo info)
        {
            if (!_methodsByName.TryGetValue(name, out List<FilterMethodInfo>? list))
            {
                list = new List<FilterMethodInfo>();
                _methodsByName.Add(name, list);
            }
            if (!list.Contains(info))
            {
                list.Add(info);
            }
        }

        private static FilterMethodInfo? CreateMethod(MethodInfo method, List<FilterDiagnostic> diagnostics)
        {
            string location = $"{method.DeclaringType?.Name}.{method.Name}";

            if (!method.IsPublic || !method.IsStatic)
            {
                Report(diagnostics, $"Метод {location}: функция фильтра должна быть public static.");
                return null;
            }
            if (method.IsGenericMethodDefinition || method.ContainsGenericParameters)
            {
                Report(diagnostics, $"Метод {location}: обобщённые функции не поддерживаются.");
                return null;
            }
            if (!IsSupportedType(method.ReturnType))
            {
                Report(
                    diagnostics,
                    $"Метод {location}: тип результата '{method.ReturnType.Name}' не поддерживается "
                    + "(bool, int, uint, long, ulong, float, double, string, char).");
                return null;
            }

            ParameterInfo[] parameters = method.GetParameters();
            Type? contextType = null;
            int firstArgumentIndex = 0;

            if (parameters.Length > 0)
            {
                ParameterInfo first = parameters[0];
                Type parameterType = first.ParameterType;
                bool isByRef = parameterType.IsByRef;
                if (isByRef)
                {
                    parameterType = parameterType.GetElementType()!;
                }
                if (typeof(IFilterContext).IsAssignableFrom(parameterType))
                {
                    if (first.IsOut || (isByRef && !first.IsIn))
                    {
                        Report(diagnostics, $"Метод {location}: контекст нельзя передавать через ref или out (используйте in).");
                        return null;
                    }
                    contextType = parameterType;
                    firstArgumentIndex = 1;
                }
            }

            var parameterTypes = new Type[parameters.Length - firstArgumentIndex];
            for (int i = firstArgumentIndex; i < parameters.Length; i += 1)
            {
                ParameterInfo parameter = parameters[i];
                if (parameter.ParameterType.IsByRef || parameter.IsOut)
                {
                    Report(diagnostics, $"Метод {location}: параметр '{parameter.Name}' не может быть ref/out.");
                    return null;
                }
                if (parameter.GetCustomAttribute<ParamArrayAttribute>() != null)
                {
                    Report(diagnostics, $"Метод {location}: params-массивы не поддерживаются.");
                    return null;
                }
                Type parameterType = parameter.ParameterType;
                if (!IsSupportedType(parameterType))
                {
                    Report(
                        diagnostics,
                        $"Метод {location}: тип параметра '{parameterType.Name}' не поддерживается "
                        + "(bool, int, uint, long, ulong, float, double, string, char).");
                    return null;
                }
                parameterTypes[i - firstArgumentIndex] = parameterType;
            }

            if (parameterTypes.Length > MaxFunctionArguments)
            {
                Report(
                    diagnostics,
                    $"Метод {location}: больше {MaxFunctionArguments} параметров не поддерживается.");
                return null;
            }

            FilterFunctionAttribute? attribute = method.GetCustomAttribute<FilterFunctionAttribute>();
            string name = attribute?.Name ?? FilterNaming.ToSnakeCase(method.Name);
            if (!IsValidName(name))
            {
                Report(diagnostics, $"Метод {location}: '{name}' не годится как имя функции.");
                return null;
            }

            return new FilterMethodInfo(
                method,
                name,
                attribute?.Description,
                attribute?.Category,
                attribute?.Aliases ?? Array.Empty<string>(),
                contextType,
                method.ReturnType,
                parameterTypes);
        }

        private static bool IsSupportedType(Type type)
            => (type == typeof(bool))
            || (type == typeof(int))
            || (type == typeof(uint))
            || (type == typeof(long))
            || (type == typeof(ulong))
            || (type == typeof(float))
            || (type == typeof(double))
            || (type == typeof(string))
            || (type == typeof(char));

        private static bool IsValidName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return false;
            }
            char first = name[0];
            if (!char.IsLetter(first) && (first != '_'))
            {
                return false;
            }
            for (int i = 1; i < name.Length; i += 1)
            {
                char c = name[i];
                if (!char.IsLetterOrDigit(c) && (c != '_'))
                {
                    return false;
                }
            }
            return true;
        }

        private static void Report(List<FilterDiagnostic> diagnostics, string message)
            => diagnostics.Add(new FilterDiagnostic(
                FilterSeverity.Error,
                FilterDiagnosticCodes.InvalidFunctionSignature,
                message,
                0,
                0));

        private static Type[] GetTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                var types = new List<Type>();
                for (int i = 0; i < exception.Types.Length; i += 1)
                {
                    Type? type = exception.Types[i];
                    if (type != null)
                    {
                        types.Add(type);
                    }
                }
                return types.ToArray();
            }
        }
    }
}
