#nullable enable

using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace PostEnot.Toolkits.EventManagement.Editor
{
    /// <summary>
    /// Пикер типа события и поле <see cref="UnityEngine.Events.UnityEvent"/> для
    /// <see cref="TypedEventRedirector"/>.
    /// </summary>
    [CustomPropertyDrawer(typeof(TypedEventRedirector))]
    internal sealed class TypedEventRedirectorDrawer : PropertyDrawer
    {
        private const string RedirectorPropertyName = "redirector";

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var foldout = new Foldout
            {
                text = property.displayName
            };
            foldout.BindProperty(property);
            SerializedProperty redirectorProperty = property.FindPropertyRelative(RedirectorPropertyName);
            Type? eventType = GetEventType(redirectorProperty.managedReferenceValue);
            var redirectorField = new PropertyField();
            redirectorField.BindProperty(redirectorProperty);
            var picker = new TypedEventTypePopupField
            {
                label = "Event Type"
            };
            picker.SetValueWithoutNotify(eventType!);
            UpdateRedirectorDisplaying(redirectorField, eventType);
            picker.RegisterValueChangedCallback(context =>
            {
                SerializedObject serializedObject = redirectorProperty.serializedObject;
                serializedObject.Update();
                ITypedEventRedirector? previous = redirectorProperty.managedReferenceValue as ITypedEventRedirector;
                redirectorProperty.managedReferenceValue = TypedEventUtility.CreateTypedEventRedirector(context.newValue);
                serializedObject.ApplyModifiedProperties();
                // Старый адаптер уже не сериализуется, поэтому чистим его после Apply:
                // не портим состояние, из которого Undo восстанавливает прежний адаптер.
                previous?.ClearCallbacks();
                redirectorField.MarkDirtyRepaint();
                UpdateRedirectorDisplaying(redirectorField, context.newValue);
            });
            foldout.Add(picker);
            foldout.Add(redirectorField);
            picker.AddToClassList(TypedEventTypePopupField.alignedFieldUssClassName);
            return foldout;
        }

        private static void UpdateRedirectorDisplaying(VisualElement field, Type? eventType)
        {
            if (eventType == null)
            {
                field.style.display = DisplayStyle.None;
            }
            else
            {
                field.style.display = StyleKeyword.Null;
            }
        }

        private static Type? GetEventType(object? redirector)
        {
            return redirector is ITypedEventRedirector typedEventRedirector
                ? typedEventRedirector.EventType
                : null;
        }
    }
}
