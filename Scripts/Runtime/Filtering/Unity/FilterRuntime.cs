#nullable enable

using System;
using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Связка «шина + реестр фильтров»: подписывает каналы на события и раздаёт их подписчикам.
    /// Типизированный канал не упаковывает payload; универсальный контекст можно создать вручную.
    /// </summary>
    /// <remarks>
    /// Экземпляр не потокобезопасен и живёт в главном потоке. Кэш программ сбрасывается
    /// при доменной перезагрузке вместе с самим рантаймом — статики здесь нет.
    /// </remarks>
    public sealed class FilterRuntime : IDisposable
    {
        /// <summary>Создаёт рантайм фильтров.</summary>
        /// <param name="registry">Реестр функций.</param>
        /// <param name="eventBus">Шина, события которой перехватываются.</param>
        /// <exception cref="ArgumentNullException">Аргумент равен <see langword="null"/>.</exception>
        public FilterRuntime(FilterRegistry registry, IEventBus eventBus) : this(registry, eventBus, null) { }

        /// <summary>Создаёт рантайм фильтров.</summary>
        /// <param name="registry">Реестр функций.</param>
        /// <param name="eventBus">Шина, события которой перехватываются.</param>
        /// <param name="logger">Логгер исключений функций. Может быть <see langword="null"/>.</param>
        /// <exception cref="ArgumentNullException">Аргумент равен <see langword="null"/>.</exception>
        public FilterRuntime(FilterRegistry registry, IEventBus eventBus, ILogger? logger)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
            _logger = logger;
        }

        /// <summary>Реестр, по которому компилируются выражения.</summary>
        public FilterRegistry Registry => _registry;

        private readonly FilterRegistry _registry;
        private readonly IEventBus _eventBus;
        private readonly ILogger? _logger;
        private readonly List<IDisposable> _channels = new();
        private bool _isDisposed;

        /// <summary>Подписывает канал на событие без состояния мира.</summary>
        public FilterChannel<EventContext<TEvent>> Tap<TEvent>() where TEvent : struct => Tap<TEvent>(null);

        /// <summary>
        /// Подписывает канал на событие <typeparamref name="TEvent"/>.
        /// Payload передаётся в <see cref="EventContext{TEvent}"/> по значению и не упаковывается.
        /// </summary>
        public FilterChannel<EventContext<TEvent>> Tap<TEvent>(object? scope = null) where TEvent : struct
        {
            if (_isDisposed)
            {
                throw new ObjectDisposedException(nameof(FilterRuntime));
            }
            FilterChannel<EventContext<TEvent>> channel = new(_registry, _logger);
            EventCallback<TEvent> callback = payload => channel.Dispatch(new EventContext<TEvent>(payload, scope));
            _eventBus.Register(callback);
            channel.SetUnsubscribe(() => _ = _eventBus.Unregister(callback));
            _channels.Add(channel);
            return channel;
        }

        /// <summary>
        /// Создаёт канал для собственного контекста. События в него отправляет сам проект:
        /// <see cref="FilterChannel{TContext}.Dispatch"/>.
        /// </summary>
        public FilterChannel<TContext> CreateChannel<TContext>() where TContext : IFilterContext
        {
            if (_isDisposed)
            {
                throw new ObjectDisposedException(nameof(FilterRuntime));
            }
            FilterChannel<TContext> channel = new(_registry, _logger);
            _channels.Add(channel);
            return channel;
        }

        /// <summary>Отписывает все каналы.</summary>
        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }
            _isDisposed = true;
            foreach (IDisposable channel in _channels)
            {
                channel.Dispose();
            }
            _channels.Clear();
        }
    }
}
