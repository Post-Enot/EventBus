#nullable enable

using System.Collections.Generic;
using PostEnot.Toolkits.EventManagement.Filtering;

namespace PostEnot.Toolkits.EventManagement.Filtering.Editor
{
    /// <summary>Итог проверки выражения: диагностики и применимость к контексту.</summary>
    internal readonly struct FilterValidationResult
    {
        public FilterValidationResult(IReadOnlyList<FilterDiagnostic> diagnostics, bool isApplicable)
        {
            Diagnostics = diagnostics;
            IsApplicable = isApplicable;
        }

        public IReadOnlyList<FilterDiagnostic> Diagnostics { get; }
        /// <summary>Для привязанного контекста: выражение вообще применимо к нему.</summary>
        public bool IsApplicable { get; }

        public bool HasErrors
        {
            get
            {
                for (int i = 0; i < Diagnostics.Count; i += 1)
                {
                    if (Diagnostics[i].IsError)
                    {
                        return true;
                    }
                }
                return false;
            }
        }
    }
}
