using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace PostEnot.Toolkits.EventManagement.Editor
{
    [CustomPropertyDrawer(typeof(TypedEventRedirector<>))]
    internal sealed class TypedEventRedirector_T_Drawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            SerializedProperty onRaisedProperty = property.FindPropertyRelative("onRaised");
            return new PropertyField(onRaisedProperty)
            {
                label = property.displayName
            };
        }
    }
}
