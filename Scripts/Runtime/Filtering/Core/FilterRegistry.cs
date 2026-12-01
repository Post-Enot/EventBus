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
        private readonly List<FilterMethodInfo> _methods = new();
        private readonly Dictionary<string, List<FilterMethodInfo>> _methodsByName = new(StringComparer.OrdinalIgnoreCase);
        private readonly List<FilterDiagnostic> _scanDiagnostics = new();
        private readonly List<Type> _eventTypes = new();
        private readonly Dictionary<Type, string> _eventNames = new();
        private readonly Dictionary<string, List<Type>> _eventsByName = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<Type> _registeredEvents = new();

        /// <summary>Все зарегистрированные функции.</summary>
        public IReadOnlyList<FilterMethodInfo> Methods => _methods;

        /// <summary>Проблемы, найденные при последнем сканировании сборок.</summary>
        public IReadOnlyList<FilterDiagnostic> ScanDiagnostics => _scanDiagnostics;

        /// <summary>Известные типы событий (для <c>event_is</c> и редакторного окна).</summary>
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

            string displayName = string.IsNullOrWhiteSpace(menuName) ? type.Name : menuName!;
            _eventTypes.Add(type);
            _eventNames[type] = displayName;
            RegisterEventName(displayName, type);
            RegisterEventName(type.Name, type);
            if (!string.IsNullOrEmpty(type.FullName))
            {
                RegisterEventName(type.FullName!, type);
            }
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

        /// <summary>Типы событий с указанным именем (меню-имя, короткое или полное; без учёта регистра).</summary>
        public IReadOnlyList<Type> GetEventTypes(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return Array.Empty<Type>();
            }
            return _eventsByName.TryGetValue(name, out List<Type>? list)
                ? list
                : Array.Empty<Type>();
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

        private void RegisterEventName(string name, Type type)
        {
            if (string.IsNullOrEmpty(name))
            {
                return;
            }
            if (!_eventsByName.TryGetValue(name, out List<Type>? list))
            {
                list = new List<Type>();
                _eventsByName.Add(name, list);
            }
            if (!list.Contains(type))
            {
                list.Add(type);
            }
        }

        private void AddMethod(FilterMethodInfo info, List<FilterDiagnostic> diagnostics)
        {
            IReadOnlyList<FilterMethodInfo> existing = GetMethods(info.Name);
            for (int i = 0; i < existing.Count; i += 1)
            {
                if (existing[i].ArgumentCount == info.ArgumentCount)
                {
                    diagnostics.Add(new FilterDiagnostic(
                        FilterSeverity.Error,
                        FilterDiagnosticCodes.DuplicateFunction,
                        $"Функция '{info.Signature}' уже объявлена в {existing[i].DeclaringType.Name}.",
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
            if (method.ReturnType != typeof(bool))
            {
                Report(diagnostics, $"Метод {location}: функция фильтра должна возвращать bool.");
                return null;
            }

            ParameterInfo[] parameters = method.GetParameters();
            if (parameters.Length == 0)
            {
                Report(diagnostics, $"Метод {location}: первым параметром должен идти FilterContext.");
                return null;
            }

            ParameterInfo contextParameter = parameters[0];
            Type contextType = contextParameter.ParameterType;
            bool isByRef = contextType.IsByRef;
            if (isByRef)
            {
                contextType = contextType.GetElementType()!;
            }
            if (contextType != typeof(FilterContext))
            {
                Report(diagnostics, $"Метод {location}: первым параметром должен идти FilterContext.");
                return null;
            }
            if (contextParameter.IsOut || (isByRef && !contextParameter.IsIn))
            {
                Report(diagnostics, $"Метод {location}: контекст нельзя передавать через ref или out (используйте in).");
                return null;
            }

            var parameterTypes = new Type[parameters.Length - 1];
            for (int i = 1; i < parameters.Length; i += 1)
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
                if (!IsSupportedParameterType(parameterType))
                {
                    Report(
                        diagnostics,
                        $"Метод {location}: тип параметра '{parameterType.Name}' не поддерживается "
                        + "(bool, int, long, float, double, string, enum).");
                    return null;
                }
                parameterTypes[i - 1] = parameterType;
            }

            FilterFunctionAttribute? attribute = method.GetCustomAttribute<FilterFunctionAttribute>();
            string name = attribute?.Name ?? FilterNaming.ToSnakeCase(method.Name);
            if (!IsValidName(name))
            {
                Report(diagnostics, $"Метод {location}: '{name}' не годится как имя функции.");
                return null;
            }

            FilterMethodInvoker invoker = CreateInvoker(method, parameterTypes, isByRef);
            return new FilterMethodInfo(
                method,
                name,
                attribute?.Description,
                attribute?.Category,
                attribute?.Aliases ?? Array.Empty<string>(),
                parameterTypes,
                invoker);
        }

        private static FilterMethodInvoker CreateInvoker(MethodInfo method, Type[] parameterTypes, bool contextIsIn)
        {
            if (parameterTypes.Length == 0)
            {
                try
                {
                    if (contextIsIn)
                    {
                        var callback = (FilterMethodCallback)Delegate.CreateDelegate(
                            typeof(FilterMethodCallback),
                            method);
                        return new FilterMethodDelegateInvoker(callback);
                    }

                    var valueCallback = (FilterMethodValueCallback)Delegate.CreateDelegate(
                        typeof(FilterMethodValueCallback),
                        method);
                    return new FilterMethodValueDelegateInvoker(valueCallback);
                }
                catch (ArgumentException)
                {
                    // Не удалось связать делегат — уходим на рефлексию, это не ошибка конфигурации.
                }
            }
            return new FilterMethodReflectionInvoker(method, parameterTypes);
        }

        private static bool IsSupportedParameterType(Type type)
            => (type == typeof(bool))
            || (type == typeof(int))
            || (type == typeof(long))
            || (type == typeof(float))
            || (type == typeof(double))
            || (type == typeof(string))
            || type.IsEnum;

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
