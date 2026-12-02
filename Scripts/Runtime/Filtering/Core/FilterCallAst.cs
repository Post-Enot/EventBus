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

        public List<FilterArgumentAst> Arguments { get; } = new();
        public string Name { get; }
        public int Start { get; }
        public int Length { get; }

        public override string ToString() => $"{Name}({Arguments.Count})";
    }
}
