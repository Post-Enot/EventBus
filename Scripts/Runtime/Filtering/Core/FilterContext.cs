#nullable enable

using System;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Контекст вычисления фильтра: тип и полезная нагрузка события плюс корень состояния,
    /// который передаёт проект-потребитель (пакет не знает его типа).
    /// </summary>
    public readonly struct FilterContext
    {
        /// <summary>Пустой контекст: без события и без состояния.</summary>
        public static readonly FilterContext None = default;

        /// <summary>Контекст для условий, которые вычисляются без события.</summary>
        /// <param name="scope">Корень состояния проекта-потребителя. Может быть <see langword="null"/>.</param>
        public static FilterContext FromScope(object? scope) => new(null, null, scope);

        /// <summary>Контекст для обработки события.</summary>
        /// <param name="eventType">Тип события.</param>
        /// <param name="payload">Полезная нагрузка события (упакованная структура или объект).</param>
        /// <param name="scope">Корень состояния проекта-потребителя. Может быть <see langword="null"/>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="eventType"/> равен <see langword="null"/>.</exception>
        public static FilterContext FromEvent(Type eventType, object? payload, object? scope = null)
        {
            if (eventType == null)
            {
                throw new ArgumentNullException(nameof(eventType));
            }
            return new FilterContext(eventType, payload, scope);
        }

        private FilterContext(Type? eventType, object? payload, object? scope)
        {
            EventType = eventType;
            Payload = payload;
            Scope = scope;
        }

        /// <summary>Тип события или <see langword="null"/> в режиме условий.</summary>
        public Type? EventType { get; }

        /// <summary>Полезная нагрузка события или <see langword="null"/>.</summary>
        public object? Payload { get; }

        /// <summary>Корень состояния проекта-потребителя или <see langword="null"/>.</summary>
        public object? Scope { get; }

        /// <summary>Контекст связан с событием.</summary>
        public bool HasEvent => EventType != null;

        /// <summary>Пытается получить полезную нагрузку события нужного типа.</summary>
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
