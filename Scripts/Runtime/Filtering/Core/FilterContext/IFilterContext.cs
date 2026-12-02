#nullable enable

using System;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Контекст вычисления фильтра. Интерфейс намеренно минимальный: конкретный контекст проекта
    /// хранит payload и состояние мира типизированно, поэтому боксинга нет.
    /// </summary>
    /// <remarks>
    /// Функции фильтра принимают контекст первым параметром: <c>in MyContext</c>.
    /// Если нужна универсальная функция для любого контекста — принимайте <see cref="IFilterContext"/>,
    /// но учтите, что структура при этом упаковывается.
    /// </remarks>
    public interface IFilterContext
    {
        /// <summary>Тип события или <see langword="null"/>, если контекст не связан с событием.</summary>
        public Type? EventType { get; }
    }
}
