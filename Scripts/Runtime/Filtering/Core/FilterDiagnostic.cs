#nullable enable

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Одна диагностика компиляции выражения: сообщение и место в исходном тексте.</summary>
    public readonly struct FilterDiagnostic
    {
        /// <summary>Создаёт диагностику.</summary>
        /// <param name="severity">Степень важности.</param>
        /// <param name="code">Стабильный код (см. <see cref="FilterDiagnosticCodes"/>).</param>
        /// <param name="message">Текст для человека.</param>
        /// <param name="start">Начало фрагмента в исходном тексте.</param>
        /// <param name="length">Длина фрагмента.</param>
        public FilterDiagnostic(FilterSeverity severity, string code, string message, int start, int length)
        {
            Severity = severity;
            Code = code;
            Message = message;
            Start = start;
            Length = length;
        }

        /// <summary>Степень важности.</summary>
        public FilterSeverity Severity { get; }
        /// <summary>Стабильный код диагностики.</summary>
        public string Code { get; }
        /// <summary>Текст для человека.</summary>
        public string Message { get; }
        /// <summary>Начало фрагмента в исходном тексте.</summary>
        public int Start { get; }
        /// <summary>Длина фрагмента.</summary>
        public int Length { get; }
        /// <summary>Это ошибка (а не предупреждение).</summary>
        public bool IsError => Severity == FilterSeverity.Error;

        /// <inheritdoc />
        public override string ToString() => $"[{Severity}] {Code}: {Message} ({Start}:{Length})";
    }
}
