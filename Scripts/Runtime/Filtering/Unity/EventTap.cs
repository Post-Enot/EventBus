#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Подписка на набор событий шины с получением типа и полезной нагрузки.
    /// Основной путь — через <see cref="TypedEvent"/> или <see cref="Add{TEvent}"/>: он опирается
    /// на уже существующее обобщённое инстанцирование и не использует рефлексию по шине.
    /// </summary>
    /// <remarks>
    /// Экземпляр не потокобезопасен: подписка и отписка выполняются в главном потоке.
    /// <see cref="Dispose"/> нельзя вызывать изнутри обработчика события — отписывайтесь после вызова.
    /// </remarks>
    public sealed class EventTap : IDisposable
    {
        private readonly IEventBus _eventBus;
        private readonly List<Subscription> _subscriptions = new();
        private bool _isDisposed;

        /// <summary>Создаёт перехватчик для указанной шины.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="eventBus"/> равен <see langword="null"/>.</exception>
        public EventTap(IEventBus eventBus)
        {
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        }

        /// <summary>Событие пришло: тип и полезная нагрузка.</summary>
        public event Action<Type, object?>? Received;

        /// <summary>Сколько подписок сейчас активно.</summary>
        public int Count => _subscriptions.Count;

        /// <summary>Подписывает перехватчик на событие из инспекторской ссылки.</summary>
        public void Add(TypedEvent reference)
        {
            if (_isDisposed || (reference == null) || !reference.IsConfigured)
            {
                return;
            }
            AddContext(reference);
        }

        /// <summary>Подписывает перехватчик на событие указанного типа (без рефлексии).</summary>
        public void Add<TEvent>()
            where TEvent : struct
        {
            if (_isDisposed)
            {
                return;
            }
            AddContext(new TypedEvent<TEvent>());
        }

        /// <summary>
        /// Подписывает перехватчик на событие, известное только как <see cref="Type"/>.
        /// Использует рефлексию (создание типизированной ссылки) — путь для Mono/JIT и редактора.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="eventType"/> равен <see langword="null"/>.</exception>
        public void Add(Type eventType)
        {
            if (eventType == null)
            {
                throw new ArgumentNullException(nameof(eventType));
            }
            if (_isDisposed)
            {
                return;
            }

            Type referenceType = typeof(TypedEvent<>).MakeGenericType(eventType);
            object? instance = Activator.CreateInstance(referenceType);
            if (instance is ITypedEventContext context)
            {
                AddContext(context);
            }
        }

        /// <summary>Подписывает перехватчик на все типы событий сборки, помеченные <see cref="TypedEventAttribute"/>.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="assembly"/> равен <see langword="null"/>.</exception>
        public void AddAllFromAssembly(Assembly assembly)
        {
            if (assembly == null)
            {
                throw new ArgumentNullException(nameof(assembly));
            }
            if (_isDisposed)
            {
                return;
            }

            Type[] types = GetTypes(assembly);
            for (int i = 0; i < types.Length; i += 1)
            {
                Type type = types[i];
                if ((type == null) || type.IsAbstract || type.IsGenericTypeDefinition)
                {
                    continue;
                }
                if (type.IsDefined(typeof(TypedEventAttribute), inherit: false))
                {
                    Add(type);
                }
            }
        }

        /// <summary>Отписывается от всех событий.</summary>
        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }
            _isDisposed = true;

            for (int i = 0; i < _subscriptions.Count; i += 1)
            {
                Subscription subscription = _subscriptions[i];
                _ = subscription.Target.Unregister(_eventBus, subscription.Callback);
            }
            _subscriptions.Clear();
            Received = null;
        }

        private void AddContext(ITypedEventContext context)
        {
            EventContextCallback callback = OnReceived;
            context.Register(_eventBus, callback);
            _subscriptions.Add(new Subscription(context, callback));
        }

        private void OnReceived(Type eventType, object? payload) => Received?.Invoke(eventType, payload);

        private static Type[] GetTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                var types = new List<Type>();
                for (int i = 0; i < exception.Types.Length; i += 1)
                {
                    Type? type = exception.Types[i];
                    if (type != null)
                    {
                        types.Add(type);
                    }
                }
                return types.ToArray();
            }
        }

        private readonly struct Subscription
        {
            public Subscription(ITypedEventContext target, EventContextCallback callback)
            {
                Target = target;
                Callback = callback;
            }

            public ITypedEventContext Target { get; }

            public EventContextCallback Callback { get; }
        }
    }
}
