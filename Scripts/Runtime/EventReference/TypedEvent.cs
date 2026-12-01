#nullable enable

using System;
using UnityEngine;

namespace PostEnot.Toolkits.EventManagement
{
    /// <summary>
    /// Сериализуемая ссылка на событие шины, выбираемое в инспекторе.
    /// Внутри — закрытый по типу события адаптер <see cref="TypedEvent{TEvent}"/>,
    /// создаваемый редакторным пикером.
    /// </summary>
    [Serializable]
    public sealed class TypedEvent : ITypedEventContext
    {
        #region Inspector
        [SerializeReference] private ITypedEvent? source;
        #endregion

        /// <summary>
        /// Возвращает <see langword="true"/>, если тип события выбран и ссылка готова к использованию.
        /// </summary>
        public bool IsConfigured => source != null;

        /// <summary>
        /// Тип выбранного события или <see langword="null"/>, если ссылка не настроена.
        /// </summary>
        public Type? EventType => source?.EventType;

        /// <summary>
        /// Подписывает обратный вызов на выбранное событие.
        /// </summary>
        /// <param name="eventBus">Шина событий.</param>
        /// <param name="callback">Обратный вызов без параметров.</param>
        public void Register(IEventBus eventBus, EventCallback callback)
        {
            source?.Register(eventBus, callback);
        }

        /// <summary>
        /// Отменяет регистрацию обратного вызова.
        /// </summary>
        /// <param name="eventBus">Шина событий.</param>
        /// <param name="callback">Ранее зарегистрированный обратный вызов.</param>
        /// <returns>
        /// <see langword="true"/>, если регистрация была найдена и снята; иначе <see langword="false"/>.
        /// </returns>
        public bool Unregister(IEventBus eventBus, EventCallback callback)
        {
            return (source != null) && source.Unregister(eventBus, callback);
        }

        /// <summary>
        /// Подписывает обратный вызов с типом и полезной нагрузкой выбранного события.
        /// Если выбранный тип не поддерживает контекст, подписка молча не создаётся —
        /// проверяйте <see cref="ITypedEventContext"/> через <see cref="SupportsContext"/>.
        /// </summary>
        /// <param name="eventBus">Шина событий.</param>
        /// <param name="callback">Обратный вызов с типом и полезной нагрузкой.</param>
        /// <exception cref="ArgumentNullException">Аргумент равен <see langword="null"/>.</exception>
        public void Register(IEventBus eventBus, EventContextCallback callback)
        {
            if (eventBus == null)
            {
                throw new ArgumentNullException(nameof(eventBus));
            }
            if (callback == null)
            {
                throw new ArgumentNullException(nameof(callback));
            }
            if (source is ITypedEventContext context)
            {
                context.Register(eventBus, callback);
            }
        }

        /// <summary>
        /// Отменяет регистрацию обратного вызова с типом и полезной нагрузкой.
        /// </summary>
        /// <returns>
        /// <see langword="true"/>, если регистрация была найдена и снята; иначе <see langword="false"/>.
        /// </returns>
        /// <exception cref="ArgumentNullException">Аргумент равен <see langword="null"/>.</exception>
        public bool Unregister(IEventBus eventBus, EventContextCallback callback)
        {
            if (eventBus == null)
            {
                throw new ArgumentNullException(nameof(eventBus));
            }
            if (callback == null)
            {
                throw new ArgumentNullException(nameof(callback));
            }
            return (source is ITypedEventContext context) && context.Unregister(eventBus, callback);
        }

        /// <summary>Выбранный тип поддерживает подписку с контекстом события.</summary>
        public bool SupportsContext => source is ITypedEventContext;
    }
}
