#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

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

        /// <summary>
        /// Имена, которые нельзя занимать функцией: встроенные <c>all</c>/<c>any</c>/<c>none</c>/<c>not</c>/<c>if</c>
        /// обрабатываются биндером раньше реестра, а <c>true</c>/<c>false</c> разбираются как литералы —
        /// функция с таким именем была бы недостижима из выражения.
        /// </summary>
        private static readonly string[] ReservedNames = { "all", "any", "none", "not", "if", "true", "false" };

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
                List<string> names = new(_methods.Count);
                for (int i = 0; i < _methods.Count; i += 1)
                {
                    names.Add(_methods[i].Name);
                }
                return names;
            }
        }

        /// <summary>
        /// Куда писать ошибки сканирования: дубли имён, зарезервированные имена, неверные сигнатуры.
        /// По умолчанию — <see cref="Debug.LogError(object)"/>. Присвойте <see langword="null"/>, чтобы молчать
        /// (например, в тестах, где невалидные функции объявлены намеренно).
        /// </summary>
        public Action<string>? ErrorLogger { get; set; } = message => Debug.LogError(message);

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

            List<FilterDiagnostic> diagnostics = new();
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
            LogErrors(diagnostics);
            return diagnostics;
        }

        /// <summary>
        /// Сканирует все загруженные сборки: функции по атрибуту и известные типы событий.
        /// Для редактора и тестов; в рантайме лучше явный список сборок.
        /// </summary>
        public IReadOnlyList<FilterDiagnostic> ScanAppDomain()
        {
            List<FilterDiagnostic> diagnostics = new();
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
            IReadOnlyList<string> names = info.RegistrationNames;
            for (int i = 0; i < names.Count; i += 1)
            {
                FilterMethodInfo? clash = FindClash(names[i], info);
                if (clash == null)
                {
                    continue;
                }
                diagnostics.Add(new FilterDiagnostic(
                    FilterSeverity.Error,
                    FilterDiagnosticCodes.DuplicateFunction,
                    $"Function '{info.SignatureWithContext}' conflicts with '{clash.SignatureWithContext}' "
                    + $"in {clash.DeclaringType.Name}: the name '{names[i]}' is already taken by another function.",
                    0,
                    0));
                return;
            }

            _methods.Add(info);
            for (int i = 0; i < names.Count; i += 1)
            {
                RegisterName(names[i], info);
            }
        }

        /// <summary>
        /// Функция с тем же именем, арностью и контекстом: выражение не смогло бы выбрать одну из них.
        /// Разные контексты при одном имени разрешены — их различает подбор перегрузки.
        /// </summary>
        private FilterMethodInfo? FindClash(string name, FilterMethodInfo info)
        {
            IReadOnlyList<FilterMethodInfo> existing = GetMethods(name);
            for (int i = 0; i < existing.Count; i += 1)
            {
                FilterMethodInfo other = existing[i];
                if ((other.ArgumentCount == info.ArgumentCount) && (other.ContextType == info.ContextType))
                {
                    return other;
                }
            }
            return null;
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

        private void LogErrors(List<FilterDiagnostic> diagnostics)
        {
            Action<string>? logger = ErrorLogger;
            if (logger == null)
            {
                return;
            }
            for (int i = 0; i < diagnostics.Count; i += 1)
            {
                FilterDiagnostic diagnostic = diagnostics[i];
                if (diagnostic.IsError)
                {
                    logger($"[Filters] {diagnostic.Message}");
                }
            }
        }

        private static FilterMethodInfo? CreateMethod(MethodInfo method, List<FilterDiagnostic> diagnostics)
        {
            string location = $"{method.DeclaringType?.Name}.{method.Name}";

            if (!method.IsPublic || !method.IsStatic)
            {
                Report(diagnostics, $"Method {location}: a filter function must be public static.");
                return null;
            }
            if (method.IsGenericMethodDefinition || method.ContainsGenericParameters)
            {
                Report(diagnostics, $"Method {location}: generic functions are not supported.");
                return null;
            }
            if (!IsSupportedType(method.ReturnType))
            {
                Report(
                    diagnostics,
                    $"Method {location}: return type '{method.ReturnType.Name}' is not supported "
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
                        Report(diagnostics, $"Method {location}: the context cannot be passed by ref or out (use in).");
                        return null;
                    }
                    contextType = parameterType;
                    firstArgumentIndex = 1;
                }
            }

            Type[] parameterTypes = new Type[parameters.Length - firstArgumentIndex];
            for (int i = firstArgumentIndex; i < parameters.Length; i += 1)
            {
                ParameterInfo parameter = parameters[i];
                if (parameter.ParameterType.IsByRef || parameter.IsOut)
                {
                    Report(diagnostics, $"Method {location}: parameter '{parameter.Name}' cannot be ref/out.");
                    return null;
                }
                if (parameter.GetCustomAttribute<ParamArrayAttribute>() != null)
                {
                    Report(diagnostics, $"Method {location}: params arrays are not supported.");
                    return null;
                }
                Type parameterType = parameter.ParameterType;
                if (!IsSupportedType(parameterType))
                {
                    Report(
                        diagnostics,
                        $"Method {location}: parameter type '{parameterType.Name}' is not supported "
                        + "(bool, int, uint, long, ulong, float, double, string, char).");
                    return null;
                }
                parameterTypes[i - firstArgumentIndex] = parameterType;
            }

            if (parameterTypes.Length > MaxFunctionArguments)
            {
                Report(
                    diagnostics,
                    $"Method {location}: more than {MaxFunctionArguments} parameters are not supported.");
                return null;
            }

            FilterFunctionAttribute? attribute = method.GetCustomAttribute<FilterFunctionAttribute>();
            string name = attribute?.Name ?? FilterNaming.ToSnakeCase(method.Name);
            if (!IsValidName(name))
            {
                Report(diagnostics, $"Method {location}: '{name}' is not a valid function name.");
                return null;
            }
            if (IsReservedName(name) || IsReservedName(method.Name))
            {
                ReportReserved(diagnostics, location, IsReservedName(name) ? name : method.Name);
                return null;
            }

            string[] aliases = attribute?.Aliases ?? Array.Empty<string>();
            for (int i = 0; i < aliases.Length; i += 1)
            {
                string alias = aliases[i];
                if (string.IsNullOrWhiteSpace(alias))
                {
                    continue;
                }
                if (!IsValidName(alias))
                {
                    Report(diagnostics, $"Method {location}: alias '{alias}' is not a valid function name.");
                    return null;
                }
                if (IsReservedName(alias))
                {
                    ReportReserved(diagnostics, location, alias);
                    return null;
                }
            }

            return new FilterMethodInfo(
                method,
                name,
                attribute?.Description,
                attribute?.Category,
                aliases,
                attribute?.HasSideEffects ?? false,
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

        private static bool IsReservedName(string name)
        {
            for (int i = 0; i < ReservedNames.Length; i += 1)
            {
                if (string.Equals(name, ReservedNames[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static void ReportReserved(List<FilterDiagnostic> diagnostics, string location, string name)
            => diagnostics.Add(new FilterDiagnostic(
                FilterSeverity.Error,
                FilterDiagnosticCodes.ReservedFunctionName,
                $"Method {location}: the name '{name}' is reserved for a built-in "
                + "(all, any, none, not, if) or a literal (true, false).",
                0,
                0));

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
                List<Type> types = new();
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
