#nullable enable

using System;
using System.Collections.Generic;

namespace PostEnot.Toolkits.EventManagement.Filtering
{
    /// <summary>
    /// Подбор перегрузки по типам аргументов. Общий для биндера (с типом контекста)
    /// и валидатора (без контекста), чтобы правила не расходились.
    /// </summary>
    internal static class FilterOverloadResolver
    {
        /// <summary>Результат подбора.</summary>
        public readonly struct Result
        {
            public Result(FilterMethodInfo? method, string? error, bool contextApplicable, bool isArityMismatch = false)
            {
                Method = method;
                Error = error;
                ContextApplicable = contextApplicable;
                IsArityMismatch = isArityMismatch;
            }

            /// <summary>Выбранная перегрузка или <see langword="null"/>.</summary>
            public FilterMethodInfo? Method { get; }

            /// <summary>Текст ошибки, если перегрузка не подошла по типам.</summary>
            public string? Error { get; }

            /// <summary>Не нашлось ни одной перегрузки с такой арностью.</summary>
            public bool IsArityMismatch { get; }

            /// <summary>Среди кандидатов есть подходящие по арности, но не под этот контекст.</summary>
            public bool ContextApplicable { get; }
        }

        /// <summary>
        /// Подбирает перегрузку.
        /// </summary>
        /// <param name="candidates">Все функции с нужным именем.</param>
        /// <param name="argumentTypes">Типы аргументов: литерал или результат вызова.</param>
        /// <param name="contextType">
        /// Тип контекста или <see langword="null"/>, чтобы не учитывать применимость (валидатор).
        /// </param>
        public static Result Resolve(
            IReadOnlyList<FilterMethodInfo> candidates,
            IReadOnlyList<Type> argumentTypes,
            Type? contextType)
        {
            var byArity = new List<FilterMethodInfo>();
            for (int i = 0; i < candidates.Count; i += 1)
            {
                if (candidates[i].ArgumentCount == argumentTypes.Count)
                {
                    byArity.Add(candidates[i]);
                }
            }
            if (byArity.Count == 0)
            {
                return new Result(null, DescribeArity(candidates, argumentTypes.Count), contextApplicable: true, isArityMismatch: true);
            }

            FilterMethodInfo? best = null;
            int bestScore = -1;
            bool anyContextApplicable = false;
            string? typeError = null;

            for (int i = 0; i < byArity.Count; i += 1)
            {
                FilterMethodInfo candidate = byArity[i];
                int contextRank = ContextRank(candidate.ContextType, contextType);
                if (contextRank < 0)
                {
                    continue;
                }
                anyContextApplicable = true;

                int score = contextRank * 100;
                bool matches = true;
                for (int a = 0; a < argumentTypes.Count; a += 1)
                {
                    Type argumentType = argumentTypes[a];
                    Type parameterType = candidate.ParameterTypes[a];
                    if (FilterArgumentConversions.IsExact(argumentType, parameterType))
                    {
                        score += 2;
                        continue;
                    }
                    if (FilterArgumentConversions.CanConvert(argumentType, parameterType))
                    {
                        score += 1;
                        continue;
                    }

                    matches = false;
                    typeError ??= $"Аргумент {a + 1}: {argumentType.Name} не приводится к {parameterType.Name} "
                        + $"(функция '{candidate.SignatureWithContext}').";
                    break;
                }

                if (!matches)
                {
                    continue;
                }
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            if (best != null)
            {
                return new Result(best, null, contextApplicable: true);
            }
            if (!anyContextApplicable)
            {
                return new Result(null, null, contextApplicable: false);
            }
            return new Result(null, typeError ?? "Не удалось подобрать перегрузку под типы аргументов.", true);
        }

        private static int ContextRank(Type? functionContext, Type? requested)
        {
            if (requested == null)
            {
                // Валидатор: применимость к конкретному контексту не проверяется.
                return 2;
            }
            if (functionContext == null)
            {
                return 1;
            }
            if (functionContext == requested)
            {
                return 3;
            }
            return functionContext == typeof(IFilterContext) ? 2 : -1;
        }

        private static string DescribeArity(IReadOnlyList<FilterMethodInfo> candidates, int argumentCount)
        {
            var arities = new List<string>(candidates.Count);
            for (int i = 0; i < candidates.Count; i += 1)
            {
                string arity = candidates[i].ArgumentCount.ToString();
                if (!arities.Contains(arity))
                {
                    arities.Add(arity);
                }
            }
            return $"Функция не принимает {argumentCount} аргумент(ов). Доступные варианты: {string.Join(", ", arities)}.";
        }
    }
}
