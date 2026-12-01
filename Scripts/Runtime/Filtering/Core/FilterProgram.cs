#nullable enable

using System;
using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Скомпилированное выражение фильтра для конкретного типа контекста.
    /// Экземпляр неизменяемый; вычисление не аллоцирует, если контекст и функции типизированы.
    /// </summary>
    /// <typeparam name="TContext">Тип контекста, под который связаны функции.</typeparam>
    public sealed class FilterProgram<TContext>
        where TContext : IFilterContext
    {
        private readonly Func<TContext, bool>? _predicate;
        private readonly ILogger? _logger;
        private readonly FilterDiagnostic[] _diagnostics;

        internal FilterProgram(
            string source,
            Func<TContext, bool>? predicate,
            IReadOnlyList<FilterDiagnostic> diagnostics,
            bool isApplicable,
            ILogger? logger)
        {
            Source = source ?? string.Empty;
            _predicate = predicate;
            _logger = logger;
            IsApplicable = isApplicable;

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

        /// <summary>Диагностики компиляции.</summary>
        public IReadOnlyList<FilterDiagnostic> Diagnostics => _diagnostics;

        /// <summary>В выражении есть ошибки.</summary>
        public bool HasErrors { get; }

        /// <summary>Программу можно вычислять.</summary>
        public bool IsValid => !HasErrors && (_predicate != null);

        /// <summary>
        /// Для данного типа контекста не нашлось ни одной подходящей функции:
        /// это не ошибка выражения, а его неприменимость к этому событию.
        /// </summary>
        public bool IsApplicable { get; }

        /// <summary>Вычисляет фильтр. При ошибке внутри функции пишет исключение в лог и возвращает ложь.</summary>
        public bool Evaluate(in TContext context)
        {
            Func<TContext, bool>? predicate = _predicate;
            if (predicate == null)
            {
                return false;
            }
            try
            {
                return predicate(context);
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
