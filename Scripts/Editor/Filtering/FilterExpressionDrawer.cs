#nullable enable

using PostEnot.Toolkits.EventManagement.Filtering;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>
    /// Поле выражения фильтра: многострочный ввод, живая проверка синтаксиса и типов,
    /// кнопка перехода в консоль фильтров.
    /// </summary>
    [CustomPropertyDrawer(typeof(FilterExpression))]
    internal sealed class FilterExpressionDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            SerializedProperty textProperty = property.FindPropertyRelative("text");
            string text = textProperty.stringValue;

            var root = new VisualElement();
            var field = new TextField(property.displayName)
            {
                multiline = true,
                value = text
            };
            field.style.minHeight = 54.0f;

            var status = new HelpBox(string.Empty, HelpBoxMessageType.Error)
            {
                style = { display = DisplayStyle.None }
            };

            var actions = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            var consoleButton = new Button(() => FilterEditorUtility.OpenConsole(textProperty.stringValue))
            {
                text = "Консоль фильтров"
            };
            actions.Add(consoleButton);

            field.RegisterValueChangedCallback(changeEvent =>
            {
                textProperty.stringValue = changeEvent.newValue;
                textProperty.serializedObject.ApplyModifiedProperties();
                Refresh(changeEvent.newValue);
            });

            root.Add(field);
            root.Add(status);
            root.Add(actions);
            Refresh(text);
            return root;

            void Refresh(string expression)
            {
                if (string.IsNullOrWhiteSpace(expression))
                {
                    status.style.display = DisplayStyle.None;
                    return;
                }

                FilterProgram program = FilterCompiler.Compile(expression, FilterEditorUtility.Registry);
                if (program.IsValid)
                {
                    if (program.RequiresEvent)
                    {
                        status.messageType = HelpBoxMessageType.Info;
                        status.text = "Выражение использует событие: в условиях без события оно всегда даст ложь.";
                        status.style.display = DisplayStyle.Flex;
                        return;
                    }
                    status.style.display = DisplayStyle.None;
                    return;
                }

                status.messageType = HelpBoxMessageType.Error;
                status.text = FilterEditorUtility.FormatDiagnostics(program.Diagnostics);
                status.style.display = DisplayStyle.Flex;
            }
        }
    }
}
