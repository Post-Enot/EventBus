#nullable enable

using System.Collections.Generic;
using PostEnot.Toolkits.EventManagement.Filtering;
using UnityEditor;
using UnityEngine;

namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>
    /// Окно разработчика: список функций с типами контекста, проверка выражения
    /// и сведения о применимости к известным событиям.
    /// </summary>
    public sealed class FilterConsoleWindow : EditorWindow
    {
        private const float FunctionColumnWidth = 300.0f;

        private string _expression = string.Empty;
        private string _functionFilter = string.Empty;
        private string _diagnosticsText = string.Empty;
        private List<string> _applicability = new();
        private Vector2 _functionScroll;
        private Vector2 _resultScroll;
        private bool _hasResult;

        /// <summary>Открывает окно с пустым выражением.</summary>
        [MenuItem("Tools/PostEnot/Event Filters")]
        public static void Open() => Show(string.Empty);

        /// <summary>Открывает окно с подставленным выражением.</summary>
        public static FilterConsoleWindow Show(string expression)
        {
            FilterConsoleWindow window = GetWindow<FilterConsoleWindow>("Event Filters");
            window.minSize = new Vector2(760.0f, 440.0f);
            window._expression = expression ?? string.Empty;
            window.Show();
            return window;
        }

        private void OnGUI()
        {
            FilterRegistry registry = FilterEditorUtility.Registry;
            DrawToolbar(registry);

            EditorGUILayout.BeginHorizontal();
            DrawFunctionColumn(registry);
            DrawExpressionColumn(registry);
            EditorGUILayout.EndHorizontal();
        }

        private void DrawToolbar(FilterRegistry registry)
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label($"Functions: {registry.Methods.Count}", EditorStyles.miniLabel);
            GUILayout.Label($"Events: {registry.EventTypes.Count}", EditorStyles.miniLabel);
            if (GUILayout.Button("Refresh", EditorStyles.toolbarButton, GUILayout.Width(74.0f)))
            {
                _ = FilterEditorUtility.Rescan();
            }
            GUILayout.FlexibleSpace();
            GUILayout.Label(
                $"Scan issues: {registry.ScanDiagnostics.Count}",
                EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
        }

        private void DrawFunctionColumn(FilterRegistry registry)
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(FunctionColumnWidth));
            _functionFilter = EditorGUILayout.TextField(_functionFilter, EditorStyles.toolbarSearchField);
            _functionScroll = EditorGUILayout.BeginScrollView(_functionScroll, GUILayout.ExpandHeight(true));

            IReadOnlyList<FilterMethodInfo> methods = registry.Methods;
            for (int i = 0; i < methods.Count; i += 1)
            {
                FilterMethodInfo method = methods[i];
                if (!Matches(method, _functionFilter))
                {
                    continue;
                }
                string category = string.IsNullOrEmpty(method.Category) ? string.Empty : $"[{method.Category}] ";
                GUIContent content = new(
                    $"{category}{method.SignatureWithContext}",
                    method.Description ?? method.DisplayName);
                if (GUILayout.Button(content, EditorStyles.miniButton))
                {
                    InsertFunction(method.Name);
                }
            }

            EditorGUILayout.Space(4.0f);
            EditorGUILayout.LabelField("Scan issues", EditorStyles.boldLabel);
            IReadOnlyList<FilterDiagnostic> scan = registry.ScanDiagnostics;
            for (int i = 0; i < scan.Count; i += 1)
            {
                EditorGUILayout.HelpBox(scan[i].Message, MessageType.Warning);
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void DrawExpressionColumn(FilterRegistry registry)
        {
            EditorGUILayout.BeginVertical();
            EditorGUILayout.LabelField("Expression", EditorStyles.boldLabel);
            _expression = EditorGUILayout.TextArea(_expression, EditorStyles.textArea, GUILayout.MinHeight(56.0f));

            if (GUILayout.Button("Validate"))
            {
                Check(registry);
            }

            if (!_hasResult)
            {
                EditorGUILayout.EndVertical();
                return;
            }

            _resultScroll = EditorGUILayout.BeginScrollView(_resultScroll, GUILayout.ExpandHeight(true));
            if (!string.IsNullOrEmpty(_diagnosticsText))
            {
                EditorGUILayout.HelpBox(
                    _diagnosticsText,
                    _diagnosticsText.StartsWith("Error") ? MessageType.Error : MessageType.Info);
            }
            else
            {
                EditorGUILayout.HelpBox("Syntax and literals are valid.", MessageType.Info);
            }

            EditorGUILayout.LabelField("Applicability", EditorStyles.boldLabel);
            for (int i = 0; i < _applicability.Count; i += 1)
            {
                EditorGUILayout.LabelField(_applicability[i], EditorStyles.miniLabel);
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void Check(FilterRegistry registry)
        {
            _hasResult = true;
            _applicability = new List<string>(FilterEditorUtility.DescribeApplicability(_expression, registry));

            IReadOnlyList<FilterDiagnostic> diagnostics = FilterCompiler.Validate(_expression, registry);
            bool hasErrors = false;
            for (int i = 0; i < diagnostics.Count; i += 1)
            {
                hasErrors |= diagnostics[i].IsError;
            }
            _diagnosticsText = hasErrors ? FilterEditorUtility.FormatDiagnostics(diagnostics) : string.Empty;
        }

        private void InsertFunction(string name)
        {
            if (!string.IsNullOrEmpty(_expression) && !char.IsWhiteSpace(_expression[_expression.Length - 1]))
            {
                _expression += " ";
            }
            _expression += $"{name}(";
            Repaint();
        }

        private static bool Matches(FilterMethodInfo method, string filter)
        {
            if (string.IsNullOrWhiteSpace(filter))
            {
                return true;
            }
            return method.Name.IndexOf(filter, System.StringComparison.OrdinalIgnoreCase) >= 0
                || method.DisplayName.IndexOf(filter, System.StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
