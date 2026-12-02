#nullable enable

using System;
using UnityEngine;

namespace PostEnot.Toolkits.EventManagement
{
    /// <summary>
    /// Сериализуемая ссылка на событие шины, выбираемое в инспекторе.
    /// Внутри — закрытый по типу события адаптер <see cref="TypedEvent{TEvent}"/>,
    /// создаваемый редакторным пикером. Обратный вызов не получает полезную нагрузку события.
    /// </summary>
    [Serializable]
    public sealed class TypedEvent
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
    }
}
