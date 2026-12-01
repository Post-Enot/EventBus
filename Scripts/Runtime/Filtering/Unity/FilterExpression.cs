#nullable enable

using System;
using System.Collections.Generic;
using UnityEngine;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Сериализуемое текстовое поле выражения фильтра. Компиляция кэшируется по тексту и реестру,
    /// поэтому повторные вызовы <see cref="Pass"/> в кадре не разбирают строку заново.
    /// </summary>
    [Serializable]
    public sealed class FilterExpression
    {
        #region Inspector
        [SerializeField] private string text = string.Empty;
        #endregion

        [NonSerialized] private FilterProgram? _program;
        [NonSerialized] private FilterRegistry? _programRegistry;
        [NonSerialized] private string? _programSource;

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

        /// <summary>Компилирует выражение (с кэшем) и возвращает программу.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="registry"/> равен <see langword="null"/>.</exception>
        public FilterProgram Compile(FilterRegistry registry, ILogger? logger = null)
        {
            if (registry == null)
            {
                throw new ArgumentNullException(nameof(registry));
            }

            if ((_program != null)
                && ReferenceEquals(_programRegistry, registry)
                && string.Equals(_programSource, text, StringComparison.Ordinal))
            {
                return _program;
            }

            _program = FilterCompiler.Compile(text, registry, logger);
            _programRegistry = registry;
            _programSource = text;
            return _program;
        }

        /// <summary>
        /// Проверяет контекст. Для пустого выражения возвращает <see langword="false"/>:
        /// «фильтр не задан» — это решение вызывающего, а не «совпало».
        /// </summary>
        public bool Pass(FilterContext context, FilterRegistry registry, ILogger? logger = null)
            => !IsEmpty && Compile(registry, logger).Evaluate(context);

        /// <summary>Диагностики компиляции без вычисления.</summary>
        public IReadOnlyList<FilterDiagnostic> Validate(FilterRegistry registry)
            => Compile(registry).Diagnostics;

        /// <inheritdoc />
        public override string ToString() => text;
    }
}
