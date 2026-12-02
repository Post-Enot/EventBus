#nullable enable

using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace PostEnot.Toolkits.EventManagement.Editor
{
    /// <summary>
    /// Пикер типа события для <see cref="TypedEvent"/>: список — все типы с
    /// <see cref="TypedEventAttribute"/> (события ввода размечены генератором автоматически).
    /// </summary>
    [CustomPropertyDrawer(typeof(TypedEvent))]
    internal sealed class TypedEventDrawer : PropertyDrawer
    {
        private const string SourcePropertyName = "source";

        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            SerializedProperty sourceProperty = property.FindPropertyRelative(SourcePropertyName);
            var picker = new TypedEventTypePopupField
            {
                label = property.displayName
            };
            // Колонка метки: инспектор выставляет её только полям с этим классом на момент построения.
            picker.AddToClassList(BaseField<Type>.alignedFieldUssClassName);
            picker.SetValueWithoutNotify(GetEventType(sourceProperty.managedReferenceValue)!);
            picker.RegisterValueChangedCallback(context =>
            {
                sourceProperty.serializedObject.Update();
                sourceProperty.managedReferenceValue = TypedEventUtility.CreateTypedEvent(context.newValue);
                sourceProperty.serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(sourceProperty.serializedObject.targetObject);
            });
            return picker;
        }

        private static Type? GetEventType(object? source)
        {
            return source is ITypedEvent typedEvent ? typedEvent.EventType : null;
        }
    }
}
