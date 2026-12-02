namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Класс фрагмента выражения для подсветки.</summary>
    public enum FilterHighlightClass
    {
        /// <summary>Пробелы и прочий текст между токенами.</summary>
        Plain,
        /// <summary>Функция проекта.</summary>
        Function,
        /// <summary>Функция проекта с побочным эффектом: <c>[FilterFunction(HasSideEffects = true)]</c>.</summary>
        SideEffectFunction,
        /// <summary>Встроенная функция: all, any, none, not, if.</summary>
        Builtin,
        /// <summary>Литерал: число, строка, символ, true/false.</summary>
        Literal,
        /// <summary>Скобки и запятые.</summary>
        Punctuation,
        /// <summary>Имя, которого нет среди функций.</summary>
        Unknown
    }
}
