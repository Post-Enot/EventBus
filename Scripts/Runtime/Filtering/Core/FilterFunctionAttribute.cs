#nullable enable

using System;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Помечает статический метод как функцию языка фильтров.
    /// Метод должен быть <see langword="public static"/>; первым параметром он может принимать
    /// тип, реализующий <see cref="IFilterContext"/> (обычно <c>in MyContext</c>), и должен
    /// возвращать один из поддерживаемых типов: <see cref="bool"/>, числа, <see cref="string"/>, <see cref="char"/>.
    /// </summary>
    /// <remarks>
    /// Пометка <see cref="HasSideEffects"/> — декларация, а не проверка: компилятор не умеет
    /// отличать чистую функцию от нечистой. Она нужна читателю выражения и редактору:
    /// функция с побочным эффектом подсвечивается другим цветом и помечается в справке.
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

        /// <summary>
        /// Функция меняет состояние мира или отправляет события. Компилятор этого не проверяет:
        /// пометка влияет на подсветку и на справку в редакторе.
        /// </summary>
        /// <remarks>
        /// Порядок вычисления аргументов — слева направо, но <c>all</c>/<c>any</c>/<c>none</c>
        /// останавливаются на первом решающем аргументе. Не полагайтесь на то, что функция
        /// с побочным эффектом внутри них выполнится всегда.
        /// </remarks>
        public bool HasSideEffects { get; set; }
    }
}
