#nullable enable

using System;
using System.Collections.Generic;
using System.Reflection;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Связка «шина + реестр фильтров»: перехватывает события, компилирует выражения с кэшем,
    /// держит последние события для отладки и сообщает подписчикам готовый <see cref="FilterContext"/>.
    /// </summary>
    /// <remarks>
    /// Экземпляр не потокобезопасен и живёт в главном потоке. Кэш программ сбрасывается
    /// при доменной перезагрузке вместе с самим рантаймом — статики здесь нет.
    /// </remarks>
    public sealed class FilterRuntime : IDisposable
    {
        /// <summary>Сколько последних событий хранится для отладки.</summary>
        public const int RecentEventsCapacity = 32;

        private readonly FilterRegistry _registry;
        private readonly ILogger? _logger;
        private readonly EventTap _tap;
        private readonly Dictionary<string, FilterProgram> _cache = new(StringComparer.Ordinal);
        private readonly Queue<FilterContext> _recentEvents = new();
        private FilterContext[]? _recentSnapshot;
        private bool _isDisposed;

        /// <summary>Создаёт рантайм фильтров.</summary>
        /// <param name="registry">Реестр функций и событий.</param>
        /// <param name="eventBus">Шина, события которой перехватываются.</param>
        /// <param name="scope">Корень состояния проекта-потребителя. Может быть <see langword="null"/>.</param>
        /// <param name="logger">Логгер исключений функций. Может быть <see langword="null"/>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="registry"/> или <paramref name="eventBus"/> равны <see langword="null"/>.</exception>
        public FilterRuntime(FilterRegistry registry, IEventBus eventBus, object? scope = null, ILogger? logger = null)
        {
            _registry = registry ?? throw new ArgumentNullException(nameof(registry));
            _logger = logger;
            Scope = scope;
            _tap = new EventTap(eventBus);
            _tap.Received += OnEventReceived;
        }

        /// <summary>Реестр, по которому компилируются выражения.</summary>
        public FilterRegistry Registry => _registry;

        /// <summary>Корень состояния, который попадает в <see cref="FilterContext.Scope"/>.</summary>
        public object? Scope { get; set; }

        /// <summary>Готовый контекст по каждому перехваченному событию.</summary>
        public event Action<FilterContext>? EventReceived;

        /// <summary>Последние перехваченные события, от старых к новым.</summary>
        public IReadOnlyList<FilterContext> RecentEvents
        {
            get
            {
                if (_recentSnapshot == null)
                {
                    _recentSnapshot = _recentEvents.ToArray();
                }
                return _recentSnapshot;
            }
        }

        /// <summary>Компилирует выражение с кэшированием по точному тексту.</summary>
        public FilterProgram Compile(string source)
        {
            string text = source ?? string.Empty;
            if (_cache.TryGetValue(text, out FilterProgram? cached))
            {
                return cached;
            }
            FilterProgram program = FilterCompiler.Compile(text, _registry, _logger);
            _cache.Add(text, program);
            return program;
        }

        /// <summary>Компилирует (из кэша) и вычисляет выражение.</summary>
        public bool Evaluate(string source, FilterContext context) => Compile(source).Evaluate(context);

        /// <summary>Перехватывает событие из инспекторской ссылки.</summary>
        public void AddTap(TypedEvent reference) => _tap.Add(reference);

        /// <summary>Перехватывает событие указанного типа без рефлексии.</summary>
        public void AddTap<TEvent>()
            where TEvent : struct
            => _tap.Add<TEvent>();

        /// <summary>Перехватывает событие, известное только как <see cref="Type"/> (рефлексия).</summary>
        public void AddTap(Type eventType) => _tap.Add(eventType);

        /// <summary>Перехватывает все события сборки, помеченные <see cref="TypedEventAttribute"/>.</summary>
        public void AddTapsFromAssembly(Assembly assembly) => _tap.AddAllFromAssembly(assembly);

        /// <summary>Сбрасывает кэш скомпилированных выражений.</summary>
        public void ClearCache()
        {
            _cache.Clear();
            _recentSnapshot = null;
        }

        /// <summary>Отписывается от событий и забывает кэш.</summary>
        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }
            _isDisposed = true;
            _tap.Received -= OnEventReceived;
            _tap.Dispose();
            _cache.Clear();
            _recentEvents.Clear();
            _recentSnapshot = null;
            EventReceived = null;
        }

        private void OnEventReceived(Type eventType, object? payload)
        {
            FilterContext context = FilterContext.FromEvent(eventType, payload, Scope);
            Remember(context);
            EventReceived?.Invoke(context);
        }

        private void Remember(FilterContext context)
        {
            _recentEvents.Enqueue(context);
            while (_recentEvents.Count > RecentEventsCapacity)
            {
                _ = _recentEvents.Dequeue();
            }
            _recentSnapshot = null;
        }
    }
}
