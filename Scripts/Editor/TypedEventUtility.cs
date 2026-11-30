#nullable enable

using System;

namespace PostEnot.Toolkits.EventManagement.Editor
{
    internal static class TypedEventUtility
    {
        public static object? CreateTypedEvent(Type? eventType)
        {
            if (eventType == null)
            {
                return null;
            }
            Type closedType = typeof(TypedEvent<>).MakeGenericType(eventType);
            return Activator.CreateInstance(closedType);
        }

        public static object? CreateTypedEventRedirector(Type? eventType)
        {
            if (eventType == null)
            {
                return null;
            }
            Type closedType = typeof(TypedEventRedirector<>).MakeGenericType(eventType);
            return Activator.CreateInstance(closedType);
        }

        public static string GetTypedEventMenuName(Type? type)
        {
            if (type == null)
            {
                return "<None>";
            }
            object[] attributes = type.GetCustomAttributes(typeof(TypedEventAttribute), false);
            if ((attributes == null) || (attributes.Length == 0))
            {
                return type.Name;
            }
            object attributeUncasted = attributes[0];
            if (attributeUncasted is not TypedEventAttribute attribute)
            {
                return type.Name;
            }
            if (string.IsNullOrWhiteSpace(attribute.MenuName))
            {
                return type.Name;
            }
            return attribute.MenuName!;
        }

        public static int Compare(Type? x, Type? y)
        {
            if ((x == null) && (y == null))
            {
                return 0;
            }
            if (x == null)
            {
                return -1;
            }
            if (y == null)
            {
                return 1;
            }
            string xMenuName = GetTypedEventMenuName(x);
            string yMenuName = GetTypedEventMenuName(y);
            return string.Compare(xMenuName, yMenuName);
        }
    }
}
