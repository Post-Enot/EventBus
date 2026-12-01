#nullable enable

using PostEnot.Toolkits.EventManagement.Filtering;
using System.Linq;
using NUnit.Framework;

namespace PostEnot.EventBus.Editor.Tests
{
    /// <summary>Связывание: имена, арность, литералы, применимость к контексту.</summary>
    [TestFixture]
    public class FilterBindingTests
    {
        private static string Messages(FilterProgram<TestContext> program)
            => string.Join(" | ", program.Diagnostics.Select(diagnostic => diagnostic.Message));

        private static bool HasCode(FilterProgram<TestContext> program, string code)
            => program.Diagnostics.Any(diagnostic => diagnostic.Code == code);

        [Test]
        public void UnknownFunction_WithTypo_SuggestsClosestName()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("valu_is(1)");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.UnknownFunction), Is.True);
            Assert.That(Messages(program), Does.Contain("value_is"));
        }

        [Test]
        public void WrongArity_ReportsAvailableVariants()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("value_is()");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.ArityMismatch), Is.True);
        }

        [Test]
        public void WrongLiteralType_Reports()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("value_is(\"text\")");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.ArgumentType), Is.True);
        }

        [Test]
        public void CallArgumentToUserFunction_IsRejected()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("value_is(always_true())");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.ArgumentType), Is.True);
            Assert.That(Messages(program), Does.Contain("all/any/none/not"));
        }

        [Test]
        public void NonBooleanLiteral_InAll_IsRejected()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("all(1)");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.ExpectedBool), Is.True);
        }

        [Test]
        public void IntLiteral_WidensToLongAndDouble()
        {
            Assert.That(FilterTestHost.Compile<TestContext>("long_is(123)").IsValid, Is.True);
            Assert.That(FilterTestHost.Compile<TestContext>("double_is(1)").IsValid, Is.True);
        }

        [Test]
        public void DoubleLiteral_DoesNotNarrowToFloat()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("float_is(1.5)");

            Assert.That(program.IsValid, Is.False);
            Assert.That(HasCode(program, FilterDiagnosticCodes.ArgumentType), Is.True);
            Assert.That(FilterTestHost.Compile<TestContext>("float_is(1.5f)").IsValid, Is.True);
        }

        [Test]
        public void UnsignedLiterals_BindToUnsignedParameters()
        {
            Assert.That(FilterTestHost.Compile<TestContext>("u_int_is(7u)").IsValid, Is.True);
            Assert.That(FilterTestHost.Compile<TestContext>("u_long_is(9ul)").IsValid, Is.True);
        }

        [Test]
        public void NegativeLiteral_IsParsed()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("value_is(-5)");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(-5)), Is.True);
        }

        [Test]
        public void CharAndStringLiterals_Bind()
        {
            Assert.That(FilterTestHost.Compile<TestContext>("char_is('A')").IsValid, Is.True);
            Assert.That(FilterTestHost.Compile<TestContext>("text_is(\"hello\")").IsValid, Is.True);
            Assert.That(FilterTestHost.Compile<TestContext>("text_is(\"he\\\"llo\")").IsValid, Is.True);
        }

        [Test]
        public void HexAndSeparators_AreSupported()
        {
            Assert.That(FilterTestHost.Compile<TestContext>("value_is(0x10)").Evaluate(FilterTestHost.Context(16)), Is.True);
            Assert.That(FilterTestHost.Compile<TestContext>("value_is(1_000)").Evaluate(FilterTestHost.Context(1000)), Is.True);
            Assert.That(FilterTestHost.Compile<TestContext>("value_is(0b1010)").Evaluate(FilterTestHost.Context(10)), Is.True);
        }

        [Test]
        public void ContextIsInjected_WithoutEventKeyword()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("value_is(3)");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(3)), Is.True);
            Assert.That(program.Evaluate(FilterTestHost.Context(4)), Is.False);
        }

        [Test]
        public void InterfaceFunction_IsApplicableToTypedContext()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("interface_based()");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(1)), Is.True);
        }

        [Test]
        public void ContextFreeFunction_IsApplicable()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("universal()");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(1)), Is.True);
        }

        [Test]
        public void FunctionForOtherContext_IsNotApplicable_ButNotAnError()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("other_only()");

            Assert.That(program.IsApplicable, Is.False);
            Assert.That(program.HasErrors, Is.False);
            Assert.That(program.Diagnostics, Is.Empty);
            Assert.That(program.Evaluate(FilterTestHost.Context(1)), Is.False);
        }

        [Test]
        public void FunctionForTestContext_IsNotApplicableToOtherContext()
        {
            FilterProgram<OtherContext> program = FilterTestHost.Compile<OtherContext>("value_is(1)");

            Assert.That(program.IsApplicable, Is.False);
            Assert.That(program.HasErrors, Is.False);
        }

        [Test]
        public void AllAnyNoneNot_HaveExpectedSemantics()
        {
            Assert.That(FilterTestHost.Compile<TestContext>("all()").Evaluate(FilterTestHost.Context(1)), Is.True);
            Assert.That(FilterTestHost.Compile<TestContext>("any()").Evaluate(FilterTestHost.Context(1)), Is.False);
            Assert.That(FilterTestHost.Compile<TestContext>("none()").Evaluate(FilterTestHost.Context(1)), Is.True);
            Assert.That(
                FilterTestHost.Compile<TestContext>("all(always_true(), value_is(1))").Evaluate(FilterTestHost.Context(1)),
                Is.True);
            Assert.That(
                FilterTestHost.Compile<TestContext>("all(always_true(), value_is(2))").Evaluate(FilterTestHost.Context(1)),
                Is.False);
            Assert.That(
                FilterTestHost.Compile<TestContext>("not(always_true())").Evaluate(FilterTestHost.Context(1)),
                Is.False);
            Assert.That(
                FilterTestHost.Compile<TestContext>("all(true, always_true())").Evaluate(FilterTestHost.Context(1)),
                Is.True);
        }
    }
}
