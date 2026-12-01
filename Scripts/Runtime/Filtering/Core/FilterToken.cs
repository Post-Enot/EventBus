#nullable enable

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Вид лексемы языка фильтров.</summary>
    internal enum FilterTokenKind
    {
        End,
        Identifier,
        Number,
        String,
        True,
        False,
        LeftParen,
        RightParen,
        Comma,
        Not,
        And,
        Or,
        Equal,
        NotEqual,
        Less,
        LessOrEqual,
        Greater,
        GreaterOrEqual
    }

    /// <summary>Лексема выражения: вид, текст и место в исходной строке.</summary>
    internal readonly struct FilterToken
    {
        public FilterToken(
            FilterTokenKind kind,
            string text,
            int start,
            int length,
            double number = 0.0,
            bool isInteger = false)
        {
            Kind = kind;
            Text = text;
            Start = start;
            Length = length;
            Number = number;
            IsInteger = isInteger;
        }

        public FilterTokenKind Kind { get; }

        public string Text { get; }

        public int Start { get; }

        public int Length { get; }

        public double Number { get; }

        public bool IsInteger { get; }

        public static FilterToken Create(FilterTokenKind kind, string text, int start, int length)
            => new(kind, text, start, length);

        public static FilterToken CreateNumber(string text, int start, int length, double number, bool isInteger)
            => new(FilterTokenKind.Number, text, start, length, number, isInteger);

        public override string ToString() => $"{Kind} '{Text}' @{Start}";
    }
}
