#nullable enable

using PostEnot.Toolkits.EventManagement.Filtering;
using System.Linq;
using NUnit.Framework;

namespace PostEnot.EventBus.Editor.Tests
{
    /// <summary>Вычисление: payload, состояние мира, литералы, исключения, аллокации.</summary>
    [TestFixture]
    public class FilterExecutionTests
    {
        private static string Messages(FilterProgram<TestContext> program)
            => string.Join(" | ", program.Diagnostics.Select(diagnostic => diagnostic.Message));

        [Test]
        public void ValueIs_ComparesPayload()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("value_is(3)");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(3)), Is.True);
            Assert.That(program.Evaluate(FilterTestHost.Context(4)), Is.False);
        }

        [Test]
        public void WorldState_IsReadFromTypedContext()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("all(day_is(2), tagged(\"x\"))");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(1, day: 2, tag: "x")), Is.True);
            Assert.That(program.Evaluate(FilterTestHost.Context(1, day: 2, tag: "y")), Is.False);
            Assert.That(program.Evaluate(FilterTestHost.Context(1, day: 1, tag: "x")), Is.False);
        }

        [Test]
        public void NumericLiterals_AreConverted()
        {
            Assert.That(FilterTestHost.Pass("long_is(123)", FilterTestHost.Context(1)), Is.True);
            Assert.That(FilterTestHost.Pass("u_int_is(7u)", FilterTestHost.Context(1)), Is.True);
            Assert.That(FilterTestHost.Pass("u_long_is(9ul)", FilterTestHost.Context(1)), Is.True);
            Assert.That(FilterTestHost.Pass("float_is(1.5f)", FilterTestHost.Context(1)), Is.True);
            Assert.That(FilterTestHost.Pass("double_is(1.5)", FilterTestHost.Context(1)), Is.True);
            Assert.That(FilterTestHost.Pass("value_is(0x10)", FilterTestHost.Context(16)), Is.True);
            Assert.That(FilterTestHost.Pass("value_is(0b1010)", FilterTestHost.Context(10)), Is.True);
            Assert.That(FilterTestHost.Pass("value_is(1_000)", FilterTestHost.Context(1000)), Is.True);
            Assert.That(FilterTestHost.Pass("value_is(-5)", FilterTestHost.Context(-5)), Is.True);
            Assert.That(FilterTestHost.Pass("long_is(-1L)", FilterTestHost.Context(1)), Is.False);
        }

        [Test]
        public void TextAndCharLiterals_AreConverted()
        {
            Assert.That(FilterTestHost.Pass("text_is(\"hello\")", FilterTestHost.Context(1)), Is.True);
            Assert.That(FilterTestHost.Pass("char_is('A')", FilterTestHost.Context(1)), Is.True);
            Assert.That(FilterTestHost.Pass("char_is('\\u0041')", FilterTestHost.Context(1)), Is.True);
            Assert.That(FilterTestHost.Pass("text_is(\"h\\u0065llo\")", FilterTestHost.Context(1)), Is.True);
        }

        [Test]
        public void ComposedFilter_Works()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>(
                "all(value_is(3), day_is(1), not(always_false()))");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(3, day: 1)), Is.True);
            Assert.That(program.Evaluate(FilterTestHost.Context(4, day: 1)), Is.False);
        }

        [Test]
        public void ThrowingFunction_ReturnsFalseAndLogsOnce()
        {
            var logger = new TestLogger();
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("throws()", logger);

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(1)), Is.False);
            Assert.That(program.Evaluate(FilterTestHost.Context(1)), Is.False);
            Assert.That(logger.Count, Is.EqualTo(1), "The exception is logged once and the function is marked as broken.");
            Assert.That(logger.Last, Is.TypeOf<System.InvalidOperationException>());
        }

        [Test]
        public void InvalidProgram_ReturnsFalse()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("value_is(\"text\")");

            Assert.That(program.IsValid, Is.False);
            Assert.That(program.Evaluate(FilterTestHost.Context(1)), Is.False);
        }

        [Test]
        public void TypedContext_EvaluatesWithoutAllocations()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>(
                "all(always_true(), value_is(3), not(always_false()))");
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

            Assert.That(allocated, Is.LessThan(200_000), $"Evaluation allocates {allocated} bytes per 200 000 calls.");
        }

        [Test]
        public void InterfaceFunction_IsAlsoEvaluated()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("interface_based()");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(1)), Is.True);
        }
    }
}
