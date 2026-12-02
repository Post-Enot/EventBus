#nullable enable

using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{

    /// <summary>Накопитель диагностик, общий для лексера, парсера и биндера.</summary>
    internal sealed class FilterDiagnostics
    {
        public IReadOnlyList<FilterDiagnostic> Items => _items;
        public bool HasErrors { get; private set; }
        public int Count => _items.Count;

        private readonly List<FilterDiagnostic> _items = new();

        public void Error(string code, string message, int start, int length)
        {
            HasErrors = true;
            FilterDiagnostic filterDiagnostic = new(FilterSeverity.Error, code, message, start, length);
            _items.Add(filterDiagnostic);
        }

        public void Warning(string code, string message, int start, int length)
        {
            FilterDiagnostic filterDiagnostic = new(FilterSeverity.Warning, code, message, start, length);
            _items.Add(filterDiagnostic);
        }
    }
}
