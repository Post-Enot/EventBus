#nullable enable

using System;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Готовый контекст события: payload хранится типизированно, без <see cref="object"/>.
    /// Состояние мира передаётся как <see cref="object"/> — если нужен типизированный мир,
    /// проект объявляет собственный контекст.
    /// </summary>
    /// <typeparam name="TEvent">Тип события (обычно структура).</typeparam>
    public readonly struct EventContext<TEvent> : IFilterContext
    {
        /// <summary>Создаёт контекст события.</summary>
        /// <param name="payload">Полезная нагрузка события.</param>
        /// <param name="scope">Корень состояния проекта. Может быть <see langword="null"/>.</param>
        public EventContext(TEvent payload, object? scope = null)
        {
            Payload = payload;
            Scope = scope;
        }

        /// <summary>Полезная нагрузка события.</summary>
        public TEvent Payload { get; }
        /// <summary>Корень состояния проекта или <see langword="null"/>.</summary>
        public object? Scope { get; }
        /// <inheritdoc />
        public Type EventType => typeof(TEvent);

        /// <summary>Пытается получить корень состояния нужного типа.</summary>
        public bool TryGetScope<T>(out T scope)
        {
            if (Scope is T typed)
            {
                scope = typed;
                return true;
            }
            scope = default!;
            return false;
        }
    }
}
