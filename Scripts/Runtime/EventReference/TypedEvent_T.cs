#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;

namespace PostEnot.Toolkits.EventManagement
{
    /// <summary>
    /// Типизированная ссылка на событие <typeparamref name="TEvent"/>: подписка без полезной нагрузки
    /// и подписка с ней. Экземпляр создаётся редакторным пикером для <see cref="TypedEvent"/>,
    /// но может использоваться и напрямую из кода.
    /// </summary>
    [Serializable]
    public sealed class TypedEvent<TEvent> : ITypedEvent
    {
        [NonSerialized] private List<Registration>? _registrations;

        /// <inheritdoc />
        public Type EventType => typeof(TEvent);

        /// <summary>
        /// Подписывает обратный вызов без параметров на событие <typeparamref name="TEvent"/>.
        /// </summary>
        public void Register(IEventBus eventBus, EventCallback callback)
        {
            ValidateArguments(eventBus, callback);
            if (IndexOf(eventBus, callback) >= 0)
            {
                return;
            }
            eventBus.Register<TEvent>(callback);
            Add(eventBus, callback);
        }

        /// <summary>
        /// Подписывает обратный вызов с контекстом события <typeparamref name="TEvent"/>.
        /// </summary>
        public void Register(IEventBus eventBus, EventCallback<TEvent> callback)
        {
            ValidateArguments(eventBus, callback);
            if (IndexOf(eventBus, callback) >= 0)
            {
                return;
            }
            eventBus.Register<TEvent>(callback);
            Add(eventBus, callback);
        }

        /// <summary>
        /// Отменяет регистрацию обратного вызова без параметров.
        /// </summary>
        /// <returns>
        /// <see langword="true"/>, если регистрация была найдена и снята; иначе <see langword="false"/>.
        /// </returns>
        public bool Unregister(IEventBus eventBus, EventCallback callback)
        {
            ValidateArguments(eventBus, callback);
            int index = IndexOf(eventBus, callback);
            if (index < 0)
            {
                return false;
            }
            bool removed = eventBus.Unregister<TEvent>(callback);
            _registrations!.RemoveAt(index);
            return removed;
        }

        /// <summary>
        /// Отменяет регистрацию обратного вызова с контекстом события.
        /// </summary>
        /// <returns>
        /// <see langword="true"/>, если регистрация была найдена и снята; иначе <see langword="false"/>.
        /// </returns>
        public bool Unregister(IEventBus eventBus, EventCallback<TEvent> callback)
        {
            ValidateArguments(eventBus, callback);
            int index = IndexOf(eventBus, callback);
            if (index < 0)
            {
                return false;
            }
            bool removed = eventBus.Unregister<TEvent>(callback);
            _registrations!.RemoveAt(index);
            return removed;
        }

        private static void ValidateArguments(IEventBus eventBus, Delegate callback)
        {
            if (eventBus == null)
            {
                throw new ArgumentNullException(nameof(eventBus));
            }
            if (callback == null)
            {
                throw new ArgumentNullException(nameof(callback));
            }
        }

        private int IndexOf(IEventBus eventBus, Delegate callback)
        {
            if (_registrations == null)
            {
                return -1;
            }
            for (int i = 0; i < _registrations.Count; i += 1)
            {
                Registration registration = _registrations[i];
                if (ReferenceEquals(registration.EventBus, eventBus) && registration.Callback.Equals(callback))
                {
                    return i;
                }
            }
            return -1;
        }

        private void Add(IEventBus eventBus, Delegate callback)
        {
            _registrations ??= new List<Registration>();
            _registrations.Add(new Registration(eventBus, callback));
        }

        private readonly struct Registration
        {
            public Registration(IEventBus eventBus, Delegate callback)
            {
                EventBus = eventBus;
                Callback = callback;
            }

            public IEventBus EventBus { get; }

            public Delegate Callback { get; }
        }
    }
}
