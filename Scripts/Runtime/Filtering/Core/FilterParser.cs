#nullable enable

using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Разбирает выражение: единственная разрешённая конструкция — вызов функции,
    /// аргументами которого служат литералы или такие же вызовы.
    /// </summary>
    internal sealed class FilterParser
    {
        /// <summary>Сколько аргументов может быть у одного вызова.</summary>
        public const int MaxArguments = 6;

        /// <summary>Сколько аргументов может быть у all/any/none.</summary>
        public const int MaxVariadicArguments = 256;

        /// <summary>Максимальная вложенность вызовов.</summary>
        public const int MaxDepth = 16;

        private readonly IReadOnlyList<FilterToken> _tokens;
        private readonly FilterDiagnostics _diagnostics;
        private int _index;

        private FilterParser(IReadOnlyList<FilterToken> tokens, FilterDiagnostics diagnostics)
        {
            _tokens = tokens;
            _diagnostics = diagnostics;
        }

        public static FilterCallAst? Parse(IReadOnlyList<FilterToken> tokens, FilterDiagnostics diagnostics)
        {
            FilterParser parser = new(tokens, diagnostics);
            FilterToken first = parser.Current;
            if (first.Kind == FilterTokenKind.End)
            {
                diagnostics.Error(
                    FilterDiagnosticCodes.EmptyExpression,
                    "The expression is empty: at least one function call is required.",
                    first.Start,
                    0);
                return null;
            }
            if (first.Kind != FilterTokenKind.Identifier)
            {
                diagnostics.Error(
                    FilterDiagnosticCodes.RootNotCall,
                    "The expression must be a function call, e.g. is_book().",
                    first.Start,
                    first.Length);
                return null;
            }

            FilterCallAst? root = parser.ParseCall(0);
            if ((root == null) || diagnostics.HasErrors)
            {
                return null;
            }
            parser.ExpectEnd();
            return diagnostics.HasErrors ? null : root;
        }

        private static bool IsVariadic(string name)
            => (name == "all") || (name == "any") || (name == "none");

        private FilterToken Current => _tokens[_index < _tokens.Count ? _index : _tokens.Count - 1];

        private FilterCallAst? ParseCall(int depth)
        {
            FilterToken name = Current;
            if (depth > MaxDepth)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.TooComplex,
                    $"Call nesting is too deep: the limit is {MaxDepth}.",
                    name.Start,
                    name.Length);
                return null;
            }
            if (name.Kind != FilterTokenKind.Identifier)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ExpectedOperand,
                    "A function name was expected.",
                    name.Start,
                    name.Length);
                return null;
            }

            _index += 1;
            FilterCallAst call = new(name.Text, name.Start, name.Length);
            if (!Expect(FilterTokenKind.LeftParen))
            {
                return null;
            }

            if (Current.Kind != FilterTokenKind.RightParen)
            {
                while (true)
                {
                    int limit = IsVariadic(call.Name) ? MaxVariadicArguments : MaxArguments;
                    if (call.Arguments.Count >= limit)
                    {
                        _diagnostics.Error(
                            FilterDiagnosticCodes.TooComplex,
                            $"Function '{call.Name}' takes at most {limit} arguments.",
                            name.Start,
                            name.Length);
                        return null;
                    }
                    FilterArgumentAst? argument = ParseArgument(depth + 1);
                    if (argument == null)
                    {
                        return null;
                    }
                    call.Arguments.Add(argument.Value);
                    if (Current.Kind != FilterTokenKind.Comma)
                    {
                        break;
                    }
                    _index += 1;
                }
            }

            if (!Expect(FilterTokenKind.RightParen))
            {
                return null;
            }
            return call;
        }

        private FilterArgumentAst? ParseArgument(int depth)
        {
            FilterToken token = Current;
            switch (token.Kind)
            {
                case FilterTokenKind.Literal:
                    _index += 1;
                    return new FilterArgumentAst(token.Literal, token.Start, token.Length);
                case FilterTokenKind.Identifier:
                    {
                        FilterCallAst? call = ParseCall(depth);
                        return call == null ? null : new FilterArgumentAst(call, call.Start, call.Length);
                    }
                case FilterTokenKind.End:
                    _diagnostics.Error(
                        FilterDiagnosticCodes.UnexpectedEnd,
                        "The expression ended unexpectedly: an argument was expected.",
                        token.Start,
                        0);
                    return null;
                default:
                    _diagnostics.Error(
                        FilterDiagnosticCodes.ExpectedOperand,
                        $"A literal or a function call was expected, found '{token.Text}'.",
                        token.Start,
                        token.Length);
                    return null;
            }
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
                FilterTokenKind.LeftParen => "'('",
                FilterTokenKind.RightParen => "')'",
                FilterTokenKind.Comma => "','",
                _ => kind.ToString()
            };
            if (token.Kind == FilterTokenKind.End)
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.UnexpectedEnd,
                    $"The expression ended unexpectedly: {expected} was expected.",
                    token.Start,
                    0);
            }
            else
            {
                _diagnostics.Error(
                    FilterDiagnosticCodes.ExpectedToken,
                    $"Expected {expected}, found '{token.Text}'.",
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
                $"Unexpected text after the expression: '{token.Text}'.",
                token.Start,
                token.Length);
        }
    }
}
