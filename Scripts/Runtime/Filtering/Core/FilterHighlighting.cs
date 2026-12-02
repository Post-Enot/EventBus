#nullable enable

using System;
using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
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
            List<FilterHighlightSpan> spans = new();
            if (string.IsNullOrEmpty(source))
            {
                return spans;
            }

            FilterDiagnostics diagnostics = new();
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
                    if (registry != null)
                    {
                        IReadOnlyList<FilterMethodInfo> methods = registry.GetMethods(token.Text);
                        if (methods.Count > 0)
                        {
                            return ClassifyFunction(methods);
                        }
                    }
                    return FilterHighlightClass.Unknown;
                default:
                    return FilterHighlightClass.Unknown;
            }
        }

        /// <summary>
        /// Пометка «побочный эффект» — свойство объявления, а не вызова: если под одним именем
        /// объявлены функции для разных контекстов, достаточно одной помеченной, чтобы имя
        /// подсвечивалось как меняющее состояние.
        /// </summary>
        private static FilterHighlightClass ClassifyFunction(IReadOnlyList<FilterMethodInfo> methods)
        {
            for (int i = 0; i < methods.Count; i += 1)
            {
                if (methods[i].HasSideEffects)
                {
                    return FilterHighlightClass.SideEffectFunction;
                }
            }
            return FilterHighlightClass.Function;
        }

        private static bool IsBuiltin(string name)
            => (name == "all") || (name == "any") || (name == "none") || (name == "not") || (name == "if");
    }
}
