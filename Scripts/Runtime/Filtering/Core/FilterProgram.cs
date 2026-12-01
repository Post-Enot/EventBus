#nullable enable

using System;
using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Скомпилированное выражение фильтра. Экземпляр неизменяемый: вычисление не аллоцирует,
    /// кроме упаковки, которую делают сами функции.
    /// </summary>
    public sealed class FilterProgram
    {
        private readonly FilterNode? _root;
        private readonly ILogger? _logger;
        private readonly FilterDiagnostic[] _diagnostics;

        internal FilterProgram(
            string source,
            FilterNode? root,
            IReadOnlyList<FilterDiagnostic> diagnostics,
            bool requiresEvent,
            ILogger? logger)
        {
            Source = source ?? string.Empty;
            _root = root;
            _logger = logger;
            RequiresEvent = requiresEvent;

            _diagnostics = new FilterDiagnostic[diagnostics.Count];
            bool hasErrors = false;
            for (int i = 0; i < diagnostics.Count; i += 1)
            {
                _diagnostics[i] = diagnostics[i];
                hasErrors |= diagnostics[i].IsError;
            }
            HasErrors = hasErrors;
        }

        /// <summary>Исходный текст выражения.</summary>
        public string Source { get; }

        /// <summary>Диагностики компиляции (пустой список, если всё в порядке).</summary>
        public IReadOnlyList<FilterDiagnostic> Diagnostics => _diagnostics;

        /// <summary>В выражении есть ошибки.</summary>
        public bool HasErrors { get; }

        /// <summary>Программу можно вычислять.</summary>
        public bool IsValid => !HasErrors && (_root != null);

        /// <summary>В выражении используется контекст события: в режиме условий фильтр всегда даст ложь.</summary>
        public bool RequiresEvent { get; }

        /// <summary>Вычисляет фильтр. При ошибке внутри функции пишет исключение в лог и возвращает ложь.</summary>
        public bool Evaluate(FilterContext context)
        {
            FilterNode? root = _root;
            if (root == null)
            {
                return false;
            }

            try
            {
                return root.Evaluate(context).AsBool();
            }
            catch (Exception exception)
            {
                _logger?.LogException(exception);
                return false;
            }
        }

        /// <inheritdoc />
        public override string ToString() => IsValid ? Source : $"{Source} (невалидно)";
    }
}
