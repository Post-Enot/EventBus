#nullable enable

using System;
using System.Reflection;
using PostEnot.Toolkits.EventManagement.Filtering;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>
    /// Поле выражения фильтра: подсвеченное превью и проверка под контекст поля.
    /// Значение привязано к <see cref="FilterExpression.Text"/> через <c>BindProperty</c>,
    /// поэтому поле получает штатное контекстное меню инспектора, Undo и mixed value.
    /// </summary>
    [CustomPropertyDrawer(typeof(FilterExpression))]
    internal sealed class FilterExpressionDrawer : PropertyDrawer
    {
        private const string TextPropertyName = "text";

        private SerializedProperty? _textProperty;
        private TextField? _field;
        private Label? _preview;
        private HelpBox? _status;
        private Type? _contextType;

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            _textProperty = property.FindPropertyRelative(TextPropertyName);
            _contextType = ResolveContextType();

            VisualElement root = new();

            string label = string.IsNullOrEmpty(preferredLabel) ? property.displayName : preferredLabel;
            _field = new TextField(label)
            {
                multiline = false,
                value = _textProperty?.stringValue ?? string.Empty
            };
            _field.AddToClassList(BaseField<string>.alignedFieldUssClassName);
            _field.RegisterValueChangedCallback(OnFieldValueChanged);
            _field.RegisterCallback<AttachToPanelEvent>(_ => Refresh(_field.value ?? string.Empty));
            if (_textProperty != null)
            {
                // BindProperty даёт штатное меню свойства (Copy Property Path, Apply/Revert override,
                // [ContextMenu] и т.д.), Undo и синхронизацию с внешними изменениями.
                _field.BindProperty(_textProperty);
                _field.TrackPropertyValue(_textProperty, _ => OnExternalValueChanged());
            }
            root.Add(_field);
            ApplyMonoFontToInput(_field);

            _preview = new Label { enableRichText = true };
            FilterEditorUtility.ApplyMonoFont(_preview);
            _preview.style.whiteSpace = WhiteSpace.Normal;
            _preview.style.marginTop = 3.0f;
            _preview.style.marginBottom = 1.0f;
            _preview.style.display = DisplayStyle.None;
            root.Add(_preview);

            _status = new HelpBox(string.Empty, HelpBoxMessageType.Error);
            _status.style.display = DisplayStyle.None;
            root.Add(_status);

            Refresh(_field.value ?? string.Empty);
            return root;
        }

        private void OnFieldValueChanged(ChangeEvent<string> changeEvent)
        {
            Refresh(changeEvent.newValue ?? string.Empty);
        }

        /// <summary>
        /// Моноширинный шрифт ставится только на поле ввода: подпись свойства («Expression»)
        /// остаётся шрифтом инспектора. Класс поля ввода — публичная константа <see cref="BaseField{T}"/>.
        /// </summary>
        private static void ApplyMonoFontToInput(TextField field)
        {
            VisualElement? input = field.Q(className: BaseField<string>.inputUssClassName)
                ?? field.Q("unity-text-input");
            FilterEditorUtility.ApplyMonoFont(input);
        }

        private void OnExternalValueChanged()
        {
            if (_field == null)
            {
                return;
            }
            Refresh(_field.value ?? string.Empty);
        }

        private void Refresh(string text)
        {
            if ((_field?.showMixedValue == true) || (_textProperty?.hasMultipleDifferentValues == true))
            {
                HideDerived();
                return;
            }

            UpdatePreview(text);
            UpdateValidation(text);
        }

        private void HideDerived()
        {
            if (_preview != null)
            {
                _preview.text = string.Empty;
                _preview.style.display = DisplayStyle.None;
            }
            if (_status != null)
            {
                _status.style.display = DisplayStyle.None;
            }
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
    }
}
