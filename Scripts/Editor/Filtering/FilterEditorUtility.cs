#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>Общее состояние редакторных инструментов фильтра: кэш реестра, форматирование, применимость.</summary>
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
