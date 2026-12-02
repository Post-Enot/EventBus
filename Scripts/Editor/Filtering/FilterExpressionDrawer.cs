#nullable enable

using System;
using System.Reflection;
using PostEnot.Toolkits.EventManagement.Filtering;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>
    /// Создаёт поле выражения фильтра. Дровер не хранит состояние: Unity переиспользует
    /// один экземпляр для всех полей одного типа (включая элементы списка), поэтому всё
    /// состояние живёт в <see cref="FilterExpressionField"/> — по одному на свойство.
    /// </summary>
    [CustomPropertyDrawer(typeof(FilterExpression))]
    internal sealed class FilterExpressionDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            string label = string.IsNullOrEmpty(preferredLabel) ? property.displayName : preferredLabel;
            return new FilterExpressionField(property, label, ResolveContextType());
        }

        /// <summary>
        /// Контекст берётся из атрибута поля и запоминается в поле выражения: сам дровер
        /// общий, поэтому хранить его здесь нельзя.
        /// </summary>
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
