#nullable enable

using System;
using UnityEngine;

namespace PostEnot.Toolkits.EventManagement
{
    /// <summary>
    /// Сериализуемая ссылка на событие шины, выбираемое в инспекторе, которая перенаправляет
    /// событие в <see cref="UnityEngine.Events.UnityEvent"/>. Внутри — закрытый по типу события
    /// адаптер <see cref="TypedEventRedirector{TEvent}"/>, создаваемый редакторным пикером.
    /// </summary>
    [Serializable]
    public sealed class TypedEventRedirector
    {
        #region Inspector
        [SerializeReference] private ITypedEventRedirector? redirector;
        #endregion

        /// <summary>
        /// Возвращает <see langword="true"/>, если тип события выбран и редиректор готов к использованию.
        /// </summary>
        public bool IsConfigured => redirector != null;

        /// <summary>
        /// Подписывает <see cref="UnityEngine.Events.UnityEvent"/> на выбранное событие.
        /// </summary>
        public void Register(IEventBus eventBus)
        {
            redirector?.Register(eventBus);
        }

        /// <summary>
        /// Отменяет регистрацию.
        /// </summary>
        public void Unregister(IEventBus eventBus)
        {
            redirector?.Unregister(eventBus);
        }

        /// <summary>
        /// Проверяет, зарегистрирован ли редиректор на событие.
        /// </summary>
        public bool IsRegistered(IEventBus eventBus)
        {
            return (redirector != null) && redirector.IsRegistered(eventBus);
        }

        /// <summary>
        /// Удаляет всех подписчиков <see cref="UnityEngine.Events.UnityEvent"/> и отключает
        /// persistent-вызовы.
        /// </summary>
        public void ClearCallbacks()
        {
            redirector?.ClearCallbacks();
        }
    }
}
