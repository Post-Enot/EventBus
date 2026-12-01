#nullable enable

using System;
using System.Globalization;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Вид литерала языка фильтров — как одноимённые примитивы C#.</summary>
    public enum FilterLiteralKind
    {
        Bool,
        Int,
        UInt,
        Long,
        ULong,
        Float,
        Double,
        String,
        Char
    }

    /// <summary>
    /// Литерал выражения: число, строка, символ или <c>true</c>/<c>false</c>.
    /// Единственное, что язык позволяет писать, кроме имён функций.
    /// </summary>
    public readonly struct FilterLiteral : IEquatable<FilterLiteral>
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

        /// <summary>Логическое значение.</summary>
        /// <exception cref="InvalidOperationException">Литерал не логический.</exception>
        public bool AsBool()
        {
            if (_kind != FilterLiteralKind.Bool)
            {
                throw new InvalidOperationException($"Литерал {_kind} не является логическим.");
            }
            return _bool;
        }

        /// <summary>Целое значение.</summary>
        /// <exception cref="InvalidOperationException">Литерал не целочисленный.</exception>
        public int AsInt() => _kind switch
        {
            FilterLiteralKind.Int => (int)_integer,
            _ => throw new InvalidOperationException($"Литерал {_kind} не является int.")
        };

        /// <summary>Беззнаковое целое.</summary>
        /// <exception cref="InvalidOperationException">Литерал не целочисленный.</exception>
        public uint AsUInt() => _kind switch
        {
            FilterLiteralKind.UInt => (uint)_integer,
            _ => throw new InvalidOperationException($"Литерал {_kind} не является uint.")
        };

        /// <summary>Длинное целое.</summary>
        /// <exception cref="InvalidOperationException">Литерал не целочисленный.</exception>
        public long AsLong() => _kind switch
        {
            FilterLiteralKind.Long => _integer,
            _ => throw new InvalidOperationException($"Литерал {_kind} не является long.")
        };

        /// <summary>Беззнаковое длинное целое.</summary>
        /// <exception cref="InvalidOperationException">Литерал не целочисленный.</exception>
        public ulong AsULong() => _kind switch
        {
            FilterLiteralKind.ULong => unchecked((ulong)_integer),
            _ => throw new InvalidOperationException($"Литерал {_kind} не является ulong.")
        };

        /// <summary>Число с плавающей точкой.</summary>
        /// <exception cref="InvalidOperationException">Литерал не числовой.</exception>
        public float AsFloat() => _kind switch
        {
            FilterLiteralKind.Float => (float)_real,
            FilterLiteralKind.Double => (float)_real,
            _ => throw new InvalidOperationException($"Литерал {_kind} не является float.")
        };

        /// <summary>Число двойной точности.</summary>
        /// <exception cref="InvalidOperationException">Литерал не числовой.</exception>
        public double AsDouble() => _kind switch
        {
            FilterLiteralKind.Double => _real,
            FilterLiteralKind.Float => _real,
            _ => throw new InvalidOperationException($"Литерал {_kind} не является double.")
        };

        /// <summary>Строковое значение.</summary>
        /// <exception cref="InvalidOperationException">Литерал не строковый.</exception>
        public string AsString() => _kind switch
        {
            FilterLiteralKind.String => (string)_text!,
            _ => throw new InvalidOperationException($"Литерал {_kind} не является строкой.")
        };

        /// <summary>Символ.</summary>
        /// <exception cref="InvalidOperationException">Литерал не символьный.</exception>
        public char AsChar() => _kind switch
        {
            FilterLiteralKind.Char => (char)_integer,
            _ => throw new InvalidOperationException($"Литерал {_kind} не является char.")
        };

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

        /// <summary>
        /// Приводит литерал к типу параметра по правилам неявных расширяющих преобразований C#
        /// (сужений нет). Значение упаковывается один раз при связывании.
        /// </summary>
        /// <param name="parameterType">Тип параметра функции.</param>
        /// <param name="value">Упакованное значение нужного типа.</param>
        /// <returns><see langword="true"/>, если преобразование допустимо.</returns>
        public bool TryConvertTo(Type parameterType, out object? value)
        {
            switch (_kind)
            {
                case FilterLiteralKind.Bool:
                    if (parameterType == typeof(bool))
                    {
                        value = _bool;
                        return true;
                    }
                    break;
                case FilterLiteralKind.Int:
                    {
                        int number = (int)_integer;
                        if (parameterType == typeof(int))
                        {
                            value = number;
                            return true;
                        }
                        if (parameterType == typeof(long))
                        {
                            value = (long)number;
                            return true;
                        }
                        if (parameterType == typeof(float))
                        {
                            value = (float)number;
                            return true;
                        }
                        if (parameterType == typeof(double))
                        {
                            value = (double)number;
                            return true;
                        }
                        break;
                    }
                case FilterLiteralKind.UInt:
                    {
                        uint number = (uint)_integer;
                        if (parameterType == typeof(uint))
                        {
                            value = number;
                            return true;
                        }
                        if (parameterType == typeof(long))
                        {
                            value = (long)number;
                            return true;
                        }
                        if (parameterType == typeof(ulong))
                        {
                            value = (ulong)number;
                            return true;
                        }
                        if (parameterType == typeof(float))
                        {
                            value = (float)number;
                            return true;
                        }
                        if (parameterType == typeof(double))
                        {
                            value = (double)number;
                            return true;
                        }
                        break;
                    }
                case FilterLiteralKind.Long:
                    {
                        long number = _integer;
                        if (parameterType == typeof(long))
                        {
                            value = number;
                            return true;
                        }
                        if (parameterType == typeof(float))
                        {
                            value = (float)number;
                            return true;
                        }
                        if (parameterType == typeof(double))
                        {
                            value = (double)number;
                            return true;
                        }
                        break;
                    }
                case FilterLiteralKind.ULong:
                    {
                        ulong number = unchecked((ulong)_integer);
                        if (parameterType == typeof(ulong))
                        {
                            value = number;
                            return true;
                        }
                        if (parameterType == typeof(float))
                        {
                            value = (float)number;
                            return true;
                        }
                        if (parameterType == typeof(double))
                        {
                            value = (double)number;
                            return true;
                        }
                        break;
                    }
                case FilterLiteralKind.Float:
                    if (parameterType == typeof(float))
                    {
                        value = (float)_real;
                        return true;
                    }
                    if (parameterType == typeof(double))
                    {
                        value = _real;
                        return true;
                    }
                    break;
                case FilterLiteralKind.Double:
                    if (parameterType == typeof(double))
                    {
                        value = _real;
                        return true;
                    }
                    break;
                case FilterLiteralKind.String:
                    if (parameterType == typeof(string))
                    {
                        value = _text;
                        return true;
                    }
                    break;
                case FilterLiteralKind.Char:
                    {
                        char character = (char)_integer;
                        if (parameterType == typeof(char))
                        {
                            value = character;
                            return true;
                        }
                        if (parameterType == typeof(int))
                        {
                            value = (int)character;
                            return true;
                        }
                        if (parameterType == typeof(uint))
                        {
                            value = (uint)character;
                            return true;
                        }
                        if (parameterType == typeof(long))
                        {
                            value = (long)character;
                            return true;
                        }
                        if (parameterType == typeof(ulong))
                        {
                            value = (ulong)character;
                            return true;
                        }
                        if (parameterType == typeof(float))
                        {
                            value = (float)character;
                            return true;
                        }
                        if (parameterType == typeof(double))
                        {
                            value = (double)character;
                            return true;
                        }
                        break;
                    }
                default:
                    break;
            }

            value = null;
            return false;
        }

        /// <inheritdoc />
        public bool Equals(FilterLiteral other)
        {
            if (_kind != other._kind)
            {
                return false;
            }
            return _kind switch
            {
                FilterLiteralKind.Bool => _bool == other._bool,
                FilterLiteralKind.Float or FilterLiteralKind.Double => _real.Equals(other._real),
                FilterLiteralKind.String => string.Equals(_text, other._text, StringComparison.Ordinal),
                _ => _integer == other._integer
            };
        }

        /// <inheritdoc />
        public override bool Equals(object? obj) => (obj is FilterLiteral other) && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => _kind switch
        {
            FilterLiteralKind.Bool => _bool.GetHashCode(),
            FilterLiteralKind.Float or FilterLiteralKind.Double => _real.GetHashCode(),
            FilterLiteralKind.String => _text?.GetHashCode() ?? 0,
            _ => _integer.GetHashCode()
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
