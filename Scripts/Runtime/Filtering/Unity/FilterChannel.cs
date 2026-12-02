#nullable enable

using System;
using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Канал одного типа контекста: хранит связанные выражения, вычисляет их на каждом событии
    /// и вызывает подписчиков. Контекст передаётся по <c>in</c>, без упаковки.
    /// </summary>
    /// <typeparam name="TContext">Тип контекста, под который компилируются выражения.</typeparam>
    public sealed class FilterChannel<TContext> : IDisposable
        where TContext : IFilterContext
    {
        #region Inner
        private sealed class Binding : IDisposable
        {
            public Binding(FilterProgram<TContext> program, Action callback)
            {
                Program = program;
                Callback = callback;
            }

            public FilterProgram<TContext> Program { get; }

            public Action Callback { get; }

            public bool IsDisposed { get; private set; }

            public void Dispose() => IsDisposed = true;
        }
        #endregion

        internal FilterChannel(FilterRegistry registry, ILogger? logger)
        {
            _registry = registry;
            _logger = logger;
        }

        /// <summary>Сколько выражений подписано на канал.</summary>
        public int Count => _bindings.Count;

        private readonly FilterRegistry _registry;
        private readonly ILogger? _logger;
        private readonly List<Binding> _bindings = new();
        private Action? _unsubscribe;
        private bool _isDisposed;

        /// <summary>Компилирует выражение под этот контекст; ошибки — в диагностике программы.</summary>
        public FilterProgram<TContext> Bind(string expression)
            => FilterCompiler.Compile<TContext>(expression, _registry, _logger);

        /// <summary>
        /// Подписывает действие на выражение: оно вызовется, когда фильтр пройдёт.
        /// Возвращённый объект снимает подписку.
        /// </summary>
        public IDisposable When(string expression, Action callback)
        {
            if (callback == null)
            {
                throw new ArgumentNullException(nameof(callback));
            }
            if (_isDisposed)
            {
                throw new ObjectDisposedException(nameof(FilterChannel<TContext>));
            }

            FilterProgram<TContext> program = Bind(expression);
            Binding binding = new(program, callback);
            _bindings.Add(binding);
            return binding;
        }

        /// <summary>Вычисляет все подписки на контексте.</summary>
        public void Dispatch(in TContext context)
        {
            if (_isDisposed)
            {
                return;
            }

            // Обратный проход безопаснее: подписчик может снять себя во время вызова.
            for (int i = _bindings.Count - 1; i >= 0; i -= 1)
            {
                Binding binding = _bindings[i];
                if (binding.IsDisposed)
                {
                    _bindings.RemoveAt(i);
                    continue;
                }
                if (binding.Program.Evaluate(context))
                {
                    binding.Callback();
                }
            }
        }

        /// <summary>Снимает все подписки и отписывается от источника.</summary>
        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }
            _isDisposed = true;
            _bindings.Clear();
            Action? unsubscribe = _unsubscribe;
            _unsubscribe = null;
            unsubscribe?.Invoke();
        }

        internal void SetUnsubscribe(Action unsubscribe) => _unsubscribe = unsubscribe;
    }
}
