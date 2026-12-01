#nullable enable

using System;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Вид значения, с которым работает язык фильтров.</summary>
    public enum FilterValueKind
    {
        Null,
        Bool,
        Int,
        Float,
        String,
        Object
    }

    /// <summary>
    /// Значение выражения фильтра: литерал, результат сравнения или объект из контекста.
    /// Структура, чтобы вычисление не аллоцировало; строки и объекты хранятся по ссылке.
    /// </summary>
    public readonly struct FilterValue : IEquatable<FilterValue>
    {
        /// <summary>Пустое значение.</summary>
        public static readonly FilterValue Null = new(FilterValueKind.Null, false, 0.0, null);
        /// <summary>Истина.</summary>
        public static readonly FilterValue True = new(FilterValueKind.Bool, true, 0.0, null);
        /// <summary>Ложь.</summary>
        public static readonly FilterValue False = new(FilterValueKind.Bool, false, 0.0, null);

        private readonly FilterValueKind _kind;
        private readonly bool _bool;
        private readonly double _number;
        private readonly object? _object;

        private FilterValue(FilterValueKind kind, bool boolValue, double number, object? objectValue)
        {
            _kind = kind;
            _bool = boolValue;
            _number = number;
            _object = objectValue;
        }

        /// <summary>Создаёт логическое значение.</summary>
        public static FilterValue FromBool(bool value) => value ? True : False;

        /// <summary>Создаёт целочисленное значение.</summary>
        public static FilterValue FromInt(int value) => new(FilterValueKind.Int, false, value, null);

        /// <summary>Создаёт значение с плавающей точкой.</summary>
        public static FilterValue FromFloat(float value) => new(FilterValueKind.Float, false, value, null);

        /// <summary>Создаёт строковое значение.</summary>
        public static FilterValue FromString(string value)
            => new(FilterValueKind.String, false, 0.0, value ?? string.Empty);

        /// <summary>Создаёт значение-объект; <see langword="null"/> превращается в <see cref="Null"/>.</summary>
        public static FilterValue FromObject(object? value)
            => value == null ? Null : new(FilterValueKind.Object, false, 0.0, value);

        /// <summary>Вид значения.</summary>
        public FilterValueKind Kind => _kind;
        /// <summary>Значение пустое.</summary>
        public bool IsNull => _kind == FilterValueKind.Null;
        /// <summary>Значение логическое.</summary>
        public bool IsBool => _kind == FilterValueKind.Bool;
        /// <summary>Значение числовое (целое или с плавающей точкой).</summary>
        public bool IsNumber => (_kind == FilterValueKind.Int) || (_kind == FilterValueKind.Float);
        /// <summary>Значение строковое.</summary>
        public bool IsString => _kind == FilterValueKind.String;

        /// <summary>Логическое значение.</summary>
        /// <exception cref="InvalidOperationException">Значение не логическое.</exception>
        public bool AsBool()
        {
            if (_kind != FilterValueKind.Bool)
            {
                throw new InvalidOperationException($"Ожидалось значение Bool, получено {_kind}.");
            }
            return _bool;
        }

        /// <summary>Целое значение; дробное усекается.</summary>
        /// <exception cref="InvalidOperationException">Значение не числовое.</exception>
        public int AsInt()
        {
            if (!IsNumber)
            {
                throw new InvalidOperationException($"Ожидалось число, получено {_kind}.");
            }
            return (int)_number;
        }

        /// <summary>Число с плавающей точкой.</summary>
        /// <exception cref="InvalidOperationException">Значение не числовое.</exception>
        public float AsFloat()
        {
            if (!IsNumber)
            {
                throw new InvalidOperationException($"Ожидалось число, получено {_kind}.");
            }
            return (float)_number;
        }

        /// <summary>Строковое значение.</summary>
        /// <exception cref="InvalidOperationException">Значение не строковое.</exception>
        public string AsString()
        {
            if (_kind != FilterValueKind.String)
            {
                throw new InvalidOperationException($"Ожидалась строка, получено {_kind}.");
            }
            return (string)_object!;
        }

        /// <summary>Объект значения или <see langword="null"/>.</summary>
        public object? AsObject() => _object;

        /// <summary>Приводит целое к дробному; остальные пары видов несовместимы.</summary>
        public bool TryConvertTo(FilterValueKind target, out FilterValue value)
        {
            if (_kind == target)
            {
                value = this;
                return true;
            }
            if ((_kind == FilterValueKind.Int) && (target == FilterValueKind.Float))
            {
                value = FromFloat((float)_number);
                return true;
            }
            value = Null;
            return false;
        }

        /// <summary>Проверяет, подходит ли значение под тип параметра функции.</summary>
        public bool IsAssignableTo(Type parameterType)
        {
            if (parameterType == typeof(bool))
            {
                return IsBool;
            }
            if (parameterType == typeof(string))
            {
                return IsString;
            }
            if ((parameterType == typeof(int)) || (parameterType == typeof(long)))
            {
                return _kind == FilterValueKind.Int;
            }
            if ((parameterType == typeof(float)) || (parameterType == typeof(double)))
            {
                return IsNumber;
            }
            if (parameterType.IsEnum)
            {
                return IsString || (_kind == FilterValueKind.Int);
            }
            if (!parameterType.IsValueType)
            {
                return _kind == FilterValueKind.Object || IsNull || IsString;
            }
            return false;
        }

        /// <inheritdoc />
        public bool Equals(FilterValue other)
        {
            if (_kind != other._kind)
            {
                return false;
            }
            return _kind switch
            {
                FilterValueKind.Null => true,
                FilterValueKind.Bool => _bool == other._bool,
                FilterValueKind.Int => (int)_number == (int)other._number,
                FilterValueKind.Float => _number.Equals(other._number),
                FilterValueKind.String or FilterValueKind.Object => object.Equals(_object, other._object),
                _ => false
            };
        }

        /// <inheritdoc />
        public override bool Equals(object? obj) => (obj is FilterValue other) && Equals(other);

        /// <inheritdoc />
        public override int GetHashCode() => _kind switch
        {
            FilterValueKind.Null => 0,
            FilterValueKind.Bool => _bool ? 1 : 2,
            FilterValueKind.Int => (int)_number,
            FilterValueKind.Float => _number.GetHashCode(),
            _ => _object?.GetHashCode() ?? 0
        };

        /// <inheritdoc />
        public override string ToString() => _kind switch
        {
            FilterValueKind.Null => "null",
            FilterValueKind.Bool => _bool ? "true" : "false",
            FilterValueKind.Int => ((int)_number).ToString(),
            FilterValueKind.Float => ((float)_number).ToString(),
            FilterValueKind.String => $"'{_object}'",
            _ => _object?.ToString() ?? "null"
        };
    }
}
