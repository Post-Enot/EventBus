#nullable enable

namespace PostEnot.Toolkits.EventManagement.Filtering
{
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
}
