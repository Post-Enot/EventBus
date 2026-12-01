#nullable enable

using System.Collections.Generic;
using System.Text;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Преобразование имён C#-методов в имена функций языка и подсказки по опечаткам.</summary>
    internal static class FilterNaming
    {
        /// <summary><c>IsBook</c> → <c>is_book</c>; аббревиатуры разделяются: <c>IsUIItem</c> → <c>is_ui_item</c>.</summary>
        public static string ToSnakeCase(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return string.Empty;
            }

            var builder = new StringBuilder(name.Length + 8);
            for (int i = 0; i < name.Length; i += 1)
            {
                char current = name[i];
                if (!char.IsUpper(current))
                {
                    builder.Append(current);
                    continue;
                }

                if (i > 0)
                {
                    char previous = name[i - 1];
                    bool previousIsLowerOrDigit = char.IsLower(previous) || char.IsDigit(previous);
                    bool nextIsLower = (i + 1 < name.Length) && char.IsLower(name[i + 1]);
                    if (previousIsLowerOrDigit || (char.IsUpper(previous) && nextIsLower))
                    {
                        builder.Append('_');
                    }
                }
                builder.Append(char.ToLowerInvariant(current));
            }
            return builder.ToString();
        }

        /// <summary>Ищет ближайшее по написанию имя; возвращает <see langword="null"/>, если ничего похожего нет.</summary>
        public static string? Suggest(string name, IReadOnlyList<string> candidates)
        {
            if (string.IsNullOrEmpty(name) || (candidates == null) || (candidates.Count == 0))
            {
                return null;
            }

            string? best = null;
            int bestDistance = int.MaxValue;
            for (int i = 0; i < candidates.Count; i += 1)
            {
                int distance = Distance(name, candidates[i]);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = candidates[i];
                }
            }

            int threshold = System.Math.Max(2, name.Length / 3);
            return bestDistance <= threshold ? best : null;
        }

        private static int Distance(string left, string right)
        {
            if (string.Equals(left, right, System.StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }

            int[] previous = new int[right.Length + 1];
            int[] current = new int[right.Length + 1];
            for (int j = 0; j <= right.Length; j += 1)
            {
                previous[j] = j;
            }

            for (int i = 1; i <= left.Length; i += 1)
            {
                current[0] = i;
                for (int j = 1; j <= right.Length; j += 1)
                {
                    int cost = char.ToLowerInvariant(left[i - 1]) == char.ToLowerInvariant(right[j - 1]) ? 0 : 1;
                    current[j] = System.Math.Min(
                        System.Math.Min(current[j - 1] + 1, previous[j] + 1),
                        previous[j - 1] + cost);
                }
                (previous, current) = (current, previous);
            }
            return previous[right.Length];
        }
    }
}
