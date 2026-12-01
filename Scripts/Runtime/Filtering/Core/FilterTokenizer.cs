#nullable enable

using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Разбивает текст выражения на лексемы. Понимает литералы C#: целые (включая hex/bin и разделители `_`),
    /// дробные с суффиксами, строки с экранированием, символы и отрицательные числа.
    /// Всегда продвигается вперёд — зациклиться на плохом символе не может.
    /// </summary>
    internal sealed class FilterTokenizer
    {
        private const int MaxTokenCount = 2048;
        private const ulong MaxNegativeMagnitude = 9223372036854775808UL;

        private readonly string _source;
        private readonly FilterDiagnostics _diagnostics;
        private int _position;

        private FilterTokenizer(string source, FilterDiagnostics diagnostics)
        {
            _source = source;
            _diagnostics = diagnostics;
        }

        public static List<FilterToken> Tokenize(string source, FilterDiagnostics diagnostics)
            => new FilterTokenizer(source, diagnostics).Run();

        private List<FilterToken> Run()
        {
            var tokens = new List<FilterToken>();
            while (true)
            {
                SkipWhiteSpace();
                if (_position >= _source.Length)
                {
                    tokens.Add(FilterToken.Create(FilterTokenKind.End, string.Empty, _source.Length, 0));
                    return tokens;
                }
                if (tokens.Count >= MaxTokenCount)
                {
                    _diagnostics.Error(
                        FilterDiagnosticCodes.TooComplex,
                        $"Выражение слишком длинное: больше {MaxTokenCount} лексем.",
                        _position,
                        1);
                    tokens.Add(FilterToken.Create(FilterTokenKind.End, string.Empty, _position, 0));
                    return tokens;
                }

                int before = _position;
                FilterToken? token = ReadToken();
                if (_position <= before)
                {
                    _position = before + 1;
                }
                if (token == null)
                {
                    continue;
                }
                tokens.Add(token.Value);
            }
        }

        private void SkipWhiteSpace()
        {
            while (_position < _source.Length)
            {
                char c = _source[_position];
                if ((c == ' ') || (c == '\t') || (c == '\r') || (c == '\n'))
                {
                    _position += 1;
                    continue;
                }
                break;
            }
        }

        private FilterToken? ReadToken()
        {
            char c = _source[_position];
            switch (c)
            {
                case '(':
                    return Punctuation(FilterTokenKind.LeftParen);
                case ')':
                    return Punctuation(FilterTokenKind.RightParen);
                case ',':
                    return Punctuation(FilterTokenKind.Comma);
                case '"':
                    return ReadString(verbatim: false);
                case '\'':
                    return ReadChar();
                case '@':
                    if (PeekChar(1) == '"')
                    {
                        _position += 1;
                        return ReadString(verbatim: true);
                    }
                    return ReportInvalidCharacter(c);
                case '-':
                    if (IsDigit(PeekChar(1)))
                    {
                        return ReadNumber();
                    }
                    return ReportInvalidCharacter(c);
                default:
                    break;
            }

            if (IsDigit(c))
            {
                return ReadNumber();
            }
            if (IsIdentifierStart(c))
            {
                return ReadIdentifier();
            }
            return ReportInvalidCharacter(c);
        }

        private FilterToken? ReportInvalidCharacter(char c)
        {
            _diagnostics.Error(
                FilterDiagnosticCodes.InvalidCharacter,
                $"Неожиданный символ '{c}'.",
                _position,
                1);
            _position += 1;
            return null;
        }

        private FilterToken Punctuation(FilterTokenKind kind)
        {
            int start = _position;
            _position += 1;
            return FilterToken.Create(kind, _source.Substring(start, 1), start, 1);
        }

        private FilterToken ReadIdentifier()
        {
            int start = _position;
            while ((_position < _source.Length) && IsIdentifierPart(_source[_position]))
            {
                _position += 1;
            }
            string text = _source.Substring(start, _position - start);
            if (text == "true")
            {
                return FilterToken.CreateLiteral(text, start, text.Length, FilterLiteral.FromBool(true));
            }
            if (text == "false")
            {
                return FilterToken.CreateLiteral(text, start, text.Length, FilterLiteral.FromBool(false));
            }
            return FilterToken.Create(FilterTokenKind.Identifier, text, start, text.Length);
        }

        private FilterToken? ReadNumber()
        {
            int start = _position;
            bool negative = false;
            if (PeekChar(0) == '-')
            {
                negative = true;
                _position += 1;
            }

            bool isHex = false;
            bool isBinary = false;
            if ((PeekChar(0) == '0') && ((PeekChar(1) == 'x') || (PeekChar(1) == 'X')))
            {
                isHex = true;
                _position += 2;
            }
            else if ((PeekChar(0) == '0') && ((PeekChar(1) == 'b') || (PeekChar(1) == 'B')))
            {
                isBinary = true;
                _position += 2;
            }

            var digits = new StringBuilder();
            bool hasDigits = false;
            while (_position < _source.Length)
            {
                char c = _source[_position];
                if (c == '_')
                {
                    _position += 1;
                    continue;
                }
                bool isDigit = isHex ? IsHexDigit(c) : isBinary ? ((c == '0') || (c == '1')) : IsDigit(c);
                if (!isDigit)
                {
                    break;
                }
                digits.Append(c);
                hasDigits = true;
                _position += 1;
            }

            bool hasFraction = false;
            bool hasExponent = false;
            if (!isHex && !isBinary)
            {
                if (PeekChar(0) == '.')
                {
                    hasFraction = true;
                    _position += 1;
                    while (_position < _source.Length)
                    {
                        char c = _source[_position];
                        if (c == '_')
                        {
                            _position += 1;
                            continue;
                        }
                        if (!IsDigit(c))
                        {
                            break;
                        }
                        digits.Append(c);
                        _position += 1;
                    }
                }
                if ((PeekChar(0) == 'e') || (PeekChar(0) == 'E'))
                {
                    hasExponent = true;
                    digits.Append('e');
                    _position += 1;
                    if ((PeekChar(0) == '+') || (PeekChar(0) == '-'))
                    {
                        digits.Append(_source[_position]);
                        _position += 1;
                    }
                    while (_position < _source.Length)
                    {
                        char c = _source[_position];
                        if (c == '_')
                        {
                            _position += 1;
                            continue;
                        }
                        if (!IsDigit(c))
                        {
                            break;
                        }
                        digits.Append(c);
                        _position += 1;
                    }
                }
            }

            int suffixStart = _position;
            while ((_position < _source.Length) && char.IsLetter(_source[_position]))
            {
                _position += 1;
            }
            string suffix = _source.Substring(suffixStart, _position - suffixStart).ToLowerInvariant();
            string text = _source.Substring(start, _position - start);

            if (!hasDigits)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.InvalidNumber,
                    $"Не удалось разобрать число '{text}'.",
                    start,
                    text.Length);
                return null;
            }

            return (hasFraction || hasExponent)
                ? ReadReal(text, digits.ToString(), negative, suffix, start)
                : ReadInteger(text, digits.ToString(), isHex, isBinary, negative, suffix, start);
        }

        private FilterToken? ReadReal(
            string text,
            string digits,
            bool negative,
            string suffix,
            int start)
        {
            if (!double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out double value))
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.InvalidNumber,
                    $"Не удалось разобрать число '{text}'.",
                    start,
                    text.Length);
                return null;
            }
            if (negative)
            {
                value = -value;
            }

            if (suffix == "f")
            {
                var single = (float)value;
                if (float.IsInfinity(single))
                {
                    return ReportRange(text, start);
                }
                return Literal(text, start, FilterLiteral.FromFloat(single));
            }
            if ((suffix == string.Empty) || (suffix == "d"))
            {
                return Literal(text, start, FilterLiteral.FromDouble(value));
            }

            _diagnostics.Error(
                FilterDiagnosticCodes.LiteralSuffix,
                $"Суффикс '{suffix}' не подходит дробному литералу '{text}'.",
                start,
                text.Length);
            return null;
        }

        private FilterToken? ReadInteger(
            string text,
            string digits,
            bool isHex,
            bool isBinary,
            bool negative,
            string suffix,
            int start)
        {
            if ((suffix == "f") || (suffix == "d"))
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.LiteralSuffix,
                    $"Суффикс '{suffix}' требует дробной части: '{text}'.",
                    start,
                    text.Length);
                return null;
            }

            ulong magnitude;
            if (isHex)
            {
                if (!ulong.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out magnitude))
                {
                    return ReportRange(text, start);
                }
            }
            else if (isBinary)
            {
                magnitude = 0;
                for (int i = 0; i < digits.Length; i += 1)
                {
                    if (magnitude > (ulong.MaxValue >> 1))
                    {
                        return ReportRange(text, start);
                    }
                    magnitude = (magnitude << 1) | (ulong)(digits[i] - '0');
                }
            }
            else if (!ulong.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out magnitude))
            {
                return ReportRange(text, start);
            }

            if (negative)
            {
                if (magnitude > MaxNegativeMagnitude)
                {
                    return ReportRange(text, start);
                }
                if ((suffix == "u") || (suffix == "ul") || (suffix == "lu"))
                {
                    _diagnostics.Error(
                        FilterDiagnosticCodes.LiteralSuffix,
                        $"Литерал '{text}' не может быть беззнаковым: у числа есть знак минус.",
                        start,
                        text.Length);
                    return null;
                }

                long signedValue = magnitude == MaxNegativeMagnitude ? long.MinValue : -(long)magnitude;
                if ((suffix == "l") || (signedValue < int.MinValue))
                {
                    return Literal(text, start, FilterLiteral.FromLong(signedValue));
                }
                return Literal(text, start, FilterLiteral.FromInt((int)signedValue));
            }

            switch (suffix)
            {
                case "u":
                    return magnitude <= uint.MaxValue
                        ? Literal(text, start, FilterLiteral.FromUInt((uint)magnitude))
                        : Literal(text, start, FilterLiteral.FromULong(magnitude));
                case "l":
                    if (magnitude > long.MaxValue)
                    {
                        return ReportRange(text, start);
                    }
                    return Literal(text, start, FilterLiteral.FromLong((long)magnitude));
                case "ul":
                case "lu":
                    return Literal(text, start, FilterLiteral.FromULong(magnitude));
                case "":
                    if (magnitude <= int.MaxValue)
                    {
                        return Literal(text, start, FilterLiteral.FromInt((int)magnitude));
                    }
                    if (magnitude <= uint.MaxValue)
                    {
                        return Literal(text, start, FilterLiteral.FromUInt((uint)magnitude));
                    }
                    if (magnitude <= long.MaxValue)
                    {
                        return Literal(text, start, FilterLiteral.FromLong((long)magnitude));
                    }
                    return Literal(text, start, FilterLiteral.FromULong(magnitude));
                default:
                    _diagnostics.Error(
                        FilterDiagnosticCodes.LiteralSuffix,
                        $"Неизвестный суффикс '{suffix}' у литерала '{text}'.",
                        start,
                        text.Length);
                    return null;
            }
        }

        private FilterToken? ReportRange(string text, int start)
        {
            _diagnostics.Error(
                FilterDiagnosticCodes.LiteralRange,
                $"Литерал '{text}' выходит за пределы своего типа.",
                start,
                text.Length);
            return null;
        }

        private FilterToken Literal(string text, int start, FilterLiteral literal)
            => FilterToken.CreateLiteral(text, start, text.Length, literal);

        private FilterToken? ReadString(bool verbatim)
        {
            int start = _position;
            _position += 1;
            var builder = new StringBuilder();
            while (_position < _source.Length)
            {
                char c = _source[_position];
                if (c == '"')
                {
                    if (verbatim && (PeekChar(1) == '"'))
                    {
                        builder.Append('"');
                        _position += 2;
                        continue;
                    }
                    _position += 1;
                    return Literal(_source.Substring(start, _position - start), start, FilterLiteral.FromString(builder.ToString()));
                }
                if (!verbatim && (c == '\\'))
                {
                    _position += 1;
                    if (_position >= _source.Length)
                    {
                        break;
                    }
                    char escaped = _source[_position];
                    _position += 1;
                    if (escaped == 'u')
                    {
                        if (!TryReadHexQuad(builder))
                        {
                            return ReportBadEscape(start);
                        }
                        continue;
                    }
                    builder.Append(Unescape(escaped));
                    continue;
                }
                builder.Append(c);
                _position += 1;
            }

            _diagnostics.Error(
                FilterDiagnosticCodes.UnterminatedString,
                "Строка не закрыта: не хватает закрывающей кавычки.",
                start,
                _position - start);
            return null;
        }

        private FilterToken? ReadChar()
        {
            int start = _position;
            _position += 1;
            if (_position >= _source.Length)
            {
                return ReportUnterminatedChar(start);
            }

            char value;
            if (_source[_position] == '\\')
            {
                _position += 1;
                if (_position >= _source.Length)
                {
                    return ReportUnterminatedChar(start);
                }
                char escaped = _source[_position];
                _position += 1;
                if (escaped == 'u')
                {
                    var builder = new StringBuilder();
                    if (!TryReadHexQuad(builder))
                    {
                        return ReportBadEscape(start);
                    }
                    value = builder[0];
                }
                else
                {
                    value = Unescape(escaped);
                }
            }
            else
            {
                value = _source[_position];
                _position += 1;
            }

            if ((_position >= _source.Length) || (_source[_position] != '\''))
            {
                return ReportUnterminatedChar(start);
            }
            _position += 1;
            return Literal(_source.Substring(start, _position - start), start, FilterLiteral.FromChar(value));
        }

        private FilterToken? ReportUnterminatedChar(int start)
        {
            _diagnostics.Error(
                FilterDiagnosticCodes.UnterminatedCharacter,
                "Символьный литерал не закрыт или содержит больше одного символа.",
                start,
                _position - start);
            return null;
        }

        private FilterToken? ReportBadEscape(int start)
        {
            _diagnostics.Error(
                FilterDiagnosticCodes.InvalidEscape,
                "Некорректная escape-последовательность.",
                start,
                _position - start);
            return null;
        }

        private bool TryReadHexQuad(StringBuilder builder)
        {
            if (_position + 4 > _source.Length)
            {
                return false;
            }
            int code = 0;
            for (int i = 0; i < 4; i += 1)
            {
                char c = _source[_position + i];
                if (!IsHexDigit(c))
                {
                    return false;
                }
                code = (code << 4) | HexValue(c);
            }
            _position += 4;
            builder.Append((char)code);
            return true;
        }

        private static char Unescape(char escaped) => escaped switch
        {
            'n' => '\n',
            't' => '\t',
            'r' => '\r',
            '0' => '\0',
            'a' => '\a',
            'b' => '\b',
            'f' => '\f',
            'v' => '\v',
            '\\' => '\\',
            '\'' => '\'',
            '"' => '"',
            _ => escaped
        };

        private char PeekChar(int offset)
        {
            int index = _position + offset;
            return (index >= 0) && (index < _source.Length) ? _source[index] : '\0';
        }

        private static bool IsDigit(char c) => (c >= '0') && (c <= '9');

        private static bool IsHexDigit(char c)
            => IsDigit(c) || ((c >= 'a') && (c <= 'f')) || ((c >= 'A') && (c <= 'F'));

        private static int HexValue(char c)
        {
            if (IsDigit(c))
            {
                return c - '0';
            }
            return char.ToLowerInvariant(c) - 'a' + 10;
        }

        private static bool IsIdentifierStart(char c) => char.IsLetter(c) || (c == '_');

        private static bool IsIdentifierPart(char c) => char.IsLetterOrDigit(c) || (c == '_');
    }
}
