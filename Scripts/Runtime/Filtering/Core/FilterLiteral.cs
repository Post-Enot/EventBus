#nullable enable

using System;
using System.Globalization;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Литерал выражения: число, строка, символ или <c>true</c>/<c>false</c>.
    /// Единственное, что язык позволяет писать, кроме имён функций.
    /// </summary>
    /// <remarks>
    /// Значение упаковывается один раз при связывании (<see cref="ToBoxedValue"/>) и попадает
    /// в константный thunk; само вычисление фильтра уже не упаковывает.
    /// </remarks>
    public readonly struct FilterLiteral
    {
        private readonly FilterLiteralKind _kind;
        private readonly long _integer;
        private readonly double _real;
        private readonly string? _text;
        private readonly bool _bool;

        private FilterLiteral(
            FilterLiteralKind kind,
            long integer,
            double real,
            string? text,
            bool boolValue)
        {
            _kind = kind;
            _integer = integer;
            _real = real;
            _text = text;
            _bool = boolValue;
        }

        /// <summary>Создаёт логический литерал.</summary>
        public static FilterLiteral FromBool(bool value) => new(FilterLiteralKind.Bool, 0, 0.0, null, value);

        /// <summary>Создаёт литерал <see cref="int"/>.</summary>
        public static FilterLiteral FromInt(int value) => new(FilterLiteralKind.Int, value, 0.0, null, false);

        /// <summary>Создаёт литерал <see cref="uint"/>.</summary>
        public static FilterLiteral FromUInt(uint value) => new(FilterLiteralKind.UInt, value, 0.0, null, false);

        /// <summary>Создаёт литерал <see cref="long"/>.</summary>
        public static FilterLiteral FromLong(long value) => new(FilterLiteralKind.Long, value, 0.0, null, false);

        /// <summary>Создаёт литерал <see cref="ulong"/>.</summary>
        public static FilterLiteral FromULong(ulong value)
            => new(FilterLiteralKind.ULong, unchecked((long)value), 0.0, null, false);

        /// <summary>Создаёт литерал <see cref="float"/>.</summary>
        public static FilterLiteral FromFloat(float value) => new(FilterLiteralKind.Float, 0, value, null, false);

        /// <summary>Создаёт литерал <see cref="double"/>.</summary>
        public static FilterLiteral FromDouble(double value) => new(FilterLiteralKind.Double, 0, value, null, false);

        /// <summary>Создаёт строковый литерал.</summary>
        public static FilterLiteral FromString(string value)
            => new(FilterLiteralKind.String, 0, 0.0, value ?? string.Empty, false);

        /// <summary>Создаёт литерал <see cref="char"/>.</summary>
        public static FilterLiteral FromChar(char value) => new(FilterLiteralKind.Char, value, 0.0, null, false);

        /// <summary>Вид литерала.</summary>
        public FilterLiteralKind Kind => _kind;

        /// <summary>Упакованное значение литерала — для построения константного thunk'а.</summary>
        public object ToBoxedValue() => _kind switch
        {
            FilterLiteralKind.Bool => _bool,
            FilterLiteralKind.Int => (int)_integer,
            FilterLiteralKind.UInt => (uint)_integer,
            FilterLiteralKind.Long => _integer,
            FilterLiteralKind.ULong => unchecked((ulong)_integer),
            FilterLiteralKind.Float => (float)_real,
            FilterLiteralKind.Double => _real,
            FilterLiteralKind.String => (string)_text!,
            FilterLiteralKind.Char => (char)_integer,
            _ => string.Empty
        };

        /// <inheritdoc />
        public override string ToString() => _kind switch
        {
            FilterLiteralKind.Bool => _bool ? "true" : "false",
            FilterLiteralKind.String => $"\"{_text}\"",
            FilterLiteralKind.Char => $"'{_integer}'",
            FilterLiteralKind.Float or FilterLiteralKind.Double => _real.ToString(CultureInfo.InvariantCulture),
            _ => _integer.ToString(CultureInfo.InvariantCulture)
        };
    }
}
