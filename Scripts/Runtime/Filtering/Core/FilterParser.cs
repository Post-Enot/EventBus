#nullable enable

using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Рекурсивный спуск с приоритетами: <c>||</c> → <c>&amp;&amp;</c> → <c>== !=</c> → <c>&lt; &lt;= &gt; &gt;=</c> → <c>!</c> → атом.
    /// Синтаксические ошибки складывает в диагностику и возвращает <see langword="null"/>.
    /// </summary>
    internal sealed class FilterParser
    {
        public const int MaxNodes = 256;
        public const int MaxDepth = 16;
        public const int MaxArguments = 16;

        private readonly IReadOnlyList<FilterToken> _tokens;
        private readonly FilterDiagnostics _diagnostics;
        private int _index;
        private int _nodeCount;
        private int _depth;
        private bool _limitReported;

        private FilterParser(IReadOnlyList<FilterToken> tokens, FilterDiagnostics diagnostics)
        {
            _tokens = tokens;
            _diagnostics = diagnostics;
        }

        public static FilterNode? Parse(IReadOnlyList<FilterToken> tokens, FilterDiagnostics diagnostics)
        {
            var parser = new FilterParser(tokens, diagnostics);
            FilterNode? root = parser.ParseExpression();
            if ((root == null) || diagnostics.HasErrors)
            {
                return null;
            }
            parser.ExpectEnd();
            return diagnostics.HasErrors ? null : root;
        }

        private FilterToken Current => _tokens[_index < _tokens.Count ? _index : _tokens.Count - 1];

        private FilterNode? ParseExpression() => ParseOr();

        private FilterNode? ParseOr()
        {
            FilterNode? left = ParseAnd();
            if (left == null)
            {
                return null;
            }
            while (Current.Kind == FilterTokenKind.Or)
            {
                _index += 1;
                FilterNode? right = ParseAnd();
                if (right == null)
                {
                    return null;
                }
                left = MakeBinary(FilterBinaryOperator.Or, left, right);
                if (left == null)
                {
                    return null;
                }
            }
            return left;
        }

        private FilterNode? ParseAnd()
        {
            FilterNode? left = ParseEquality();
            if (left == null)
            {
                return null;
            }
            while (Current.Kind == FilterTokenKind.And)
            {
                _index += 1;
                FilterNode? right = ParseEquality();
                if (right == null)
                {
                    return null;
                }
                left = MakeBinary(FilterBinaryOperator.And, left, right);
                if (left == null)
                {
                    return null;
                }
            }
            return left;
        }

        private FilterNode? ParseEquality()
        {
            FilterNode? left = ParseRelational();
            if (left == null)
            {
                return null;
            }
            while ((Current.Kind == FilterTokenKind.Equal) || (Current.Kind == FilterTokenKind.NotEqual))
            {
                FilterBinaryOperator @operator = Current.Kind == FilterTokenKind.Equal
                    ? FilterBinaryOperator.Equal
                    : FilterBinaryOperator.NotEqual;
                _index += 1;
                FilterNode? right = ParseRelational();
                if (right == null)
                {
                    return null;
                }
                left = MakeBinary(@operator, left, right);
                if (left == null)
                {
                    return null;
                }
            }
            return left;
        }

        private FilterNode? ParseRelational()
        {
            FilterNode? left = ParseUnary();
            if (left == null)
            {
                return null;
            }
            while (true)
            {
                FilterBinaryOperator @operator;
                switch (Current.Kind)
                {
                    case FilterTokenKind.Less:
                        @operator = FilterBinaryOperator.Less;
                        break;
                    case FilterTokenKind.LessOrEqual:
                        @operator = FilterBinaryOperator.LessOrEqual;
                        break;
                    case FilterTokenKind.Greater:
                        @operator = FilterBinaryOperator.Greater;
                        break;
                    case FilterTokenKind.GreaterOrEqual:
                        @operator = FilterBinaryOperator.GreaterOrEqual;
                        break;
                    default:
                        return left;
                }
                _index += 1;
                FilterNode? right = ParseUnary();
                if (right == null)
                {
                    return null;
                }
                left = MakeBinary(@operator, left, right);
                if (left == null)
                {
                    return null;
                }
            }
        }

        private FilterNode? ParseUnary()
        {
            if (Current.Kind == FilterTokenKind.Not)
            {
                _index += 1;
                FilterNode? operand = ParseUnary();
                if (operand == null)
                {
                    return null;
                }
                return CountNode(new FilterNotNode(operand));
            }
            return ParsePrimary();
        }

        private FilterNode? ParsePrimary()
        {
            FilterToken token = Current;
            switch (token.Kind)
            {
                case FilterTokenKind.Number:
                    _index += 1;
                    return token.IsInteger
                        ? CountNode(new FilterLiteralNode(FilterValue.FromInt((int)token.Number)))
                        : CountNode(new FilterLiteralNode(FilterValue.FromFloat((float)token.Number)));
                case FilterTokenKind.String:
                    _index += 1;
                    return CountNode(new FilterLiteralNode(FilterValue.FromString(token.Text)));
                case FilterTokenKind.True:
                    _index += 1;
                    return CountNode(new FilterLiteralNode(FilterValue.True));
                case FilterTokenKind.False:
                    _index += 1;
                    return CountNode(new FilterLiteralNode(FilterValue.False));
                case FilterTokenKind.Identifier:
                    return ParseIdentifier(token);
                case FilterTokenKind.LeftParen:
                    _index += 1;
                    if (!EnterDepth(token))
                    {
                        return null;
                    }
                    FilterNode? inner = ParseExpression();
                    _depth -= 1;
                    if (inner == null)
                    {
                        return null;
                    }
                    Expect(FilterTokenKind.RightParen);
                    return inner;
                case FilterTokenKind.End:
                    _diagnostics.Error(
                        FilterDiagnosticCodes.EmptyExpression,
                        "Выражение пустое: нужна хотя бы одна функция.",
                        token.Start,
                        0);
                    return null;
                default:
                    _diagnostics.Error(
                        FilterDiagnosticCodes.ExpectedOperand,
                        $"Ожидалось значение, найдено '{token.Text}'.",
                        token.Start,
                        token.Length);
                    return null;
            }
        }

        private FilterNode? ParseIdentifier(FilterToken token)
        {
            if (token.Text == "event")
            {
                _index += 1;
                return CountNode(FilterEventNode.Instance);
            }
            if (_tokens[_index + 1].Kind != FilterTokenKind.LeftParen)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ExpectedOperand,
                    $"'{token.Text}' — функция, её нужно вызвать: {token.Text}(…).",
                    token.Start,
                    token.Length);
                return null;
            }

            _index += 2;
            if (!EnterDepth(token))
            {
                return null;
            }
            var arguments = new List<FilterNode>();
            if (Current.Kind != FilterTokenKind.RightParen)
            {
                while (true)
                {
                    if (arguments.Count >= MaxArguments)
                    {
                        ReportLimit($"Больше {MaxArguments} аргументов у функции '{token.Text}'.", token);
                        _depth -= 1;
                        return null;
                    }
                    FilterNode? argument = ParseExpression();
                    if (argument == null)
                    {
                        _depth -= 1;
                        return null;
                    }
                    arguments.Add(argument);
                    if (Current.Kind != FilterTokenKind.Comma)
                    {
                        break;
                    }
                    _index += 1;
                }
            }
            _depth -= 1;
            if (!Expect(FilterTokenKind.RightParen))
            {
                return null;
            }
            return CountNode(new FilterCallNode(token.Text, token.Start, token.Length, arguments));
        }

        private bool EnterDepth(FilterToken token)
        {
            _depth += 1;
            if (_depth > MaxDepth)
            {
                ReportLimit($"Слишком глубокая вложенность: максимум {MaxDepth}.", token);
                return false;
            }
            return true;
        }

        private void ReportLimit(string message, FilterToken token)
        {
            if (_limitReported)
            {
                return;
            }
            _limitReported = true;
            _diagnostics.Error(FilterDiagnosticCodes.TooComplex, message, token.Start, token.Length);
        }

        private FilterNode? CountNode(FilterNode node)
        {
            _nodeCount += 1;
            if (_nodeCount > MaxNodes)
            {
                ReportLimit($"Выражение слишком сложное: больше {MaxNodes} узлов.", Current);
                return null;
            }
            return node;
        }

        private FilterNode? MakeBinary(FilterBinaryOperator @operator, FilterNode left, FilterNode right)
        {
            if (@operator >= FilterBinaryOperator.Less)
            {
                return CountNode(new FilterBinaryNode(@operator, left, right));
            }
            return CountNode(new FilterBinaryNode(@operator, left, right));
        }

        private bool Expect(FilterTokenKind kind)
        {
            if (Current.Kind == kind)
            {
                _index += 1;
                return true;
            }
            FilterToken token = Current;
            string expected = kind switch
            {
                FilterTokenKind.RightParen => "')'",
                _ => kind.ToString()
            };
            if (token.Kind == FilterTokenKind.End)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.UnexpectedEnd,
                    $"Выражение оборвалось: ожидалось {expected}.",
                    token.Start,
                    0);
            }
            else
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ExpectedToken,
                    $"Ожидалось {expected}, найдено '{token.Text}'.",
                    token.Start,
                    token.Length);
            }
            return false;
        }

        private void ExpectEnd()
        {
            FilterToken token = Current;
            if (token.Kind == FilterTokenKind.End)
            {
                return;
            }
            _diagnostics.Error(
                FilterDiagnosticCodes.UnexpectedToken,
                $"Лишний текст после выражения: '{token.Text}'.",
                token.Start,
                token.Length);
        }
    }
}
