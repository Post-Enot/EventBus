#nullable enable

namespace PostEnot.Toolkits.EventManagement
{
    /// <summary>
    /// Обратный вызов с контекстом события: тип события и его полезная нагрузка.
    /// Полезная нагрузка упакована: для структур это boxing один раз на событие.
    /// </summary>
    /// <param name="eventType">Тип события.</param>
    /// <param name="payload">Полезная нагрузка события (упакованная структура или объект).</param>
    public delegate void EventContextCallback(System.Type eventType, object? payload);
}
