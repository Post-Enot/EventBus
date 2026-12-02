#nullable enable

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Аргумент вызова: литерал или вложенный вызов функции.</summary>
    internal readonly struct FilterArgumentAst
    {
        public FilterArgumentAst(FilterLiteral literal, int start, int length)
        {
            Literal = literal;
            Call = null;
            Start = start;
            Length = length;
        }

        public FilterArgumentAst(FilterCallAst call, int start, int length)
        {
            Literal = default;
            Call = call;
            Start = start;
            Length = length;
        }

        public FilterLiteral Literal { get; }
        public FilterCallAst? Call { get; }
        public bool IsCall => Call != null;
        public int Start { get; }
        public int Length { get; }

        public override string ToString() => IsCall ? Call!.ToString() : Literal.ToString();
    }
}
