#nullable enable

using System;
using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>Что подставлять и какие есть варианты.</summary>
    public readonly struct FilterCompletionResult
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
}
