#nullable enable

using PostEnot.Toolkits.EventManagement.Filtering;
using System.Linq;
using NUnit.Framework;

namespace PostEnot.EventBus.Editor.Tests
{
    /// <summary>Вычисление: встроенные функции, аргументы из payload, состояние мира, исключения.</summary>
    [TestFixture]
    public class FilterExecutionTests
    {
        private static string Messages(FilterProgram program)
            => string.Join(" | ", program.Diagnostics.Select(diagnostic => diagnostic.Message));

        [Test]
        public void AlwaysTrue_ReturnsTrue()
        {
            Assert.That(FilterTestHost.Pass("always_true()", FilterContext.None), Is.True);
        }

        [Test]
        public void AlwaysFalse_ReturnsFalse()
        {
            Assert.That(FilterTestHost.Pass("always_false()", FilterContext.None), Is.False);
        }

        [Test]
        public void All_Empty_ReturnsTrue()
        {
            Assert.That(FilterTestHost.Pass("all()", FilterContext.None), Is.True);
        }

        [Test]
        public void Any_Empty_ReturnsFalse()
        {
            Assert.That(FilterTestHost.Pass("any()", FilterContext.None), Is.False);
        }

        [Test]
        public void None_Empty_ReturnsTrue()
        {
            Assert.That(FilterTestHost.Pass("none()", FilterContext.None), Is.True);
        }

        [Test]
        public void All_Any_None_HaveExpectedSemantics()
        {
            Assert.That(FilterTestHost.Pass("all(always_true(), always_true())", FilterContext.None), Is.True);
            Assert.That(FilterTestHost.Pass("all(always_true(), always_false())", FilterContext.None), Is.False);
            Assert.That(FilterTestHost.Pass("any(always_false(), always_true())", FilterContext.None), Is.True);
            Assert.That(FilterTestHost.Pass("any(always_false(), always_false())", FilterContext.None), Is.False);
            Assert.That(FilterTestHost.Pass("none(always_false(), always_false())", FilterContext.None), Is.True);
            Assert.That(FilterTestHost.Pass("none(always_false(), always_true())", FilterContext.None), Is.False);
        }

        [Test]
        public void PayloadArgument_IsRead()
        {
            FilterProgram program = FilterTestHost.Compile("value_is(3)");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.ForEvent(3)), Is.True);
            Assert.That(program.Evaluate(FilterTestHost.ForEvent(4)), Is.False);
            Assert.That(program.Evaluate(FilterContext.None), Is.False, "Без payload функция должна вернуть ложь.");
        }

        [Test]
        public void ComposedFilter_Works()
        {
            FilterProgram program = FilterTestHost.Compile("all(value_is(3), day_is(1))");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.ForEvent(3)), Is.True);
            Assert.That(program.Evaluate(FilterTestHost.ForEvent(4)), Is.False);
        }

        [Test]
        public void Scope_IsReadInPullMode()
        {
            FilterProgram program = FilterTestHost.Compile("all(day_is(2), tagged('x'))");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.ForScope(2, "x")), Is.True);
            Assert.That(program.Evaluate(FilterTestHost.ForScope(2, "y")), Is.False);
            Assert.That(program.Evaluate(FilterTestHost.ForScope(1, "x")), Is.False);
        }

        [Test]
        public void EventIs_MatchesMenuName()
        {
            FilterProgram program = FilterTestHost.Compile("event_is('Test/Event')");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.ForEvent(1)), Is.True);
            Assert.That(
                program.Evaluate(FilterContext.FromEvent(typeof(OtherTestEvent), new OtherTestEvent("x"))),
                Is.False);
            Assert.That(program.Evaluate(FilterContext.None), Is.False);
        }

        [Test]
        public void EventIs_MatchesShortTypeName()
        {
            FilterProgram program = FilterTestHost.Compile("event_is('TestEvent')");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.ForEvent(1)), Is.True);
        }

        [Test]
        public void EventName_ComparesWithString()
        {
            FilterProgram program = FilterTestHost.Compile("event_name() == 'TestEvent'");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.ForEvent(1)), Is.True);
        }

        [Test]
        public void ThrowingFunction_ReturnsFalseAndLogsOnce()
        {
            var logger = new TestLogger();
            FilterProgram program = FilterTestHost.Compile("throws()", logger);

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterContext.None), Is.False);
            Assert.That(program.Evaluate(FilterContext.None), Is.False);
            Assert.That(logger.Count, Is.EqualTo(1), "Исключение логируется один раз, функция помечается сломанной.");
            Assert.That(logger.Last, Is.TypeOf<System.InvalidOperationException>());
        }

        [Test]
        public void InvalidProgram_ReturnsFalse()
        {
            FilterProgram program = FilterTestHost.Compile("value_is('text')");

            Assert.That(program.IsValid, Is.False);
            Assert.That(program.Evaluate(FilterTestHost.ForEvent(1)), Is.False);
        }

        [Test]
        public void LongExpression_IsEvaluatedWithoutAllocationsPerCall()
        {
            FilterProgram program = FilterTestHost.Compile(
                "all(always_true(), always_true(), always_true(), always_true(), always_true(), always_true())");
            FilterContext context = FilterTestHost.ForEvent(1);

            Assert.That(program.IsValid, Is.True, Messages(program));

            // Прогрев: первый вызов может инициализировать статические поля.
            _ = program.Evaluate(context);
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 1000; i += 1)
            {
                _ = program.Evaluate(context);
            }
            long allocated = System.GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.That(allocated, Is.LessThan(1024), $"Вычисление аллоцирует {allocated} байт на 1000 вызовов.");
        }
    }
}
