#nullable enable

using PostEnot.Toolkits.EventManagement.Filtering;
using System.Linq;
using NUnit.Framework;

namespace PostEnot.EventBus.Editor.Tests
{
    /// <summary>Встроенная спецформа <c>if</c>: ветки, сведение типов и ленивость.</summary>
    [TestFixture]
    public class FilterIfTests
    {
        [SetUp]
        public void SetUp() => TestFilters.RecordCount = 0;

        private static string Messages(FilterProgram<TestContext> program)
            => string.Join(" | ", program.Diagnostics.Select(diagnostic => diagnostic.Message));

        [Test]
        public void IfWithoutElse_ReturnsAction()
        {
            Assert.That(FilterTestHost.Pass("if(always_true(), always_true())", FilterTestHost.Context(1)), Is.True);
            Assert.That(FilterTestHost.Pass("if(always_false(), always_true())", FilterTestHost.Context(1)), Is.False);
            Assert.That(FilterTestHost.Pass("if(always_true(), always_false())", FilterTestHost.Context(1)), Is.False);
        }

        [Test]
        public void If_ReturnsValueOfTakenBranch()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>(
                "value_is(if(always_true(), three(), int_forty_two()))");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(3)), Is.True);
            Assert.That(program.Evaluate(FilterTestHost.Context(42)), Is.False);
        }

        [Test]
        public void If_ReturnsElseValue()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>(
                "value_is(if(always_false(), three(), int_forty_two()))");

            Assert.That(program.IsValid, Is.True, Messages(program));
            Assert.That(program.Evaluate(FilterTestHost.Context(42)), Is.True);
            Assert.That(program.Evaluate(FilterTestHost.Context(3)), Is.False);
        }

        [Test]
        public void If_WidensBranchesToCommonType()
        {
            Assert.That(
                FilterTestHost.Compile<TestContext>("double_positive(if(always_true(), three(), double_value()))").IsValid,
                Is.True);
            Assert.That(FilterTestHost.Pass("double_positive(if(always_true(), three(), double_value()))", FilterTestHost.Context(1)), Is.True);
            Assert.That(FilterTestHost.Pass("double_positive(if(always_false(), three(), double_value()))", FilterTestHost.Context(1)), Is.True);
        }

        [Test]
        public void If_EvaluatesOnlyTakenBranch()
        {
            Assert.That(FilterTestHost.Pass("if(always_false(), record())", FilterTestHost.Context(1)), Is.False);
            Assert.That(TestFilters.RecordCount, Is.Zero, "The false branch must not be evaluated.");

            Assert.That(FilterTestHost.Pass("if(always_true(), record())", FilterTestHost.Context(1)), Is.True);
            Assert.That(TestFilters.RecordCount, Is.EqualTo(1));
        }

        [Test]
        public void If_BrokenBranch_FailsClosed()
        {
            Assert.That(FilterTestHost.Pass("if(always_true(), throws())", FilterTestHost.Context(1)), Is.False);
        }

        [Test]
        public void If_CanBeNestedInArguments()
        {
            Assert.That(FilterTestHost.Pass("gate(if(always_true(), always_true(), always_false()))", FilterTestHost.Context(1)), Is.True);
            Assert.That(FilterTestHost.Pass("gate(if(always_false(), always_true(), always_false()))", FilterTestHost.Context(1)), Is.False);
        }

        [Test]
        public void If_RejectsNonBooleanCondition()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("if(three(), always_true())");

            Assert.That(program.IsValid, Is.False);
            Assert.That(program.Diagnostics.Any(d => d.Code == FilterDiagnosticCodes.ExpectedBool), Is.True);
        }

        [Test]
        public void If_RejectsWrongArity()
        {
            FilterProgram<TestContext> empty = FilterTestHost.Compile<TestContext>("if()");
            FilterProgram<TestContext> tooMany = FilterTestHost.Compile<TestContext>(
                "if(always_true(), always_true(), always_true(), always_true())");

            Assert.That(empty.Diagnostics.Any(d => d.Code == FilterDiagnosticCodes.ArityMismatch), Is.True);
            Assert.That(tooMany.Diagnostics.Any(d => d.Code == FilterDiagnosticCodes.ArityMismatch), Is.True);
        }

        [Test]
        public void IfWithoutElse_RejectsValueAction()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>("if(always_true(), three())");

            Assert.That(program.IsValid, Is.False);
            Assert.That(program.Diagnostics.Any(d => d.Code == FilterDiagnosticCodes.ExpectedBool), Is.True);
            Assert.That(Messages(program), Does.Contain("else"));
        }

        [Test]
        public void If_RejectsIncompatibleBranches()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>(
                "if(always_true(), three(), name())");

            Assert.That(program.IsValid, Is.False);
            Assert.That(program.Diagnostics.Any(d => d.Code == FilterDiagnosticCodes.ArgumentType), Is.True);
        }

        [Test]
        public void If_ValueAtRoot_IsRejected()
        {
            FilterProgram<TestContext> program = FilterTestHost.Compile<TestContext>(
                "if(always_true(), three(), int_forty_two())");

            Assert.That(program.IsValid, Is.False);
            Assert.That(program.Diagnostics.Any(d => d.Code == FilterDiagnosticCodes.ExpectedBool), Is.True);
        }

        [Test]
        public void Validator_MatchesBinder()
        {
            var valid = FilterCompiler.Validate("if(always_true(), always_true())", FilterTestHost.Registry);
            var badCondition = FilterCompiler.Validate("if(three(), always_true())", FilterTestHost.Registry);
            var badBranches = FilterCompiler.Validate("if(always_true(), three(), name())", FilterTestHost.Registry);
            var valueAtRoot = FilterCompiler.Validate("if(always_true(), three(), int_forty_two())", FilterTestHost.Registry);

            Assert.That(valid.Any(d => d.IsError), Is.False);
            Assert.That(badCondition.Any(d => d.Code == FilterDiagnosticCodes.ExpectedBool), Is.True);
            Assert.That(badBranches.Any(d => d.Code == FilterDiagnosticCodes.ArgumentType), Is.True);
            Assert.That(valueAtRoot.Any(d => d.Code == FilterDiagnosticCodes.ExpectedBool), Is.True);
        }

        [Test]
        public void Validator_AcceptsNestedValueIf()
        {
            var diagnostics = FilterCompiler.Validate(
                "value_is(if(always_true(), three(), int_forty_two()))",
                FilterTestHost.Registry);

            Assert.That(diagnostics.Any(d => d.IsError), Is.False);
        }
    }
}
