#nullable enable

using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Вызов функции в разобранном выражении: имя и аргументы.</summary>
    internal sealed class FilterCallAst
    {
        public FilterCallAst(string name, int start, int length)
        {
            Name = name;
            Start = start;
            Length = length;
        }

        public string Name { get; }

        public int Start { get; }

        public int Length { get; }

        public List<FilterArgumentAst> Arguments { get; } = new();

        public override string ToString() => $"{Name}({Arguments.Count})";
    }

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
