#nullable enable

namespace PostEnot.Toolkits.EventManagement
{
    /// <summary>
    /// Возможность ссылки на событие: подписка с контекстом события (тип + полезная нагрузка).
    /// Реализуется <see cref="TypedEvent{TEvent}"/> и <see cref="TypedEvent"/>; используется
    /// языком фильтров, чтобы не прибегать к рефлексии.
    /// </summary>
    public interface ITypedEventContext
    {
        /// <summary>Подписывает обратный вызов с контекстом события.</summary>
        /// <param name="eventBus">Шина событий.</param>
        /// <param name="callback">Обратный вызов с типом и полезной нагрузкой.</param>
        public void Register(IEventBus eventBus, EventContextCallback callback);

        /// <summary>Отменяет регистрацию обратного вызова с контекстом события.</summary>
        /// <param name="eventBus">Шина событий.</param>
        /// <param name="callback">Ранее зарегистрированный обратный вызов.</param>
        /// <returns><see langword="true"/>, если регистрация была найдена и снята; иначе <see langword="false"/>.</returns>
        public bool Unregister(IEventBus eventBus, EventContextCallback callback);
    }
}
