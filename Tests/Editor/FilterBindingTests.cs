#nullable enable

using PostEnot.Toolkits.EventManagement.Filtering;
using System.Linq;
using NUnit.Framework;

namespace PostEnot.EventBus.Editor.Tests
{
    /// <summary>Связывание: имена, арность, типы аргументов, подстановка контекста.</summary>
    [TestFixture]
    public class FilterBindingTests
    {
        private static bool HasCode(FilterProgram program, string code)
            => program.Diagnostics.Any(diagnostic => diagnostic.Code == code);

        private static string Messages(FilterProgram program)
            => string.Join(" | ", program.Diagnostics.Select(diagnostic => diagnostic.Message));

        [Test]
        public void UnknownFunction_WithTypo_SuggestsClosestName()
        {
            FilterProgram program = FilterTestHost.Compile("always_tru()");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.UnknownFunction), Is.True);
            Assert.That(Messages(program), Does.Contain("always_true"));
        }

        [Test]
        public void WrongArity_ReportsAvailableVariants()
        {
            FilterProgram program = FilterTestHost.Compile("value_is()");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.ArityMismatch), Is.True);
        }

        [Test]
        public void WrongArgumentType_Reports()
        {
            FilterProgram program = FilterTestHost.Compile("value_is('text')");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.ArgumentType), Is.True);
        }

        [Test]
        public void RootNotBoolean_Reports()
        {
            FilterProgram program = FilterTestHost.Compile("event_name()");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.ExpectedBool), Is.True);
        }

        [Test]
        public void EventAlone_Reports()
        {
            FilterProgram program = FilterTestHost.Compile("event");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.InvalidEventUsage), Is.True);
        }

        [Test]
        public void EventInAll_Reports()
        {
            FilterProgram program = FilterTestHost.Compile("all(event)");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.InvalidEventUsage), Is.True);
        }

        [Test]
        public void EventAsFirstArgument_IsValid()
        {
            FilterProgram program = FilterTestHost.Compile("value_is(event, 3)");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.ForEvent(3)), Is.True);
            Assert.That(program.Evaluate(FilterTestHost.ForEvent(4)), Is.False);
        }

        [Test]
        public void ContextIsInjectedImplicitly()
        {
            FilterProgram program = FilterTestHost.Compile("value_is(3)");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.ForEvent(3)), Is.True);
        }

        [Test]
        public void UnknownEvent_ReportsWithSuggestion()
        {
            FilterProgram program = FilterTestHost.Compile("event_is('Test/Evnt')");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.UnknownEvent), Is.True);
            Assert.That(Messages(program), Does.Contain("Test/Event"));
        }

        [Test]
        public void ExplicitAttributeName_IsUsed()
        {
            Assert.That(FilterTestHost.Compile("day_is(1)").IsValid, Is.True);

            FilterProgram wrong = FilterTestHost.Compile("DayIs(1)");
            Assert.That(wrong.IsValid, Is.True, "Точное C#-имя тоже принимается.");
        }

        [Test]
        public void Alias_Resolves()
        {
            FilterProgram program = FilterTestHost.Compile("tagged('x')");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.ForScope(1, "x")), Is.True);
            Assert.That(program.Evaluate(FilterTestHost.ForScope(1, "y")), Is.False);
        }

        [Test]
        public void NotWithNonBooleanArgument_Reports()
        {
            FilterProgram program = FilterTestHost.Compile("not(1)");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.ExpectedBool), Is.True);
        }

        [Test]
        public void RequiresEvent_IsReported()
        {
            Assert.That(FilterTestHost.Compile("value_is(event, 1)").RequiresEvent, Is.True);
            Assert.That(FilterTestHost.Compile("event_is('Test/Event')").RequiresEvent, Is.True);
            Assert.That(FilterTestHost.Compile("value_is(1)").RequiresEvent, Is.False, "Неявный контекст не считается.");
            Assert.That(FilterTestHost.Compile("day_is(1)").RequiresEvent, Is.False);
        }
    }
}
