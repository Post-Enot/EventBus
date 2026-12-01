#nullable enable

using System.Collections.Generic;
using PostEnot.Toolkits.EventManagement.Filtering;
using UnityEditor;
using UnityEngine;

namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>
    /// Окно разработчика: список функций фильтра, проверка выражения и последние события шины.
    /// Рантайм подключается из кода проекта через <see cref="Attach"/>; без него окно работает как валидатор.
    /// </summary>
    public sealed class FilterConsoleWindow : EditorWindow
    {
        private const float RepaintInterval = 0.25f;
        private const float FunctionColumnWidth = 260.0f;

        private string _expression = string.Empty;
        private string _functionFilter = string.Empty;
        private string _diagnosticText = string.Empty;
        private bool _hasExpression;
        private Vector2 _functionScroll;
        private Vector2 _eventScroll;
        private FilterRuntime? _runtime;
        private double _nextRepaint;

        /// <summary>Открывает окно с пустым выражением.</summary>
        [MenuItem("Tools/PostEnot/Event Filters")]
        public static void Open() => Show(string.Empty);

        /// <summary>Открывает окно с подставленным выражением.</summary>
        public static FilterConsoleWindow Show(string expression)
        {
            var window = GetWindow<FilterConsoleWindow>("Фильтры событий");
            window.minSize = new Vector2(760.0f, 440.0f);
            window._expression = expression ?? string.Empty;
            window.Show();
            return window;
        }

        /// <summary>Подключает рантайм проекта, чтобы видеть последние события и проверять на них выражение.</summary>
        public void Attach(FilterRuntime? runtime) => _runtime = runtime;

        private void OnInspectorUpdate()
        {
            if (EditorApplication.timeSinceStartup < _nextRepaint)
            {
                return;
            }
            _nextRepaint = EditorApplication.timeSinceStartup + RepaintInterval;
            if (_runtime != null)
            {
                Repaint();
            }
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
            GUILayout.Label($"Функции: {registry.Methods.Count}", EditorStyles.miniLabel);
            GUILayout.Label($"События: {registry.EventTypes.Count}", EditorStyles.miniLabel);
            if (GUILayout.Button("Обновить", EditorStyles.toolbarButton, GUILayout.Width(74.0f)))
            {
                _ = FilterEditorUtility.Rescan();
            }
            GUILayout.FlexibleSpace();
            string runtimeLabel = _runtime == null
                ? "Рантайм не подключён"
                : $"Событий в буфере: {_runtime.RecentEvents.Count}";
            GUILayout.Label(runtimeLabel, EditorStyles.miniLabel);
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
                var content = new GUIContent($"{category}{method.Signature}", method.Description ?? method.DisplayName);
                if (GUILayout.Button(content, EditorStyles.miniButton))
                {
                    InsertFunction(method.Name);
                }
            }

            EditorGUILayout.Space(4.0f);
            EditorGUILayout.LabelField("Ошибки сканирования", EditorStyles.boldLabel);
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
            EditorGUILayout.LabelField("Выражение", EditorStyles.boldLabel);
            _expression = EditorGUILayout.TextArea(_expression, EditorStyles.textArea, GUILayout.MinHeight(56.0f));

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Проверить"))
            {
                Validate(registry);
            }
            using (new EditorGUI.DisabledScope(_runtime == null))
            {
                if (GUILayout.Button("Проверить на последнем событии"))
                {
                    ValidateOnLastEvent(registry);
                }
            }
            EditorGUILayout.EndHorizontal();

            if (_hasExpression && !string.IsNullOrEmpty(_diagnosticText))
            {
                EditorGUILayout.HelpBox(
                    _diagnosticText,
                    _diagnosticText.StartsWith("Ошибка") ? MessageType.Error : MessageType.Info);
            }

            EditorGUILayout.LabelField("Последние события", EditorStyles.boldLabel);
            _eventScroll = EditorGUILayout.BeginScrollView(_eventScroll, GUILayout.ExpandHeight(true));
            IReadOnlyList<FilterContext> events = _runtime?.RecentEvents ?? System.Array.Empty<FilterContext>();
            for (int i = events.Count - 1; i >= 0; i -= 1)
            {
                FilterContext context = events[i];
                string name = context.EventType != null ? _runtime!.Registry.GetEventName(context.EventType) : "<нет>";
                string payload = context.Payload != null ? context.Payload.ToString() : "—";
                if (GUILayout.Button($"{name}: {payload}", EditorStyles.miniButton))
                {
                    _expression = $"event_is('{name}')";
                    Validate(registry);
                }
            }
            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void Validate(FilterRegistry registry)
        {
            _hasExpression = !string.IsNullOrWhiteSpace(_expression);
            if (!_hasExpression)
            {
                _diagnosticText = string.Empty;
                return;
            }

            FilterProgram program = FilterCompiler.Compile(_expression, registry);
            _diagnosticText = program.IsValid
                ? "Выражение корректно."
                : FilterEditorUtility.FormatDiagnostics(program.Diagnostics);
        }

        private void ValidateOnLastEvent(FilterRegistry registry)
        {
            if (_runtime == null)
            {
                return;
            }
            IReadOnlyList<FilterContext> events = _runtime.RecentEvents;
            if (events.Count == 0)
            {
                _diagnosticText = "В буфере нет событий: запустите Play Mode.";
                _hasExpression = true;
                return;
            }

            FilterProgram program = FilterCompiler.Compile(_expression, registry);
            if (!program.IsValid)
            {
                _diagnosticText = FilterEditorUtility.FormatDiagnostics(program.Diagnostics);
                _hasExpression = true;
                return;
            }

            FilterContext last = events[events.Count - 1];
            bool passed = program.Evaluate(last);
            _diagnosticText = passed ? "Фильтр прошёл на последнем событии." : "Фильтр не прошёл на последнем событии.";
            _hasExpression = true;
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
