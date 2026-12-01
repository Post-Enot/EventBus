#nullable enable

using PostEnot.Toolkits.EventManagement.Filtering;
using System.Linq;
using NUnit.Framework;

namespace PostEnot.EventBus.Editor.Tests
{
    /// <summary>Синтаксис: лексер, приоритеты, лимиты. Ошибки не бросаются, а попадают в диагностику.</summary>
    [TestFixture]
    public class FilterParsingTests
    {
        private static bool HasCode(FilterProgram program, string code)
            => program.Diagnostics.Any(diagnostic => diagnostic.Code == code);

        [Test]
        public void Empty_ReportsEmptyExpression()
        {
            FilterProgram program = FilterTestHost.Compile("   ");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.EmptyExpression), Is.True);
        }

        [Test]
        public void InvalidCharacter_ReportsError()
        {
            FilterProgram program = FilterTestHost.Compile("always_true() #");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.InvalidCharacter), Is.True);
        }

        [Test]
        public void UnterminatedString_ReportsError()
        {
            FilterProgram program = FilterTestHost.Compile("event_is('Test/Event");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.UnterminatedString), Is.True);
        }

        [Test]
        public void MissingRightParen_ReportsError()
        {
            FilterProgram program = FilterTestHost.Compile("all(always_true()");

            Assert.That(program.IsValid, Is.False);
            Assert.That(
                HasCode(program, FilterDiagnosticCodes.UnexpectedEnd)
                || HasCode(program, FilterDiagnosticCodes.ExpectedToken),
                Is.True);
        }

        [Test]
        public void ExtraTextAfterExpression_ReportsError()
        {
            FilterProgram program = FilterTestHost.Compile("always_true() xyz");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.UnexpectedToken), Is.True);
        }

        [Test]
        public void Precedence_AndBindsTighterThanOr()
        {
            Assert.That(FilterTestHost.Pass("always_false() || always_true() && always_false()", FilterContext.None), Is.False);
            Assert.That(FilterTestHost.Pass("(always_false() || always_true()) && always_true()", FilterContext.None), Is.True);
        }

        [Test]
        public void Not_InvertsValue()
        {
            Assert.That(FilterTestHost.Pass("!always_true()", FilterContext.None), Is.False);
            Assert.That(FilterTestHost.Pass("!always_false()", FilterContext.None), Is.True);
        }

        [Test]
        public void LiteralComparison_IsEvaluated()
        {
            Assert.That(FilterTestHost.Pass("1 < 2", FilterContext.None), Is.True);
            Assert.That(FilterTestHost.Pass("2 <= 2", FilterContext.None), Is.True);
            Assert.That(FilterTestHost.Pass("3 > 4", FilterContext.None), Is.False);
            Assert.That(FilterTestHost.Pass("4 != 4", FilterContext.None), Is.False);
        }

        [Test]
        public void TooManyArguments_ReportsError()
        {
            string source = "all(" + string.Join(", ", Enumerable.Repeat("always_true()", 20)) + ")";
            FilterProgram program = FilterTestHost.Compile(source);

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.TooComplex), Is.True);
        }

        [Test]
        public void TooDeepNesting_ReportsError()
        {
            string source = string.Empty;
            for (int i = 0; i < 24; i += 1)
            {
                source += "(";
            }
            source += "always_true()";
            for (int i = 0; i < 24; i += 1)
            {
                source += ")";
            }

            FilterProgram program = FilterTestHost.Compile(source);

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.TooComplex), Is.True);
        }

        [Test]
        public void StringEscapes_AreDecoded()
        {
            FilterProgram program = FilterTestHost.Compile(@"name_is('a\'b')");

            Assert.That(program.IsValid, Is.True);
            Assert.That(FilterTestHost.Pass(@"name_is('a\'b')", FilterContext.FromEvent(typeof(OtherTestEvent), new OtherTestEvent("a'b"))), Is.True);
        }
    }
}
