#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>Общее состояние редакторных инструментов фильтра: реестр и проверка.</summary>
    internal static class FilterEditorUtility
    {
        private static FilterRegistry? _registry;

        /// <summary>Реестр, собранный сканированием загруженных сборок.</summary>
        public static FilterRegistry Registry => _registry ??= CreateRegistry();

        /// <summary>Склеивает диагностики в один текст для HelpBox.</summary>
        public static string FormatDiagnostics(IReadOnlyList<FilterDiagnostic> diagnostics)
        {
            if ((diagnostics == null) || (diagnostics.Count == 0))
            {
                return string.Empty;
            }

            StringBuilder builder = new();
            for (int i = 0; i < diagnostics.Count; i += 1)
            {
                FilterDiagnostic diagnostic = diagnostics[i];
                if (builder.Length > 0)
                {
                    builder.Append('\n');
                }
                builder.Append(diagnostic.Severity == FilterSeverity.Error ? "Error: " : "Warning: ");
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
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new[] { typeof(string), typeof(FilterRegistry) },
                    null);
                object? program = compile?.MakeGenericMethod(contextType)
                    .Invoke(null, new object?[] { expression, registry });
                if (program == null)
                {
                    return new FilterValidationResult(FilterCompiler.Validate(expression, registry), true);
                }

                Type programType = program.GetType();
                bool hasErrors = (bool)(programType.GetProperty("HasErrors")?.GetValue(program) ?? true);
                bool isApplicable = (bool)(programType.GetProperty("IsApplicable")?.GetValue(program) ?? true);
                if (hasErrors)
                {
                    IReadOnlyList<FilterDiagnostic>? diagnostics = programType.GetProperty("Diagnostics")?.GetValue(program)
                        as IReadOnlyList<FilterDiagnostic>;
                    return new FilterValidationResult(diagnostics ?? Array.Empty<FilterDiagnostic>(), isApplicable);
                }
                return new FilterValidationResult(Array.Empty<FilterDiagnostic>(), isApplicable);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Filters: failed to validate the expression for {contextType.Name}: {exception.Message}");
                return new FilterValidationResult(FilterCompiler.Validate(expression, registry), true);
            }
        }

        private static FilterRegistry CreateRegistry()
        {
            FilterRegistry registry = new();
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
                Debug.LogWarning($"Filters: {errors} method(s) with [FilterFunction] were not registered.");
            }
            return registry;
        }
    }
}
