#nullable enable

using System;

namespace PostEnot.Toolkits.EventManagement
{
    /// <summary>
    /// Адаптер конкретного типа события шины для <see cref="TypedEvent"/>: закрытая по типу события
    /// подписка на обратный вызов без полезной нагрузки.
    /// </summary>
    public interface ITypedEvent
    {
        /// <summary>
        /// Тип события, на который подписывается адаптер.
        /// </summary>
        public Type EventType { get; }

        /// <summary>
        /// Подписывает обратный вызов на событие.
        /// </summary>
        /// <param name="eventBus">Шина событий.</param>
        /// <param name="callback">Обратный вызов без параметров.</param>
        public void Register(IEventBus eventBus, EventCallback callback);

        /// <summary>
        /// Отменяет регистрацию обратного вызова.
        /// </summary>
        /// <param name="eventBus">Шина событий.</param>
        /// <param name="callback">Ранее зарегистрированный обратный вызов.</param>
        /// <returns>
        /// <see langword="true"/>, если регистрация была найдена и снята; иначе <see langword="false"/>.
        /// </returns>
        public bool Unregister(IEventBus eventBus, EventCallback callback);
    }
}
