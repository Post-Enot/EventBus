#nullable enable

using PostEnot.Toolkits.EventManagement.Filtering;
using System.Linq;
using NUnit.Framework;

namespace PostEnot.EventBus.Editor.Tests
{
    /// <summary>Функции с типизированным результатом и вложенные вызовы как аргументы.</summary>
    [TestFixture]
    public class FilterTypedValueTests
    {
        private static string Messages(FilterProgram<TestContext> program)
            => string.Join(" | ", program.Diagnostics.Select(diagnostic => diagnostic.Message));

        [Test]
        public void IntValue_AsArgument()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("value_is(three())");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(3)), Is.True);
            Assert.That(program.Evaluate(FilterTestHost.Context(4)), Is.False);
        }

        [Test]
        public void ArithmeticFunction_Composes()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("value_is(sum(1, 2))");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(3)), Is.True);
            Assert.That(program.Evaluate(FilterTestHost.Context(4)), Is.False);
        }

        [Test]
        public void NestedArithmetic_Composes()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>(
                "value_is(sum(sum(0, 1), sum(1, 1)))");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(3)), Is.True);
        }

        [Test]
        public void StringValue_AsArgument()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("text_is(name())");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(1)), Is.True);
        }

        [Test]
        public void CharValue_AsArgument()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("char_is(marker())");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(1)), Is.True);
        }

        [Test]
        public void BooleanValue_AsArgument()
        {
            FilterProgram<TestContext> positive = FilterTestHost.Compile<TestContext>("gate(always_true())");
            FilterProgram<TestContext> negative = FilterTestHost.Compile<TestContext>("gate(always_false())");

            Assert.That(positive.IsValid, Is.True, Messages(positive));
            Assert.That(negative.IsValid, Is.True, Messages(negative));
            Assert.That(positive.Evaluate(FilterTestHost.Context(1)), Is.True);
            Assert.That(negative.Evaluate(FilterTestHost.Context(1)), Is.False);
        }

        [Test]
        public void IntResult_WidensToLongParameter()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("long_is_value(int_forty_two())");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(42)), Is.True);
            Assert.That(program.Evaluate(FilterTestHost.Context(43)), Is.False);
        }

        [Test]
        public void IntResult_WidensToDoubleParameter()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("double_positive(count())");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(3)), Is.True);
        }

        [Test]
        public void DoubleResult_DoesNotNarrowToFloat()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("float_is(double_value())");

            Assert.That(program.IsValid, Is.False);
            Assert.That(program.Diagnostics.Any(d => d.Code == FilterDiagnosticCodes.ArgumentType), Is.True);
        }

        [Test]
        public void ValueFunctionAtRoot_IsRejected()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("count()");

            Assert.That(program.IsValid, Is.False);
            Assert.That(program.Diagnostics.Any(d => d.Code == FilterDiagnosticCodes.ExpectedBool), Is.True);
        }

        [Test]
        public void ValueFunctionInsideAll_IsRejected()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("all(count())");

            Assert.That(program.IsValid, Is.False);
            Assert.That(program.Diagnostics.Any(d => d.Code == FilterDiagnosticCodes.ExpectedBool), Is.True);
        }

        [Test]
        public void ExceptionInValueFunction_ReturnsDefaultType()
        {
            var logger = new TestLogger();
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>(
                "long_is_value(throwing_value())",
                logger);

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(0)), Is.True, "default(int) == 0");
            Assert.That(program.Evaluate(FilterTestHost.Context(0)), Is.True);
            Assert.That(logger.Count, Is.EqualTo(1));
            Assert.That(logger.Last, Is.TypeOf<System.InvalidOperationException>());
        }

        [Test]
        public void TypedValues_EvaluateWithoutAllocations()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>(
                "all(value_is(sum(count(), 0)), long_is_value(count()), gate(always_true()))");
            TestContext context = FilterTestHost.Context(3);

            Assert.That(program.IsValid, Is.True, Messages(program));

            _ = program.Evaluate(context);
            // Счётчик GetAllocatedBytesForCurrentThread в Unity не работает, поэтому аллокации
            // ловим усилением: 200 000 вызовов даже по 32 байта дали бы 6.4 МБ.
            long before = System.GC.GetTotalMemory(true);
            for (int i = 0; i < 200000; i += 1)
            {
                _ = program.Evaluate(context);
            }
            long allocated = System.GC.GetTotalMemory(true) - before;

            Assert.That(allocated, Is.LessThan(200_000), $"Вычисление аллоцирует {allocated} байт на 200 000 вызовов.");
        }

        [Test]
        public void Validator_AcceptsNestedValueCalls()
        {
            var diagnostics = FilterCompiler.Validate("value_is(three())", FilterTestHost.Registry);

            Assert.That(diagnostics.Any(d => d.IsError), Is.False);
        }

        [Test]
        public void Validator_RejectsValueAtRoot()
        {
            var diagnostics = FilterCompiler.Validate("count()", FilterTestHost.Registry);

            Assert.That(diagnostics.Any(d => d.Code == FilterDiagnosticCodes.ExpectedBool), Is.True);
        }

        [Test]
        public void Validator_RejectsNarrowing()
        {
            var diagnostics = FilterCompiler.Validate("float_is(double_value())", FilterTestHost.Registry);

            Assert.That(diagnostics.Any(d => d.Code == FilterDiagnosticCodes.ArgumentType), Is.True);
        }
    }
}
