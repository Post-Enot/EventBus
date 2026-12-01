#nullable enable

using System.Collections.Generic;
using System.Globalization;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Разбивает текст выражения на лексемы. Ошибки складывает в <see cref="FilterDiagnostics"/>,
    /// но всегда продвигается вперёд — зациклиться на плохом символе не может.
    /// </summary>
    internal sealed class FilterTokenizer
    {
        private const int MaxTokenCount = 512;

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
                FilterToken token = ReadToken();
                tokens.Add(token);
                if (_position <= before)
                {
                    // Страховка от зацикливания: любой токен обязан сдвинуть позицию.
                    _position = before + 1;
                }
                if (token.Kind == FilterTokenKind.End)
                {
                    return tokens;
                }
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

        private FilterToken ReadToken()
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
                case '!':
                    _position += 1;
                    if (Peek('='))
                    {
                        _position += 1;
                        return FilterToken.Create(FilterTokenKind.NotEqual, "!=", _position - 2, 2);
                    }
                    return FilterToken.Create(FilterTokenKind.Not, "!", _position - 1, 1);
                case '&':
                    return ReadBinaryOperator('&', FilterTokenKind.And, "&&");
                case '|':
                    return ReadBinaryOperator('|', FilterTokenKind.Or, "||");
                case '=':
                    _position += 1;
                    if (Peek('='))
                    {
                        _position += 1;
                        return FilterToken.Create(FilterTokenKind.Equal, "==", _position - 2, 2);
                    }
                    _diagnostics.Error(
                        FilterDiagnosticCodes.UnexpectedToken,
                        "Ожидалось '==' — сравнение пишется двумя знаками.",
                        _position - 1,
                        1);
                    return FilterToken.Create(FilterTokenKind.Equal, "=", _position - 1, 1);
                case '<':
                    _position += 1;
                    if (Peek('='))
                    {
                        _position += 1;
                        return FilterToken.Create(FilterTokenKind.LessOrEqual, "<=", _position - 2, 2);
                    }
                    return FilterToken.Create(FilterTokenKind.Less, "<", _position - 1, 1);
                case '>':
                    _position += 1;
                    if (Peek('='))
                    {
                        _position += 1;
                        return FilterToken.Create(FilterTokenKind.GreaterOrEqual, ">=", _position - 2, 2);
                    }
                    return FilterToken.Create(FilterTokenKind.Greater, ">", _position - 1, 1);
                case '\'':
                case '"':
                    return ReadString(c);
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

            _diagnostics.Error(
                FilterDiagnosticCodes.InvalidCharacter,
                $"Неожиданный символ '{c}'.",
                _position,
                1);
            _position += 1;
            return FilterToken.Create(FilterTokenKind.End, string.Empty, _position, 0);
        }

        private FilterToken ReadBinaryOperator(char expected, FilterTokenKind kind, string text)
        {
            int start = _position;
            _position += 1;
            if (!Peek(expected))
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.UnexpectedToken,
                    $"Ожидалось '{text}' — логические операторы пишутся двумя символами.",
                    start,
                    1);
                return FilterToken.Create(kind, text, start, 1);
            }
            _position += 1;
            return FilterToken.Create(kind, text, start, 2);
        }

        private FilterToken ReadString(char quote)
        {
            int start = _position;
            _position += 1;
            var builder = new System.Text.StringBuilder();
            while (_position < _source.Length)
            {
                char c = _source[_position];
                if (c == '\\')
                {
                    _position += 1;
                    if (_position >= _source.Length)
                    {
                        break;
                    }
                    char escaped = _source[_position];
                    builder.Append(escaped switch
                    {
                        'n' => '\n',
                        't' => '\t',
                        'r' => '\r',
                        '\\' => '\\',
                        '\'' => '\'',
                        '"' => '"',
                        _ => escaped
                    });
                    _position += 1;
                    continue;
                }
                if (c == quote)
                {
                    _position += 1;
                    string text = builder.ToString();
                    return FilterToken.Create(FilterTokenKind.String, text, start, _position - start);
                }
                builder.Append(c);
                _position += 1;
            }

            _diagnostics.Error(
                FilterDiagnosticCodes.UnterminatedString,
                "Строка не закрыта: не хватает закрывающей кавычки.",
                start,
                _position - start);
            _position = _source.Length;
            return FilterToken.Create(FilterTokenKind.End, string.Empty, _position, 0);
        }

        private FilterToken ReadNumber()
        {
            int start = _position;
            bool isInteger = true;
            while ((_position < _source.Length) && IsDigit(_source[_position]))
            {
                _position += 1;
            }
            if ((_position < _source.Length) && (_source[_position] == '.'))
            {
                isInteger = false;
                _position += 1;
                while ((_position < _source.Length) && IsDigit(_source[_position]))
                {
                    _position += 1;
                }
            }
            if ((_position < _source.Length) && ((_source[_position] == 'e') || (_source[_position] == 'E')))
            {
                isInteger = false;
                _position += 1;
                if ((_position < _source.Length) && ((_source[_position] == '+') || (_source[_position] == '-')))
                {
                    _position += 1;
                }
                while ((_position < _source.Length) && IsDigit(_source[_position]))
                {
                    _position += 1;
                }
            }

            string text = _source.Substring(start, _position - start);
            if (isInteger && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int intValue))
            {
                return FilterToken.CreateNumber(text, start, _position - start, intValue, true);
            }
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double doubleValue))
            {
                return FilterToken.CreateNumber(text, start, _position - start, doubleValue, false);
            }

            _diagnostics.Error(
                FilterDiagnosticCodes.InvalidNumber,
                $"Не удалось разобрать число '{text}'.",
                start,
                _position - start);
            return FilterToken.CreateNumber(text, start, _position - start, 0.0, true);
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
                return FilterToken.Create(FilterTokenKind.True, text, start, text.Length);
            }
            if (text == "false")
            {
                return FilterToken.Create(FilterTokenKind.False, text, start, text.Length);
            }
            return FilterToken.Create(FilterTokenKind.Identifier, text, start, text.Length);
        }

        private FilterToken Punctuation(FilterTokenKind kind)
        {
            int start = _position;
            _position += 1;
            return FilterToken.Create(kind, _source.Substring(start, 1), start, 1);
        }

        private bool Peek(char expected)
            => (_position < _source.Length) && (_source[_position] == expected);

        private static bool IsDigit(char c) => (c >= '0') && (c <= '9');

        private static bool IsIdentifierStart(char c)
            => char.IsLetter(c) || (c == '_');

        private static bool IsIdentifierPart(char c)
            => char.IsLetterOrDigit(c) || (c == '_');
    }
}
