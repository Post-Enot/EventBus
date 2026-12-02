#nullable enable

using System;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Компиляция текста выражения в <see cref="FilterProgram{TContext}"/>.</summary>
    public static class FilterCompiler
    {
        /// <summary>Компилирует выражение без логгера исключений.</summary>
        /// <exception cref="ArgumentNullException"><paramref name="registry"/> равен <see langword="null"/>.</exception>
        public static FilterProgram<TContext> Compile<TContext>(string? source, FilterRegistry registry)
            where TContext : IFilterContext
            => Compile<TContext>(source, registry, null);

        /// <summary>
        /// Разбирает и связывает выражение под конкретный тип контекста.
        /// Ошибки не бросаются: они складываются в диагностику программы, а сама программа
        /// становится невалидной и всегда возвращает ложь.
        /// </summary>
        /// <typeparam name="TContext">Тип контекста, который будут принимать функции.</typeparam>
        /// <param name="source">Текст выражения.</param>
        /// <param name="registry">Реестр функций.</param>
        /// <param name="logger">Логгер исключений функций. Может быть <see langword="null"/>.</param>
        /// <exception cref="ArgumentNullException"><paramref name="registry"/> равен <see langword="null"/>.</exception>
        public static FilterProgram<TContext> Compile<TContext>(
            string? source,
            FilterRegistry registry,
            ILogger? logger)
            where TContext : IFilterContext
        {
            if (registry == null)
            {
                throw new ArgumentNullException(nameof(registry));
            }

            string text = source ?? string.Empty;
            FilterDiagnostics diagnostics = new();
            if (string.IsNullOrWhiteSpace(text))
            {
                diagnostics.Error(
                    FilterDiagnosticCodes.EmptyExpression,
                    "The expression is empty: at least one function call is required.",
                    0,
                    text.Length);
                return new FilterProgram<TContext>(text, null, diagnostics.Items, isApplicable: false, logger);
            }

            System.Collections.Generic.List<FilterToken> tokens = FilterTokenizer.Tokenize(text, diagnostics);
            FilterCallAst? root = FilterParser.Parse(tokens, diagnostics);
            Func<TContext, bool>? predicate = null;
            bool isApplicable = true;

            if ((root != null) && !diagnostics.HasErrors)
            {
                FilterBinder<TContext> binder = new(registry, diagnostics, logger);
                predicate = binder.Bind(root);
                isApplicable = binder.IsApplicable;
            }

            return new FilterProgram<TContext>(
                text,
                diagnostics.HasErrors ? null : predicate,
                diagnostics.Items,
                isApplicable,
                logger);
        }

        /// <summary>
        /// Проверяет выражение без привязки к типу контекста: синтаксис, имена, арность,
        /// приводимость литералов. Для редактора и подсказок.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="registry"/> равен <see langword="null"/>.</exception>
        public static System.Collections.Generic.IReadOnlyList<FilterDiagnostic> Validate(
            string? source,
            FilterRegistry registry)
            => FilterValidator.Validate(source, registry);
    }
}
