#nullable enable

using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>
    /// Поле выражения фильтра для одного свойства: ввод, подсвеченное превью и проверка.
    /// Состояние живёт здесь, а не в <see cref="FilterExpressionDrawer"/>: дровер Unity
    /// переиспользует для всех полей одного типа (в том числе для элементов списка), поэтому
    /// состояние в его полях приводило к тому, что правка первого элемента обновляла превью
    /// и ошибку последнего.
    /// </summary>
    internal sealed class FilterExpressionField : VisualElement
    {
        private const string TextPropertyName = "text";

        private readonly SerializedProperty? _textProperty;
        private readonly TextField _field;
        private readonly Label _preview;
        private readonly HelpBox _status;
        private readonly Type? _contextType;

        public FilterExpressionField(SerializedProperty property, string label, Type? contextType)
        {
            _contextType = contextType;
            _textProperty = property.FindPropertyRelative(TextPropertyName);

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
            Add(_field);
            ApplyMonoFontToInput(_field);

            _preview = new Label { enableRichText = true };
            FilterEditorUtility.ApplyMonoFont(_preview);
            _preview.style.whiteSpace = WhiteSpace.Normal;
            _preview.style.marginTop = 3.0f;
            _preview.style.marginBottom = 1.0f;
            _preview.style.display = DisplayStyle.None;
            Add(_preview);

            _status = new HelpBox(string.Empty, HelpBoxMessageType.Error);
            _status.style.display = DisplayStyle.None;
            Add(_status);

            Refresh(_field.value ?? string.Empty);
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
            Refresh(_field.value ?? string.Empty);
        }

        private void Refresh(string text)
        {
            if (_field.showMixedValue || (_textProperty?.hasMultipleDifferentValues == true))
            {
                HideDerived();
                return;
            }

            UpdatePreview(text);
            UpdateValidation(text);
        }

        private void HideDerived()
        {
            _preview.text = string.Empty;
            _preview.style.display = DisplayStyle.None;
            _status.style.display = DisplayStyle.None;
        }

        private void UpdatePreview(string text)
        {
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
    }
}
