#nullable enable

using System;
using UnityEngine;
using UnityEngine.Events;

namespace PostEnot.Toolkits.EventManagement
{
    /// <summary>
    /// Типизированный редиректор события <typeparamref name="TEvent"/> в <see cref="UnityEvent{TEvent}"/>.
    /// Экземпляр создаётся редакторным пикером для <see cref="TypedEventRedirector"/>.
    /// </summary>
    [Serializable]
    public sealed class TypedEventRedirector<TEvent> : ITypedEventRedirector
    {
        #region Inspector
        [SerializeField] private UnityEvent<TEvent> onRaised = new();
        #endregion

        /// <summary>
        /// Событие Unity, вызываемое при получении события из шины.
        /// </summary>
        public UnityEvent<TEvent> Event => onRaised;

        /// <inheritdoc />
        public Type EventType => typeof(TEvent);

        /// <inheritdoc />
        public void Register(IEventBus eventBus)
        {
            if (eventBus == null)
            {
                throw new ArgumentNullException(nameof(eventBus));
            }
            eventBus.Register<TEvent>(OnRaised);
        }

        /// <inheritdoc />
        public void Unregister(IEventBus eventBus)
        {
            if (eventBus == null)
            {
                throw new ArgumentNullException(nameof(eventBus));
            }
            eventBus.Unregister<TEvent>(OnRaised);
        }

        /// <inheritdoc />
        public bool IsRegistered(IEventBus eventBus)
        {
            if (eventBus == null)
            {
                throw new ArgumentNullException(nameof(eventBus));
            }
            return eventBus.IsRegistered<TEvent>(OnRaised);
        }

        /// <inheritdoc />
        public void ClearCallbacks()
        {
            onRaised.RemoveAllListeners();
            int count = onRaised.GetPersistentEventCount();
            for (int i = 0; i < count; i += 1)
            {
                onRaised.SetPersistentListenerState(i, UnityEventCallState.Off);
            }
        }

        private void OnRaised(TEvent context)
        {
            onRaised.Invoke(context);
        }
    }
}
