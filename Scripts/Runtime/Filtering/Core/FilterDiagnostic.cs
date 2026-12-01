#nullable enable

using System;
using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Степень важности диагностики.</summary>
    public enum FilterSeverity
    {
        Error,
        Warning
    }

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

    /// <summary>Стабильные коды диагностик.</summary>
    public static class FilterDiagnosticCodes
    {
        public const string EmptyExpression = "EMPTY_EXPRESSION";
        public const string RootNotCall = "ROOT_NOT_CALL";
        public const string InvalidCharacter = "INVALID_CHARACTER";
        public const string UnterminatedString = "UNTERMINATED_STRING";
        public const string UnterminatedCharacter = "UNTERMINATED_CHARACTER";
        public const string InvalidEscape = "INVALID_ESCAPE";
        public const string InvalidNumber = "INVALID_NUMBER";
        public const string LiteralRange = "LITERAL_RANGE";
        public const string LiteralSuffix = "LITERAL_SUFFIX";
        public const string UnexpectedToken = "UNEXPECTED_TOKEN";
        public const string UnexpectedEnd = "UNEXPECTED_END";
        public const string ExpectedToken = "EXPECTED_TOKEN";
        public const string ExpectedOperand = "EXPECTED_OPERAND";
        public const string UnknownFunction = "UNKNOWN_FUNCTION";
        public const string AmbiguousFunction = "AMBIGUOUS_FUNCTION";
        public const string ArityMismatch = "ARITY_MISMATCH";
        public const string ArgumentType = "ARGUMENT_TYPE";
        public const string ExpectedBool = "EXPECTED_BOOL";
        public const string InvalidFunctionSignature = "INVALID_FUNCTION_SIGNATURE";
        public const string TooComplex = "TOO_COMPLEX";
        public const string DuplicateFunction = "DUPLICATE_FUNCTION";
        public const string FunctionThrew = "FUNCTION_THREW";
        public const string NotApplicable = "NOT_APPLICABLE";
    }

    /// <summary>Накопитель диагностик, общий для лексера, парсера и биндера.</summary>
    internal sealed class FilterDiagnostics
    {
        private readonly List<FilterDiagnostic> _items = new();

        public IReadOnlyList<FilterDiagnostic> Items => _items;

        public bool HasErrors { get; private set; }

        public int Count => _items.Count;

        public void Error(string code, string message, int start, int length)
        {
            HasErrors = true;
            _items.Add(new FilterDiagnostic(FilterSeverity.Error, code, message, start, length));
        }

        public void Warning(string code, string message, int start, int length)
            => _items.Add(new FilterDiagnostic(FilterSeverity.Warning, code, message, start, length));
    }
}
