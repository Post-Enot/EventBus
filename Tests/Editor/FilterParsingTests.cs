#nullable enable

using PostEnot.Toolkits.EventManagement.Filtering;
using System.Linq;
using NUnit.Framework;

namespace PostEnot.EventBus.Editor.Tests
{
    /// <summary>Синтаксис: только вызовы и литералы C#. Ошибки не бросаются, а попадают в диагностику.</summary>
    [TestFixture]
    public class FilterParsingTests
    {
        private static bool HasCode(FilterProgram<TestContext> program, string code)
            => program.Diagnostics.Any(diagnostic => diagnostic.Code == code);

        [Test]
        public void Empty_ReportsEmptyExpression()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("   ");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.EmptyExpression), Is.True);
        }

        [Test]
        public void LiteralAtRoot_ReportsRootNotCall()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("true");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.RootNotCall), Is.True);
        }

        [Test]
        public void OperatorSymbols_AreRejected()
        {
            FilterProgram<TestContext> andProgram = FilterTestHost.Compile<TestContext>("always_true() && always_true()");
            FilterProgram<TestContext> orProgram = FilterTestHost.Compile<TestContext>("always_true() || always_true()");
            FilterProgram<TestContext> compareProgram = FilterTestHost.Compile<TestContext>("value_is(1) == true");

            Assert.That(andProgram.IsValid, Is.False);
            Assert.That(orProgram.IsValid, Is.False);
            Assert.That(compareProgram.IsValid, Is.False);
        }

        [Test]
        public void MissingRightParen_ReportsError()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("all(always_true()");

            Assert.That(program.IsValid, Is.False);
            Assert.That(
                HasCode(program, FilterDiagnosticCodes.UnexpectedEnd)
                || HasCode(program, FilterDiagnosticCodes.ExpectedToken),
                Is.True);
        }

        [Test]
        public void ExtraTextAfterExpression_ReportsError()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("always_true() xyz");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.UnexpectedToken), Is.True);
        }

        [Test]
        public void All_WithSevenArguments_IsAllowed()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>(
                "all(true, true, true, true, true, true, true)");

            Assert.That(program.IsValid, Is.True, string.Join(" | ", program.Diagnostics.Select(d => d.Message)));
            Assert.That(program.Evaluate(FilterTestHost.Context(1)), Is.True);
        }

        [Test]
        public void UnterminatedString_ReportsError()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("text_is(\"hello");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.UnterminatedString), Is.True);
        }

        [Test]
        public void UnterminatedChar_ReportsError()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("char_is('A)");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.UnterminatedCharacter), Is.True);
        }

        [Test]
        public void InvalidUnicodeEscape_ReportsError()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("text_is(\"\\u12\")");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.InvalidEscape), Is.True);
        }

        [Test]
        public void UnknownSuffix_ReportsError()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("value_is(1x)");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.LiteralSuffix), Is.True);
        }

        [Test]
        public void TooLargeLiteral_ReportsError()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("value_is(99999999999999999999999)");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.LiteralRange), Is.True);
        }

        [Test]
        public void NestedCalls_AreAllowed()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>(
                "all(any(always_false(), always_true()), not(always_false()))");

            Assert.That(program.IsValid, Is.True, string.Join(" | ", program.Diagnostics.Select(d => d.Message)));
        }

        [Test]
        public void All_AcceptsManyArguments()
        {
            string source = "all(" + string.Join(", ", Enumerable.Repeat("always_true()", 100)) + ")";
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>(source);

            Assert.That(program.IsValid, Is.True, string.Join(" | ", program.Diagnostics.Select(d => d.Message)));
            Assert.That(program.Evaluate(FilterTestHost.Context(1)), Is.True);
        }

        [Test]
        public void All_OverLimit_ReportsError()
        {
            string source = "all(" + string.Join(", ", Enumerable.Repeat("always_true()", 260)) + ")";
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>(source);

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.TooComplex), Is.True);
        }

        [Test]
        public void UserFunction_OverSixArguments_ReportsError()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>(
                "too_many_parameters(1, 2, 3, 4, 5, 6, 7)");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.TooComplex), Is.True);
        }
    }
}
