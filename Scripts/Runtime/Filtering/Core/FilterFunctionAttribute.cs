#nullable enable

using System;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Помечает статический метод как функцию языка фильтров.
    /// Метод должен быть <see langword="public static"/>, первым параметром принимать
    /// <see cref="FilterContext"/> и возвращать <see cref="bool"/>.
    /// </summary>
    /// <remarks>
    /// Функция должна быть чистой: не менять состояние и не отправлять события —
    /// она вызывается внутри обработки события шины.
    /// </remarks>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    public sealed class FilterFunctionAttribute : Attribute
    {
        /// <summary>Создаёт атрибут; имя функции выводится из имени метода в snake_case.</summary>
        public FilterFunctionAttribute()
        {
        }

        /// <summary>Создаёт атрибут с явным именем функции.</summary>
        /// <param name="name">Имя, под которым функция вызывается в выражении.</param>
        public FilterFunctionAttribute(string name) => Name = name;

        /// <summary>Имя функции в языке. Если <see langword="null"/>, берётся snake_case от имени метода.</summary>
        public string? Name { get; }

        /// <summary>Описание для редакторного окна.</summary>
        public string? Description { get; set; }

        /// <summary>Категория для группировки в редакторном окне.</summary>
        public string? Category { get; set; }

        /// <summary>Дополнительные имена, под которыми функция тоже доступна.</summary>
        public string[]? Aliases { get; set; }
    }
}
