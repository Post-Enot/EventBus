#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>Общее состояние редакторных инструментов фильтра: реестр и проверка.</summary>
    internal static class FilterEditorUtility
    {
        private const int MonoFontSize = 12;

        /// <summary>Порядок подбора системного моноширинного шрифта для кода.</summary>
        private static readonly string[] MonoFonts =
        {
            "Consolas",
            "Cascadia Mono",
            "Roboto Mono",
            "Menlo",
            "DejaVu Sans Mono",
            "Courier New"
        };

        private static FilterRegistry? _registry;
        private static FontDefinition? _monoFont;
        private static bool _monoFontResolved;

        /// <summary>
        /// Моноширинный шрифт для полей с кодом: первый доступный системный из <see cref="MonoFonts"/>.
        /// В проект ничего не добавляется; <see langword="null"/>, если система не дала ни одного.
        /// </summary>
        public static FontDefinition? MonoFont
        {
            get
            {
                if (!_monoFontResolved)
                {
                    _monoFont = ResolveMonoFont();
                    _monoFontResolved = _monoFont.HasValue;
                }
                return _monoFont;
            }
        }

        /// <summary>Переводит элемент и всех его текстовых потомков на моноширинный шрифт кода.</summary>
        public static void ApplyMonoFont(VisualElement? element)
        {
            FontDefinition? font = MonoFont;
            if ((element == null) || !font.HasValue)
            {
                return;
            }
            foreach (TextElement text in element.Query<TextElement>().Build())
            {
                text.style.unityFontDefinition = font.Value;
            }
        }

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
            // Ошибки сканирования (дубли имён, зарезервированные имена, плохие сигнатуры)
            // реестр пишет сам через ErrorLogger, поэтому отдельная сводка здесь не нужна.
            _ = registry.ScanAppDomain();
            return registry;
        }

        private static FontDefinition? ResolveMonoFont()
        {
            // Системный шрифт, а не встроенный файл редактора: Font.CreateDynamicFontFromOSFont
            // не ходит в ресурсы, поэтому ничего не пишет в консоль и не зависит от их готовности.
            Font? font = Font.CreateDynamicFontFromOSFont(MonoFonts, MonoFontSize);
            return (font == null) ? null : FontDefinition.FromFont(font);
        }
    }
}
