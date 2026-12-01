#nullable enable

using System;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Контекст вычисления фильтра. Интерфейс намеренно минимальный: конкретный контекст проекта
    /// хранит payload и состояние мира типизированно, поэтому боксинга нет.
    /// </summary>
    /// <remarks>
    /// Функции фильтра принимают контекст первым параметром: <c>in MyContext</c>.
    /// Если нужна универсальная функция для любого контекста — принимайте <see cref="IFilterContext"/>,
    /// но учтите, что структура при этом упаковывается.
    /// </remarks>
    public interface IFilterContext
    {
        /// <summary>Тип события или <see langword="null"/>, если контекст не связан с событием.</summary>
        Type? EventType { get; }
    }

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
