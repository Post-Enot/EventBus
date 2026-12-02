#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Сериализуемое текстовое поле выражения фильтра. Компиляция кэшируется по тексту,
    /// типу контекста и экземпляру реестра, поэтому повторные вычисления не разбирают строку.
    /// </summary>
    [Serializable]
    public sealed class FilterExpression
    {
        #region Inspector
        [SerializeField] private string text = string.Empty;
        #endregion

        /// <summary>Текст выражения.</summary>
        public string Text
        {
            get => text;
            set
            {
                string next = value ?? string.Empty;
                if (string.Equals(text, next, StringComparison.Ordinal))
                {
                    return;
                }
                text = next;
                _program = null;
            }
        }

        /// <summary>Поле пустое — фильтр не задан.</summary>
        public bool IsEmpty => string.IsNullOrWhiteSpace(text);

        [NonSerialized] private object? _program;
        [NonSerialized] private Type? _programContextType;
        [NonSerialized] private FilterRegistry? _programRegistry;
        [NonSerialized] private string? _programSource;

        /// <summary>Компилирует выражение под контекст <typeparamref name="TContext"/> без логгера.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="registry"/> равен <see langword="null"/>.</exception>
        public FilterProgram<TContext> Compile<TContext>(FilterRegistry registry)
            where TContext : IFilterContext
            => Compile<TContext>(registry, null);

        /// <summary>Компилирует выражение под контекст <typeparamref name="TContext"/> (с кэшем).</summary>
        /// <exception cref="ArgumentNullException"><paramref name="registry"/> равен <see langword="null"/>.</exception>
        public FilterProgram<TContext> Compile<TContext>(FilterRegistry registry, ILogger? logger)
            where TContext : IFilterContext
        {
            if (registry == null)
            {
                throw new ArgumentNullException(nameof(registry));
            }
            if ((_program is FilterProgram<TContext> cached)
                && ReferenceEquals(_programRegistry, registry)
                && (_programContextType == typeof(TContext))
                && string.Equals(_programSource, text, StringComparison.Ordinal))
            {
                return cached;
            }
            FilterProgram<TContext> program = FilterCompiler.Compile<TContext>(text, registry, logger);
            _program = program;
            _programContextType = typeof(TContext);
            _programRegistry = registry;
            _programSource = text;
            return program;
        }

        /// <summary>Проверяет контекст без логгера.</summary>
        public bool Pass<TContext>(in TContext context, FilterRegistry registry)
            where TContext : IFilterContext
            => Pass<TContext>(context, registry, null);

        /// <summary>
        /// Проверяет контекст. Для пустого выражения возвращает <see langword="false"/>:
        /// «фильтр не задан» — это решение вызывающего, а не «совпало».
        /// </summary>
        public bool Pass<TContext>(in TContext context, FilterRegistry registry, ILogger? logger)
            where TContext : IFilterContext
            => !IsEmpty && Compile<TContext>(registry, logger).Evaluate(context);

        /// <summary>Диагностики без привязки к типу контекста — для редактора.</summary>
        public IReadOnlyList<FilterDiagnostic> Validate(FilterRegistry registry) => FilterCompiler.Validate(text, registry);

        /// <inheritdoc />
        public override string ToString() => text;
    }
}
