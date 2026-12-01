#nullable enable

using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>Общее состояние редакторных инструментов фильтра: кэш реестра и форматирование диагностик.</summary>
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
