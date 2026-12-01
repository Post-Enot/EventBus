#nullable enable

using System;
using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Компиляция текста выражения в <see cref="FilterProgram"/>.</summary>
    public static class FilterCompiler
    {
        /// <summary>
        /// Разбирает и связывает выражение. Ошибки не бросаются: они складываются в диагностику программы,
        /// а сама программа становится невалидной и всегда возвращает ложь.
        /// </summary>
        /// <param name="source">Текст выражения.</param>
        /// <param name="registry">Реестр функций и известных событий.</param>
        /// <param name="logger">Логгер для исключений внутри функций. Может быть <see langword="null"/>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="registry"/> равен <see langword="null"/>.</exception>
        public static FilterProgram Compile(string? source, FilterRegistry registry, ILogger? logger = null)
        {
            if (registry == null)
            {
                throw new ArgumentNullException(nameof(registry));
            }

            string text = source ?? string.Empty;
            var diagnostics = new FilterDiagnostics();
            if (string.IsNullOrWhiteSpace(text))
            {
                diagnostics.Error(
                    FilterDiagnosticCodes.EmptyExpression,
                    "Выражение пустое: нужна хотя бы одна функция.",
                    0,
                    text.Length);
                return new FilterProgram(text, null, diagnostics.Items, requiresEvent: false, logger);
            }

            List<FilterToken> tokens = FilterTokenizer.Tokenize(text, diagnostics);
            FilterNode? root = FilterParser.Parse(tokens, diagnostics);
            bool requiresEvent = false;

            if ((root != null) && !diagnostics.HasErrors)
            {
                var binder = new FilterBinder(registry, diagnostics, logger);
                root = binder.Bind(root);
                requiresEvent = binder.RequiresEvent;
            }

            return new FilterProgram(
                text,
                diagnostics.HasErrors ? null : root,
                diagnostics.Items,
                requiresEvent,
                logger);
        }
    }
}
