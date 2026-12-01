#nullable enable

using System;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Указывает, под какой контекст проверять и дополнять поле <see cref="FilterExpression"/>.
    /// Без атрибута редактор проверяет только синтаксис и типы, не зная контекста.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = false)]
    public sealed class FilterContextAttribute : Attribute
    {
        /// <summary>Создаёт атрибут.</summary>
        /// <param name="contextType">Тип, реализующий <see cref="IFilterContext"/>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="contextType"/> равен <see langword="null"/>.</exception>
        public FilterContextAttribute(Type contextType)
        {
            ContextType = contextType ?? throw new ArgumentNullException(nameof(contextType));
        }

        /// <summary>Тип контекста поля.</summary>
        public Type ContextType { get; }

        /// <summary>Тип действительно реализует <see cref="IFilterContext"/>.</summary>
        public bool IsValid => typeof(IFilterContext).IsAssignableFrom(ContextType);
    }
}
