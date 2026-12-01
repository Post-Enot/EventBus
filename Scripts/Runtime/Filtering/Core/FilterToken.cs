#nullable enable

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Вид лексемы языка фильтров.</summary>
    internal enum FilterTokenKind
    {
        End,
        Identifier,
        Literal,
        LeftParen,
        RightParen,
        Comma
    }

    /// <summary>Лексема выражения: вид, текст, место в строке и разобранный литерал.</summary>
    internal readonly struct FilterToken
    {
        public FilterToken(
            FilterTokenKind kind,
            string text,
            int start,
            int length,
            FilterLiteral literal = default)
        {
            Kind = kind;
            Text = text;
            Start = start;
            Length = length;
            Literal = literal;
        }

        public FilterTokenKind Kind { get; }

        public string Text { get; }

        public int Start { get; }

        public int Length { get; }

        public FilterLiteral Literal { get; }

        public static FilterToken Create(FilterTokenKind kind, string text, int start, int length)
            => new(kind, text, start, length);

        public static FilterToken CreateLiteral(string text, int start, int length, FilterLiteral literal)
            => new(FilterTokenKind.Literal, text, start, length, literal);

        public override string ToString() => $"{Kind} '{Text}' @{Start}";
    }
}
