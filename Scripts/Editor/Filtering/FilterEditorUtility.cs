#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>Результат проверки выражения в редакторе.</summary>
    internal readonly struct FilterValidationResult
    {
        public FilterValidationResult(IReadOnlyList<FilterDiagnostic> diagnostics, bool isApplicable)
        {
            Diagnostics = diagnostics;
            IsApplicable = isApplicable;
        }

        public IReadOnlyList<FilterDiagnostic> Diagnostics { get; }

        /// <summary>Для привязанного контекста: выражение вообще применимо к нему.</summary>
        public bool IsApplicable { get; }

        public bool HasErrors
        {
            get
            {
                for (int i = 0; i < Diagnostics.Count; i += 1)
                {
                    if (Diagnostics[i].IsError)
                    {
                        return true;
                    }
                }
                return false;
            }
        }
    }

    /// <summary>Общее состояние редакторных инструментов фильтра: реестр, проверка, примеры.</summary>
    internal static class FilterEditorUtility
    {
        private static FilterRegistry? _registry;

        /// <summary>Реестр, собранный сканированием загруженных сборок. Сбрасывается кнопкой «Обновить».</summary>
        public static FilterRegistry Registry => _registry ??= CreateRegistry();

        /// <summary>Сбрасывает кэш реестра и возвращает новый.</summary>
        public static FilterRegistry Rescan()
        {
            _registry = null;
            return Registry;
        }

        /// <summary>Открывает окно консоли с подставленным выражением.</summary>
        public static void OpenConsole(string expression) => FilterConsoleWindow.Show(expression);

        /// <summary>Склеивает диагностики в один текст для HelpBox и окна.</summary>
        public static string FormatDiagnostics(IReadOnlyList<FilterDiagnostic> diagnostics)
        {
            if ((diagnostics == null) || (diagnostics.Count == 0))
            {
                return string.Empty;
            }

            var builder = new StringBuilder();
            for (int i = 0; i < diagnostics.Count; i += 1)
            {
                FilterDiagnostic diagnostic = diagnostics[i];
                if (builder.Length > 0)
                {
                    builder.Append('\n');
                }
                builder.Append(diagnostic.Severity == FilterSeverity.Error ? "Ошибка: " : "Предупреждение: ");
                builder.Append(diagnostic.Message);
            }
            return builder.ToString();
        }

        /// <summary>
        /// Проверяет выражение: при известном контексте — с привязкой к нему,
        /// иначе только синтаксис, имена и типы.
        /// </summary>
        public static FilterValidationResult ValidateForContext(
            string expression,
            Type? contextType,
            FilterRegistry registry)
        {
            if ((contextType == null) || !typeof(IFilterContext).IsAssignableFrom(contextType))
            {
                return new FilterValidationResult(FilterCompiler.Validate(expression, registry), true);
            }

            try
            {
                MethodInfo? compile = typeof(FilterCompiler).GetMethod(
                    nameof(FilterCompiler.Compile),
                    BindingFlags.Public | BindingFlags.Static);
                object? program = compile?.MakeGenericMethod(contextType)
                    .Invoke(null, new object?[] { expression, registry, null });
                if (program == null)
                {
                    return new FilterValidationResult(FilterCompiler.Validate(expression, registry), true);
                }

                Type programType = program.GetType();
                bool hasErrors = (bool)(programType.GetProperty("HasErrors")?.GetValue(program) ?? true);
                bool isApplicable = (bool)(programType.GetProperty("IsApplicable")?.GetValue(program) ?? true);
                if (hasErrors)
                {
                    var diagnostics = programType.GetProperty("Diagnostics")?.GetValue(program)
                        as IReadOnlyList<FilterDiagnostic>;
                    return new FilterValidationResult(diagnostics ?? Array.Empty<FilterDiagnostic>(), isApplicable);
                }
                return new FilterValidationResult(Array.Empty<FilterDiagnostic>(), isApplicable);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Фильтры: не удалось проверить выражение под {contextType.Name}: {exception.Message}");
                return new FilterValidationResult(FilterCompiler.Validate(expression, registry), true);
            }
        }

        /// <summary>
        /// Готовые примеры под текущий реестр и контекст: одиночные вызовы, комбинация через all,
        /// вызов со значением. Нужны, чтобы понять язык без чтения README.
        /// </summary>
        public static IReadOnlyList<string> SuggestExamples(FilterRegistry registry, Type? contextType, int limit = 6)
        {
            var zeroArgumentBools = new List<FilterMethodInfo>();
            var zeroArgumentValues = new List<FilterMethodInfo>();
            var oneArgument = new List<FilterMethodInfo>();

            IReadOnlyList<FilterMethodInfo> methods = registry.Methods;
            for (int i = 0; i < methods.Count; i += 1)
            {
                FilterMethodInfo method = methods[i];
                if (!IsApplicableTo(method, contextType))
                {
                    continue;
                }
                if (method.ArgumentCount == 0)
                {
                    if (method.ReturnType == typeof(bool))
                    {
                        zeroArgumentBools.Add(method);
                    }
                    else
                    {
                        zeroArgumentValues.Add(method);
                    }
                }
                else if (method.ArgumentCount == 1)
                {
                    oneArgument.Add(method);
                }
            }

            var examples = new List<string>();
            for (int i = 0; (i < zeroArgumentBools.Count) && (examples.Count < limit); i += 1)
            {
                examples.Add($"{zeroArgumentBools[i].Name}()");
            }
            if ((zeroArgumentBools.Count >= 2) && (examples.Count < limit))
            {
                examples.Add($"all({zeroArgumentBools[0].Name}(), {zeroArgumentBools[1].Name}())");
            }
            if ((zeroArgumentBools.Count >= 2) && (examples.Count < limit))
            {
                examples.Add($"any({zeroArgumentBools[0].Name}(), {zeroArgumentBools[1].Name}())");
            }
            for (int i = 0; (i < oneArgument.Count) && (examples.Count < limit); i += 1)
            {
                FilterMethodInfo method = oneArgument[i];
                string argument = method.ParameterTypes[0] == typeof(string) ? "\"text\"" : "1";
                examples.Add($"{method.Name}({argument})");
            }
            if ((zeroArgumentValues.Count >= 1) && (oneArgument.Count >= 1) && (examples.Count < limit))
            {
                FilterMethodInfo value = zeroArgumentValues[0];
                for (int i = 0; i < oneArgument.Count; i += 1)
                {
                    FilterMethodInfo method = oneArgument[i];
                    if (method.ParameterTypes[0] != value.ReturnType)
                    {
                        continue;
                    }
                    examples.Add($"{method.Name}({value.Name}())");
                    break;
                }
            }
            return examples;
        }

        /// <summary>
        /// Пробует собрать выражение под каждый известный тип события и универсальный контекст.
        /// Возвращает строки вида «Gameplay/ItemTaken: применимо» — для окна и drawer'а.
        /// </summary>
        public static IReadOnlyList<string> DescribeApplicability(string expression, FilterRegistry registry)
        {
            var lines = new List<string>();
            if (string.IsNullOrWhiteSpace(expression) || (registry == null))
            {
                return lines;
            }

            MethodInfo? compile = typeof(FilterCompiler).GetMethod(
                nameof(FilterCompiler.Compile),
                BindingFlags.Public | BindingFlags.Static);
            if (compile == null)
            {
                return lines;
            }

            IReadOnlyList<Type> eventTypes = registry.EventTypes;
            for (int i = 0; i < eventTypes.Count; i += 1)
            {
                Type eventType = eventTypes[i];
                Type contextType = typeof(EventContext<>).MakeGenericType(eventType);
                lines.Add(Describe(compile, contextType, expression, registry, registry.GetEventName(eventType)));
            }

            lines.Add(DescribeUniversal(expression, registry));
            return lines;
        }

        private static string Describe(
            MethodInfo compile,
            Type contextType,
            string expression,
            FilterRegistry registry,
            string label)
        {
            try
            {
                object? program = compile.MakeGenericMethod(contextType)
                    .Invoke(null, new object?[] { expression, registry, null });
                return $"{label}: {DescribeProgram(program)}";
            }
            catch (Exception exception)
            {
                return $"{label}: не удалось проверить ({exception.GetType().Name})";
            }
        }

        private static string DescribeUniversal(string expression, FilterRegistry registry)
        {
            try
            {
                FilterProgram<BoxedFilterContext> program = FilterCompiler.Compile<BoxedFilterContext>(
                    expression,
                    registry);
                return $"универсальный контекст: {DescribeProgram(program)}";
            }
            catch (Exception exception)
            {
                return $"универсальный контекст: не удалось проверить ({exception.GetType().Name})";
            }
        }

        private static string DescribeProgram(object? program)
        {
            if (program == null)
            {
                return "нет результата";
            }

            Type type = program.GetType();
            bool hasErrors = (bool)(type.GetProperty("HasErrors")?.GetValue(program) ?? true);
            bool isApplicable = (bool)(type.GetProperty("IsApplicable")?.GetValue(program) ?? false);
            if (hasErrors)
            {
                return "ошибка";
            }
            return isApplicable ? "применимо" : "не применимо";
        }

        private static bool IsApplicableTo(FilterMethodInfo method, Type? contextType)
        {
            if (contextType == null)
            {
                return true;
            }
            return (method.ContextType == null)
                || (method.ContextType == contextType)
                || (method.ContextType == typeof(IFilterContext));
        }

        private static FilterRegistry CreateRegistry()
        {
            var registry = new FilterRegistry();
            IReadOnlyList<FilterDiagnostic> diagnostics = registry.ScanAppDomain();

            int errors = 0;
            for (int i = 0; i < diagnostics.Count; i += 1)
            {
                if (diagnostics[i].IsError)
                {
                    errors += 1;
                }
            }
            if (errors > 0)
            {
                Debug.LogWarning(
                    $"Фильтры: {errors} метод(ов) с [FilterFunction] не зарегистрированы. "
                    + "Подробности — в окне Tools/PostEnot/Event Filters.");
            }
            return registry;
        }
    }
}
