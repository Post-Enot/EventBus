#nullable enable

using System;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Контекст для универсального пути: редактор, отладка, динамические вызовы.
    /// Payload и мир лежат как <see cref="object"/>, поэтому упаковка здесь ожидаема.
    /// </summary>
    public sealed class BoxedFilterContext : IFilterContext
    {
        /// <summary>Создаёт универсальный контекст.</summary>
        /// <param name="eventType">Тип события или <see langword="null"/>.</param>
        /// <param name="payload">Полезная нагрузка события.</param>
        /// <param name="scope">Корень состояния проекта.</param>
        public BoxedFilterContext(Type? eventType, object? payload, object? scope = null)
        {
            EventType = eventType;
            Payload = payload;
            Scope = scope;
        }

        /// <inheritdoc />
        public Type? EventType { get; }
        /// <summary>Полезная нагрузка события.</summary>
        public object? Payload { get; }
        /// <summary>Корень состояния проекта.</summary>
        public object? Scope { get; }

        /// <summary>Пытается получить payload нужного типа.</summary>
        public bool TryGetPayload<T>(out T payload)
        {
            if (Payload is T typed)
            {
                payload = typed;
                return true;
            }
            payload = default!;
            return false;
        }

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
