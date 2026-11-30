using System;

namespace PostEnot.Toolkits.EventManagement
{
    /// <summary>
    /// Адаптер конкретного типа события шины для <see cref="TypedEventRedirector"/>:
    /// перенаправляет событие в <see cref="UnityEngine.Events.UnityEvent"/>.
    /// </summary>
    public interface ITypedEventRedirector
    {
        /// <summary>
        /// Тип события, на который подписывается адаптер.
        /// </summary>
        public Type EventType { get; }

        /// <summary>
        /// Подписывает <see cref="UnityEngine.Events.UnityEvent"/> на событие.
        /// </summary>
        public void Register(IEventBus eventBus);

        /// <summary>
        /// Отменяет регистрацию.
        /// </summary>
        public void Unregister(IEventBus eventBus);

        /// <summary>
        /// Проверяет, зарегистрирован ли адаптер на событие.
        /// </summary>
        public bool IsRegistered(IEventBus eventBus);

        /// <summary>
        /// Удаляет всех подписчиков <see cref="UnityEngine.Events.UnityEvent"/> и отключает
        /// persistent-вызовы, чтобы повторное использование ссылки не вызывало старые методы.
        /// </summary>
        public void ClearCallbacks();
    }
}
