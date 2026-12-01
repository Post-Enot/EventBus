#nullable enable

using System;
using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>Узел разобранного выражения.</summary>
    internal abstract class FilterNode
    {
        public abstract FilterValue Evaluate(in FilterContext context);
    }

    /// <summary>Литерал: <c>true</c>, <c>false</c>, число или строка.</summary>
    internal sealed class FilterLiteralNode : FilterNode
    {
        private readonly FilterValue _value;

        public FilterLiteralNode(FilterValue value) => _value = value;

        public FilterValue Value => _value;

        public override FilterValue Evaluate(in FilterContext context) => _value;
    }

    /// <summary>Ключевое слово <c>event</c>: само по себе значением не является, только маркер аргумента.</summary>
    internal sealed class FilterEventNode : FilterNode
    {
        public static readonly FilterEventNode Instance = new();

        private FilterEventNode()
        {
        }

        public override FilterValue Evaluate(in FilterContext context)
            => throw new InvalidOperationException("'event' допустим только как аргумент функции фильтра.");
    }

    /// <summary>Логическое отрицание.</summary>
    internal sealed class FilterNotNode : FilterNode
    {
        private readonly FilterNode _operand;

        public FilterNotNode(FilterNode operand) => _operand = operand;

        public FilterNode Operand => _operand;

        public override FilterValue Evaluate(in FilterContext context)
            => FilterValue.FromBool(!_operand.Evaluate(context).AsBool());
    }

    /// <summary>Бинарная операция.</summary>
    internal enum FilterBinaryOperator
    {
        And,
        Or,
        Equal,
        NotEqual,
        Less,
        LessOrEqual,
        Greater,
        GreaterOrEqual
    }

    /// <summary>Бинарная операция над двумя операндами.</summary>
    internal sealed class FilterBinaryNode : FilterNode
    {
        private readonly FilterBinaryOperator _operator;
        private readonly FilterNode _left;
        private readonly FilterNode _right;

        public FilterBinaryNode(FilterBinaryOperator @operator, FilterNode left, FilterNode right)
        {
            _operator = @operator;
            _left = left;
            _right = right;
        }

        public FilterBinaryOperator Operator => _operator;

        public FilterNode Left => _left;

        public FilterNode Right => _right;

        public override FilterValue Evaluate(in FilterContext context)
        {
            switch (_operator)
            {
                case FilterBinaryOperator.And:
                    return FilterValue.FromBool(
                        _left.Evaluate(context).AsBool() && _right.Evaluate(context).AsBool());
                case FilterBinaryOperator.Or:
                    return FilterValue.FromBool(
                        _left.Evaluate(context).AsBool() || _right.Evaluate(context).AsBool());
                default:
                    return FilterValue.FromBool(Compare(_operator, _left.Evaluate(context), _right.Evaluate(context)));
            }
        }

        private static bool Compare(FilterBinaryOperator @operator, FilterValue left, FilterValue right)
        {
            switch (@operator)
            {
                case FilterBinaryOperator.Equal:
                    return left.Equals(right);
                case FilterBinaryOperator.NotEqual:
                    return !left.Equals(right);
                default:
                    break;
            }
            if (!left.IsNumber || !right.IsNumber)
            {
                return false;
            }
            double leftNumber = left.Kind == FilterValueKind.Int ? left.AsInt() : left.AsFloat();
            double rightNumber = right.Kind == FilterValueKind.Int ? right.AsInt() : right.AsFloat();
            return @operator switch
            {
                FilterBinaryOperator.Less => leftNumber < rightNumber,
                FilterBinaryOperator.LessOrEqual => leftNumber <= rightNumber,
                FilterBinaryOperator.Greater => leftNumber > rightNumber,
                FilterBinaryOperator.GreaterOrEqual => leftNumber >= rightNumber,
                _ => false
            };
        }
    }

    /// <summary>Разрешённая функция, которую можно вызвать из выражения.</summary>
    internal interface IFilterCallTarget
    {
        FilterValueKind ResultKind { get; }

        FilterValue Invoke(in FilterContext context, FilterValue[] arguments);
    }

    /// <summary>Вызов функции. Цель подставляется биндером.</summary>
    internal sealed class FilterCallNode : FilterNode
    {
        private readonly List<FilterNode> _arguments;

        public FilterCallNode(string name, int start, int length, List<FilterNode> arguments)
        {
            Name = name;
            Start = start;
            Length = length;
            _arguments = arguments;
        }

        public string Name { get; }

        public int Start { get; }

        public int Length { get; }

        public IReadOnlyList<FilterNode> Arguments => _arguments;

        public IFilterCallTarget? Target { get; set; }

        public FilterValue[] ArgumentBuffer { get; set; } = Array.Empty<FilterValue>();

        public override FilterValue Evaluate(in FilterContext context)
        {
            IFilterCallTarget target = Target
                ?? throw new InvalidOperationException($"Функция '{Name}' не разрешена.");
            FilterValue[] buffer = ArgumentBuffer;
            for (int i = 0; i < _arguments.Count; i += 1)
            {
                buffer[i] = _arguments[i].Evaluate(context);
            }
            return target.Invoke(context, buffer);
        }

        /// <summary>Убирает явный аргумент <c>event</c>: контекст всё равно подставляет вызывающий.</summary>
        internal void RemoveFirstArgument()
        {
            if (_arguments.Count > 0)
            {
                _arguments.RemoveAt(0);
            }
        }

        /// <summary>Очищает аргументы у функций, где они не вычисляются (например, имя события).</summary>
        internal void ClearArguments() => _arguments.Clear();
    }
}
