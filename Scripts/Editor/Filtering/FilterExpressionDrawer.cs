#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;
using PostEnot.Toolkits.EventManagement.Filtering;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>
    /// Поле выражения фильтра: подсвеченное превью, справка и автодополнение по каретке
    /// (Tab/↑↓), палитра функций, примеры и проверка под контекст поля.
    /// </summary>
    [CustomPropertyDrawer(typeof(FilterExpression))]
    internal sealed class FilterExpressionDrawer : PropertyDrawer
    {
        private const int MaxHintItems = 8;
        private const int MaxExamples = 6;

        private SerializedProperty? _textProperty;
        private TextField? _field;
        private Label? _preview;
        private Label? _hint;
        private HelpBox? _status;
        private Type? _contextType;
        private FilterCompletionResult _completion = FilterCompletionResult.Empty;
        private int _hintIndex;
        private bool _hintsDismissed;
        private bool _isProgrammatic;

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            _textProperty = property.FindPropertyRelative("text");
            _contextType = ResolveContextType();

            VisualElement root = new();

            _field = new TextField(property.displayName)
            {
                multiline = true,
                value = _textProperty?.stringValue ?? string.Empty
            };
            _field.style.minHeight = 56.0f;
            _field.RegisterValueChangedCallback(OnFieldValueChanged);
            _field.RegisterCallback<KeyDownEvent>(OnFieldKeyDown, TrickleDown.TrickleDown);
            _field.RegisterCallback<KeyUpEvent>(_ => UpdateHint(), TrickleDown.TrickleDown);
            _field.RegisterCallback<MouseUpEvent>(_ => UpdateHint(), TrickleDown.TrickleDown);
            root.Add(_field);

            VisualElement actions = new();
            actions.style.flexDirection = FlexDirection.Row;
            actions.style.marginTop = 2.0f;
            actions.Add(CreateActionButton("Functions", OpenFunctionMenu));
            actions.Add(CreateActionButton("Examples", OpenExamplesMenu));
            actions.Add(CreateActionButton("Console", () => FilterEditorUtility.OpenConsole(_field?.value ?? string.Empty)));
            root.Add(actions);

            _preview = new Label { enableRichText = true };
            _preview.style.whiteSpace = WhiteSpace.Normal;
            _preview.style.marginTop = 3.0f;
            _preview.style.marginBottom = 1.0f;
            _preview.style.display = DisplayStyle.None;
            root.Add(_preview);

            _hint = new Label();
            _hint.style.fontSize = 10.0f;
            _hint.style.opacity = 0.85f;
            _hint.style.marginBottom = 2.0f;
            _hint.style.display = DisplayStyle.None;
            _hint.RegisterCallback<MouseDownEvent>(_ => ApplyCurrentHint());
            root.Add(_hint);

            _status = new HelpBox(string.Empty, HelpBoxMessageType.Error);
            _status.style.display = DisplayStyle.None;
            root.Add(_status);

            Refresh(_field.value ?? string.Empty, 0);
            return root;
        }

        private void OnFieldValueChanged(ChangeEvent<string> changeEvent)
        {
            if (_isProgrammatic || (_textProperty == null))
            {
                return;
            }

            string text = changeEvent.newValue ?? string.Empty;
            _textProperty.stringValue = text;
            _textProperty.serializedObject.ApplyModifiedProperties();
            _hintsDismissed = false;
            _hintIndex = 0;
            Refresh(text, _field?.cursorIndex ?? text.Length);
        }

        private void OnFieldKeyDown(KeyDownEvent keyEvent)
        {
            if (!_completion.HasItems || _hintsDismissed)
            {
                return;
            }

            switch (keyEvent.keyCode)
            {
                case KeyCode.Tab:
                    ApplyCurrentHint();
                    ConsumeKey(keyEvent);
                    return;
                case KeyCode.DownArrow:
                    CycleHint(1);
                    ConsumeKey(keyEvent);
                    return;
                case KeyCode.UpArrow:
                    CycleHint(-1);
                    ConsumeKey(keyEvent);
                    return;
                case KeyCode.Escape:
                    _hintsDismissed = true;
                    HideHint();
                    ConsumeKey(keyEvent);
                    return;
                default:
                    return;
            }
        }

        private static void ConsumeKey(EventBase keyEvent)
        {
            keyEvent.StopPropagation();
            keyEvent.PreventDefault();
        }

        private void Refresh(string text, int caret)
        {
            UpdatePreview(text);
            UpdateValidation(text);
            UpdateHint(text, caret);
        }

        private void UpdatePreview(string text)
        {
            if (_preview == null)
            {
                return;
            }
            if (string.IsNullOrEmpty(text))
            {
                _preview.text = string.Empty;
                _preview.style.display = DisplayStyle.None;
                return;
            }

            _preview.text = FilterPreviewText.Build(text, FilterEditorUtility.Registry);
            _preview.style.display = DisplayStyle.Flex;
        }

        private void UpdateValidation(string text)
        {
            if (_status == null)
            {
                return;
            }
            if (string.IsNullOrWhiteSpace(text))
            {
                _status.style.display = DisplayStyle.None;
                return;
            }

            FilterValidationResult result = FilterEditorUtility.ValidateForContext(
                text,
                _contextType,
                FilterEditorUtility.Registry);
            if (result.HasErrors)
            {
                _status.messageType = HelpBoxMessageType.Error;
                _status.text = FilterEditorUtility.FormatDiagnostics(result.Diagnostics);
                _status.style.display = DisplayStyle.Flex;
                return;
            }
            if (!result.IsApplicable)
            {
                _status.messageType = HelpBoxMessageType.Info;
                _status.text = _contextType == null
                    ? "The expression is not applicable to any known context."
                    : $"The expression is not applicable to the context {_contextType.Name}.";
                _status.style.display = DisplayStyle.Flex;
                return;
            }

            _status.style.display = DisplayStyle.None;
        }

        private void UpdateHint()
        {
            if (_field == null)
            {
                return;
            }
            UpdateHint(_field.value ?? string.Empty, _field.cursorIndex);
        }

        private void UpdateHint(string text, int caret)
        {
            if (_hint == null)
            {
                return;
            }
            if (_hintsDismissed || string.IsNullOrEmpty(text))
            {
                HideHint();
                return;
            }

            _completion = FilterCompletion.Compute(
                text,
                caret,
                FilterEditorUtility.Registry,
                _contextType,
                MaxHintItems);
            if (_completion.HasItems)
            {
                if (_hintIndex >= _completion.Items.Count)
                {
                    _hintIndex = 0;
                }
                FilterCompletionItem item = _completion.Items[_hintIndex];
                string counter = _completion.Items.Count > 1
                    ? $"   (↑↓ {_hintIndex + 1}/{_completion.Items.Count})"
                    : string.Empty;
                string description = string.IsNullOrEmpty(item.Description) ? string.Empty : $" — {item.Description}";
                _hint.text = $"Tab — {item.Signature}{description}{counter}";
                _hint.style.display = DisplayStyle.Flex;
                return;
            }

            string? signature = FilterCompletion.SignatureAt(text, caret, FilterEditorUtility.Registry);
            if (signature != null)
            {
                _hint.text = signature;
                _hint.style.display = DisplayStyle.Flex;
                return;
            }

            HideHint();
        }

        private void HideHint()
        {
            _completion = FilterCompletionResult.Empty;
            if (_hint != null)
            {
                _hint.style.display = DisplayStyle.None;
            }
        }

        private void CycleHint(int direction)
        {
            if (!_completion.HasItems)
            {
                return;
            }
            _hintIndex = (_hintIndex + direction + _completion.Items.Count) % _completion.Items.Count;
            UpdateHint();
        }

        private void ApplyCurrentHint()
        {
            if (!_completion.HasItems || (_hintIndex >= _completion.Items.Count))
            {
                return;
            }
            ApplyCompletion(_completion.Items[_hintIndex]);
        }

        private void ApplyCompletion(FilterCompletionItem item)
        {
            if (_field == null)
            {
                return;
            }
            FilterCompletionApply applied = FilterCompletion.Apply(_field.value ?? string.Empty, _completion, item);
            SetText(applied.Text, applied.Caret);
        }

        private void InsertAtCaret(string insert)
        {
            if (_field == null)
            {
                return;
            }
            string text = _field.value ?? string.Empty;
            int caret = Math.Clamp(_field.cursorIndex, 0, text.Length);
            SetText(text.Insert(caret, insert), caret + insert.Length);
        }

        private void SetText(string text, int caret)
        {
            if ((_field == null) || (_textProperty == null))
            {
                return;
            }

            _isProgrammatic = true;
            _field.SetValueWithoutNotify(text);
            _isProgrammatic = false;

            _textProperty.stringValue = text;
            _textProperty.serializedObject.ApplyModifiedProperties();

            _hintsDismissed = false;
            _hintIndex = 0;
            _field.Focus();
            int safeCaret = Math.Clamp(caret, 0, text.Length);
            _field.cursorIndex = safeCaret;
            _field.selectIndex = safeCaret;
            Refresh(text, safeCaret);
        }

        private void OpenFunctionMenu()
        {
            GenericMenu menu = new();
            IReadOnlyList<FilterMethodInfo> methods = FilterEditorUtility.Registry.Methods;
            int added = 0;
            for (int i = 0; i < methods.Count; i += 1)
            {
                FilterMethodInfo method = methods[i];
                if (!IsApplicableTo(method, _contextType))
                {
                    continue;
                }
                string category = string.IsNullOrEmpty(method.Category) ? string.Empty : $"{method.Category}/";
                FilterMethodInfo captured = method;
                menu.AddItem(
                    new GUIContent($"{category}{method.SignatureWithContext}"),
                    false,
                    () => InsertAtCaret(captured.ArgumentCount == 0 ? $"{captured.Name}()" : $"{captured.Name}("));
                added += 1;
            }
            if (added == 0)
            {
                menu.AddDisabledItem(new GUIContent("No functions"));
            }
            menu.DropDown(MenuPosition());
        }

        private void OpenExamplesMenu()
        {
            GenericMenu menu = new();
            IReadOnlyList<string> examples = FilterEditorUtility.SuggestExamples(
                FilterEditorUtility.Registry,
                _contextType,
                MaxExamples);
            for (int i = 0; i < examples.Count; i += 1)
            {
                string example = examples[i];
                menu.AddItem(new GUIContent(example), false, () => SetText(example, example.Length));
            }
            if (examples.Count == 0)
            {
                menu.AddDisabledItem(new GUIContent("No examples"));
            }
            menu.DropDown(MenuPosition());
        }

        private Rect MenuPosition()
        {
            if (_field == null)
            {
                return new Rect(0.0f, 0.0f, 0.0f, 0.0f);
            }
            Rect bound = _field.worldBound;
            Vector2 screen = GUIUtility.GUIToScreenPoint(bound.position);
            return new Rect(screen.x, screen.y + bound.height, bound.width, 0.0f);
        }

        private Type? ResolveContextType()
        {
            FilterContextAttribute? attribute = fieldInfo?.GetCustomAttribute<FilterContextAttribute>();
            if (attribute == null)
            {
                return null;
            }
            if (!attribute.IsValid)
            {
                Debug.LogWarning($"FilterContext: type {attribute.ContextType.Name} does not implement IFilterContext.");
                return null;
            }
            return attribute.ContextType;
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

        private static Button CreateActionButton(string text, Action onClick)
        {
            Button button = new(onClick) { text = text };
            button.style.marginRight = 4.0f;
            return button;
        }
    }
}
