#nullable enable

using System;
using System.Collections.Generic;
using PostEnot.Toolkits.EventManagement.Filtering;

namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>Откуда взялся кандидат автодополнения.</summary>
    internal enum FilterCompletionKind
    {
        Function,
        Builtin,
        Literal
    }

    /// <summary>Кандидат автодополнения.</summary>
    internal readonly struct FilterCompletionItem
    {
        public FilterCompletionItem(
            string name,
            string signature,
            string? description,
            FilterCompletionKind kind,
            int argumentCount)
        {
            Name = name;
            Signature = signature;
            Description = description;
            Kind = kind;
            ArgumentCount = argumentCount;
        }

        public string Name { get; }

        public string Signature { get; }

        public string? Description { get; }

        public FilterCompletionKind Kind { get; }

        public int ArgumentCount { get; }
    }

    /// <summary>Что подставлять и какие есть варианты.</summary>
    internal readonly struct FilterCompletionResult
    {
        public static readonly FilterCompletionResult Empty = new(0, 0, Array.Empty<FilterCompletionItem>());

        public FilterCompletionResult(int replaceStart, int replaceLength, IReadOnlyList<FilterCompletionItem> items)
        {
            ReplaceStart = replaceStart;
            ReplaceLength = replaceLength;
            Items = items;
        }

        public int ReplaceStart { get; }

        public int ReplaceLength { get; }

        public IReadOnlyList<FilterCompletionItem> Items { get; }

        public bool HasItems => Items.Count > 0;
    }

    /// <summary>Результат подстановки кандидата.</summary>
    internal readonly struct FilterCompletionApply
    {
        public FilterCompletionApply(string text, int caret)
        {
            Text = text;
            Caret = caret;
        }

        public string Text { get; }

        public int Caret { get; }
    }

    /// <summary>
    /// Автодополнение и справка по каретке. Чистая логика без UIElements — покрывается тестами.
    /// </summary>
    internal static class FilterCompletion
    {
        /// <summary>Ищет кандидатов для слова под кареткой.</summary>
        public static FilterCompletionResult Compute(
            string? text,
            int caret,
            FilterRegistry registry,
            Type? contextType,
            int limit = 8)
        {
            string source = text ?? string.Empty;
            int index = Math.Clamp(caret, 0, source.Length);
            (int start, int length, string word) = GetWord(source, index);

            var candidates = new List<FilterCompletionItem>();
            AddBuiltins(candidates);
            candidates.Add(new FilterCompletionItem("true", "true", "Логическая истина", FilterCompletionKind.Literal, 0));
            candidates.Add(new FilterCompletionItem("false", "false", "Логическая ложь", FilterCompletionKind.Literal, 0));

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            IReadOnlyList<FilterMethodInfo> methods = registry.Methods;
            for (int i = 0; i < methods.Count; i += 1)
            {
                FilterMethodInfo method = methods[i];
                if (!IsApplicableTo(method, contextType) || !seen.Add(method.Name))
                {
                    continue;
                }
                candidates.Add(new FilterCompletionItem(
                    method.Name,
                    method.Signature,
                    method.Description,
                    FilterCompletionKind.Function,
                    method.ArgumentCount));
            }

            var ranked = new List<FilterCompletionItem>();
            for (int i = 0; i < candidates.Count; i += 1)
            {
                FilterCompletionItem candidate = candidates[i];
                if (Matches(candidate.Name, word))
                {
                    ranked.Add(candidate);
                }
            }
            ranked.Sort((left, right) => Compare(left, right, word));

            if (ranked.Count > limit)
            {
                ranked.RemoveRange(limit, ranked.Count - limit);
            }
            return new FilterCompletionResult(start, length, ranked);
        }

        /// <summary>Подставляет кандидата вместо слова под кареткой.</summary>
        public static FilterCompletionApply Apply(
            string? text,
            FilterCompletionResult result,
            FilterCompletionItem item)
        {
            string source = text ?? string.Empty;
            string insert = item.Kind == FilterCompletionKind.Literal
                ? item.Name
                : item.ArgumentCount == 0
                    ? $"{item.Name}()"
                    : $"{item.Name}(";

            int start = Math.Clamp(result.ReplaceStart, 0, source.Length);
            int length = Math.Clamp(result.ReplaceLength, 0, source.Length - start);
            string next = source.Substring(0, start) + insert + source.Substring(start + length);
            return new FilterCompletionApply(next, start + insert.Length);
        }

        /// <summary>
        /// Справка по функции под кареткой (или сразу после её открывающей скобки).
        /// Возвращает подпись с описанием либо <see langword="null"/>.
        /// </summary>
        public static string? SignatureAt(string? text, int caret, FilterRegistry registry)
        {
            string source = text ?? string.Empty;
            int index = Math.Clamp(caret, 0, source.Length);
            (_, _, string word) = GetWord(source, index);

            if (word.Length == 0)
            {
                // Курсор сразу после '(' — берём имя вызываемой функции.
                int cursor = index - 1;
                while ((cursor >= 0) && char.IsWhiteSpace(source[cursor]))
                {
                    cursor -= 1;
                }
                if ((cursor < 0) || (source[cursor] != '('))
                {
                    return null;
                }
                (_, _, word) = GetWord(source, cursor);
            }

            if (word.Length == 0)
            {
                return null;
            }

            string? builtin = BuiltinSignature(word);
            if (builtin != null)
            {
                return builtin;
            }

            IReadOnlyList<FilterMethodInfo> methods = registry.GetMethods(word);
            if (methods.Count == 0)
            {
                return null;
            }

            FilterMethodInfo method = methods[0];
            return string.IsNullOrEmpty(method.Description)
                ? method.SignatureWithContext
                : $"{method.SignatureWithContext} — {method.Description}";
        }

        private static string? BuiltinSignature(string name) => name switch
        {
            "all" => "all(a, b, …): bool — истина, когда истинны все аргументы",
            "any" => "any(a, b, …): bool — истина, когда истинен хотя бы один аргумент",
            "none" => "none(a, b, …): bool — истина, когда ни один аргумент не истинен",
            "not" => "not(value): bool — отрицание",
            _ => null
        };

        private static void AddBuiltins(List<FilterCompletionItem> items)
        {
            items.Add(new FilterCompletionItem("all", "all(...)", "Истина, когда истинны все аргументы", FilterCompletionKind.Builtin, 0));
            items.Add(new FilterCompletionItem("any", "any(...)", "Истина, когда истинен хотя бы один аргумент", FilterCompletionKind.Builtin, 0));
            items.Add(new FilterCompletionItem("none", "none(...)", "Истина, когда ни один аргумент не истинен", FilterCompletionKind.Builtin, 0));
            items.Add(new FilterCompletionItem("not", "not(value)", "Отрицание", FilterCompletionKind.Builtin, 1));
        }

        private static bool Matches(string name, string word)
        {
            if (word.Length == 0)
            {
                return true;
            }
            return name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int Compare(FilterCompletionItem left, FilterCompletionItem right, string word)
        {
            int leftTier = Tier(left.Name, word);
            int rightTier = Tier(right.Name, word);
            if (leftTier != rightTier)
            {
                return leftTier.CompareTo(rightTier);
            }

            // Сначала короткие имена: при запросе "al" ожидается "all", а не "always_false".
            int lengthCompare = left.Name.Length.CompareTo(right.Name.Length);
            if (lengthCompare != 0)
            {
                return lengthCompare;
            }

            int kindCompare = ((int)left.Kind).CompareTo((int)right.Kind);
            return kindCompare != 0
                ? kindCompare
                : string.Compare(left.Name, right.Name, StringComparison.OrdinalIgnoreCase);
        }

        private static int Tier(string name, string word)
        {
            if (word.Length == 0)
            {
                return 0;
            }
            return name.StartsWith(word, StringComparison.OrdinalIgnoreCase) ? 0 : 1;
        }

        private static bool IsApplicableTo(FilterMethodInfo method, Type? contextType)
        {
            if (contextType == null)
            {
                return true;
            }
            return (method.ContextType == null)
                || (method.ContextType == contextType)
                || (method.ContextType == typeof(IFilterContext));
        }

        private static (int Start, int Length, string Word) GetWord(string source, int caret)
        {
            int start = caret;
            while ((start > 0) && IsWordChar(source[start - 1]))
            {
                start -= 1;
            }
            return (start, caret - start, source.Substring(start, caret - start));
        }

        private static bool IsWordChar(char symbol)
            => char.IsLetterOrDigit(symbol) || (symbol == '_');
    }
}
