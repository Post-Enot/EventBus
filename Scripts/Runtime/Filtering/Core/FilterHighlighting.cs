#nullable enable

using System;
using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Класс фрагмента выражения для подсветки.</summary>
    public enum FilterHighlightClass
    {
        /// <summary>Пробелы и прочий текст между токенами.</summary>
        Plain,
        /// <summary>Функция проекта.</summary>
        Function,
        /// <summary>Встроенная функция: all, any, none, not.</summary>
        Builtin,
        /// <summary>Литерал: число, строка, символ, true/false.</summary>
        Literal,
        /// <summary>Скобки и запятые.</summary>
        Punctuation,
        /// <summary>Имя, которого нет среди функций.</summary>
        Unknown
    }

    /// <summary>Фрагмент текста выражения с классом подсветки.</summary>
    public readonly struct FilterHighlightSpan
    {
        /// <summary>Создаёт фрагмент.</summary>
        /// <param name="start">Начало в исходном тексте.</param>
        /// <param name="length">Длина фрагмента.</param>
        /// <param name="highlightClass">Класс подсветки.</param>
        public FilterHighlightSpan(int start, int length, FilterHighlightClass highlightClass)
        {
            Start = start;
            Length = length;
            HighlightClass = highlightClass;
        }

        /// <summary>Начало в исходном тексте.</summary>
        public int Start { get; }

        /// <summary>Длина фрагмента.</summary>
        public int Length { get; }

        /// <summary>Класс подсветки.</summary>
        public FilterHighlightClass HighlightClass { get; }

        /// <inheritdoc />
        public override string ToString() => $"{HighlightClass}[{Start}..{Start + Length})";
    }

    /// <summary>
    /// Разбивает текст выражения на фрагменты с классами подсветки. Используется редакторным
    /// превью; разбор — тот же токенайзер, что у компилятора, поэтому подсветка не расходится с языком.
    /// </summary>
    public static class FilterHighlighting
    {
        /// <summary>
        /// Описывает текст для подсветки. Никогда не бросает: ошибки разбора просто дают
        /// фрагменты <see cref="FilterHighlightClass.Unknown"/>.
        /// </summary>
        /// <param name="source">Текст выражения.</param>
        /// <param name="registry">Реестр функций; может быть <see langword="null"/> — тогда все имена неопознаны.</param>
        public static IReadOnlyList<FilterHighlightSpan> Describe(string? source, FilterRegistry? registry)
        {
            var spans = new List<FilterHighlightSpan>();
            if (string.IsNullOrEmpty(source))
            {
                return spans;
            }

            var diagnostics = new FilterDiagnostics();
            List<FilterToken> tokens = FilterTokenizer.Tokenize(source, diagnostics);

            int position = 0;
            for (int i = 0; i < tokens.Count; i += 1)
            {
                FilterToken token = tokens[i];
                if (token.Kind == FilterTokenKind.End)
                {
                    break;
                }
                if (token.Start > position)
                {
                    spans.Add(new FilterHighlightSpan(position, token.Start - position, FilterHighlightClass.Plain));
                }

                FilterHighlightClass highlightClass = Classify(token, registry);
                spans.Add(new FilterHighlightSpan(token.Start, token.Length, highlightClass));
                position = token.Start + token.Length;
            }

            if (position < source.Length)
            {
                spans.Add(new FilterHighlightSpan(position, source.Length - position, FilterHighlightClass.Plain));
            }
            return spans;
        }

        private static FilterHighlightClass Classify(FilterToken token, FilterRegistry? registry)
        {
            switch (token.Kind)
            {
                case FilterTokenKind.Literal:
                    return FilterHighlightClass.Literal;
                case FilterTokenKind.LeftParen:
                case FilterTokenKind.RightParen:
                case FilterTokenKind.Comma:
                    return FilterHighlightClass.Punctuation;
                case FilterTokenKind.Identifier:
                    if (IsBuiltin(token.Text))
                    {
                        return FilterHighlightClass.Builtin;
                    }
                    if ((registry != null) && (registry.GetMethods(token.Text).Count > 0))
                    {
                        return FilterHighlightClass.Function;
                    }
                    return FilterHighlightClass.Unknown;
                default:
                    return FilterHighlightClass.Unknown;
            }
        }

        private static bool IsBuiltin(string name)
            => (name == "all") || (name == "any") || (name == "none") || (name == "not");
    }
}
