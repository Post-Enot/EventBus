#nullable enable

using System.Collections.Generic;
using System.Text;
using PostEnot.Toolkits.EventManagement.Filtering;
using UnityEditor;
using UnityEngine;

namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>Собирает rich-text представление выражения для подсвеченного превью.</summary>
    public static class FilterPreviewText
    {
        /// <summary>Строит текст с тегами цвета по классам подсветки.</summary>
        public static string Build(string? source, FilterRegistry? registry)
        {
            if (string.IsNullOrEmpty(source))
            {
                return string.Empty;
            }

            IReadOnlyList<FilterHighlightSpan> spans = FilterHighlighting.Describe(source, registry);
            StringBuilder builder = new(source.Length + (spans.Count * 24));
            for (int i = 0; i < spans.Count; i += 1)
            {
                FilterHighlightSpan span = spans[i];
                if (span.Length <= 0)
                {
                    continue;
                }
                string fragment = source.Substring(span.Start, span.Length);
                string? color = ColorFor(span.HighlightClass);
                if (color == null)
                {
                    builder.Append(EscapeLiteral(fragment, span.HighlightClass));
                    continue;
                }
                builder.Append("<color=").Append(color).Append('>');
                builder.Append(EscapeLiteral(fragment, span.HighlightClass));
                builder.Append("</color>");
            }
            return builder.ToString();
        }

        private static string? ColorFor(FilterHighlightClass highlightClass)
        {
            bool isPro = EditorGUIUtility.isProSkin;
            return highlightClass switch
            {
                FilterHighlightClass.Function => isPro ? "#7CB3FF" : "#0050A0",
                FilterHighlightClass.Builtin => isPro ? "#C586C0" : "#AF00DB",
                FilterHighlightClass.Literal => isPro ? "#B5CEA8" : "#098658",
                FilterHighlightClass.Unknown => isPro ? "#F48771" : "#A31515",
                _ => null
            };
        }

        /// <summary>
        /// Текст строкового/символьного литерала оборачивается в <c>noparse</c>, чтобы rich-text
        /// не пытался интерпретировать содержимое (в строке может встретиться '&lt;').
        /// </summary>
        private static string EscapeLiteral(string fragment, FilterHighlightClass highlightClass)
        {
            if (highlightClass != FilterHighlightClass.Literal || fragment.Length < 2)
            {
                return fragment;
            }

            char quote = fragment[0];
            if ((quote != '"') && (quote != '\''))
            {
                return fragment;
            }
            if (fragment[fragment.Length - 1] != quote)
            {
                // Литерал не закрыт — показываем как есть, но без интерпретации.
                return $"<noparse>{fragment}</noparse>";
            }

            string inner = fragment.Substring(1, fragment.Length - 2);
            return inner.Length == 0
                ? fragment
                : $"{quote}<noparse>{inner}</noparse>{quote}";
        }
    }
}
