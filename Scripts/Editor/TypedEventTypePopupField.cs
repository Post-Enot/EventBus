#nullable enable

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine.UIElements;

namespace PostEnot.Toolkits.EventManagement.Editor
{
    [UxmlElement]
    internal partial class TypedEventTypePopupField : PopupField<Type>
    {
        public TypedEventTypePopupField() : base(
            InitChoices(),
            0,
            type => TypedEventUtility.GetTypedEventMenuName(type),
            type => TypedEventUtility.GetTypedEventMenuName(type)) { }

        private static List<Type> InitChoices()
        {
            TypeCache.TypeCollection types = TypeCache.GetTypesWithAttribute<TypedEventAttribute>();
            var choices = new List<Type>(types.Count + 1) { null! };
            choices.AddRange(types);
            choices.Sort((left, right) => TypedEventUtility.Compare(left, right));
            return choices;
        }
    }
}
