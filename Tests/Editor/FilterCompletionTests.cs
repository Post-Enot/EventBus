#nullable enable

using PostEnot.Toolkits.EventManagement.Filtering;
using PostEnot.Toolkits.EventManagement.Filtering.Editor;
using System;
using System.Linq;
using NUnit.Framework;

namespace PostEnot.EventBus.Editor.Tests
{
    /// <summary>Автодополнение и справка по каретке — чистая логика без UIElements.</summary>
    [TestFixture]
    public class FilterCompletionTests
    {
        private static FilterCompletionResult Compute(string text, int caret, Type? contextType = null)
            => FilterCompletion.Compute(text, caret, FilterTestHost.Registry, contextType);

        private static FilterCompletionItem? Find(FilterCompletionResult result, string name)
            => result.Items.Cast<FilterCompletionItem?>().FirstOrDefault(item => item?.Name == name);

        [Test]
        public void WordRange_IsWordBeforeCaret()
        {
            FilterCompletionResult result = Compute("value", 5);

            Assert.That(result.ReplaceStart, Is.EqualTo(0));
            Assert.That(result.ReplaceLength, Is.EqualTo(5));
        }

        [Test]
        public void WordRange_StartsAfterSeparator()
        {
            FilterCompletionResult result = Compute("all(val", 7);

            Assert.That(result.ReplaceStart, Is.EqualTo(4));
            Assert.That(result.ReplaceLength, Is.EqualTo(3));
        }

        [Test]
        public void Prefix_SuggestsFunction()
        {
            FilterCompletionResult result = Compute("val", 3);

            Assert.That(result.HasItems, Is.True);
            Assert.That(result.Items[0].Name, Is.EqualTo("value_is"));
        }

        [Test]
        public void Builtins_AreSuggested()
        {
            FilterCompletionResult result = Compute("al", 2);

            Assert.That(result.Items[0].Name, Is.EqualTo("all"));
        }

        [Test]
        public void If_IsSuggested()
        {
            FilterCompletionResult result = Compute("i", 1);

            Assert.That(result.Items[0].Name, Is.EqualTo("if"));
        }

        [Test]
        public void Literals_AreSuggested()
        {
            FilterCompletionResult result = Compute("tru", 3);

            Assert.That(Find(result, "true"), Is.Not.Null);
        }

        [Test]
        public void Context_FiltersFunctions()
        {
            FilterCompletionResult forTest = Compute("other_only", 10, typeof(TestContext));
            FilterCompletionResult forOther = Compute("other_only", 10, typeof(OtherContext));

            Assert.That(Find(forTest, "other_only"), Is.Null);
            Assert.That(Find(forOther, "other_only"), Is.Not.Null);
        }

        [Test]
        public void EmptyWord_ReturnsLimitedCandidates()
        {
            FilterCompletionResult result = Compute("all(", 4);

            Assert.That(result.ReplaceLength, Is.EqualTo(0));
            Assert.That(result.Items.Count, Is.LessThanOrEqualTo(8));
            Assert.That(result.Items.Count, Is.GreaterThan(0));
        }

        [Test]
        public void Apply_Function_InsertsOpenParenthesis()
        {
            FilterCompletionResult result = Compute("val", 3);
            FilterCompletionItem item = Find(result, "value_is")!.Value;

            FilterCompletionApply applied = FilterCompletion.Apply("val", result, item);

            Assert.That(applied.Text, Is.EqualTo("value_is("));
            Assert.That(applied.Caret, Is.EqualTo(9));
        }

        [Test]
        public void Apply_ZeroArgumentFunction_InsertsBrackets()
        {
            FilterCompletionResult result = Compute("always_tr", 9);
            FilterCompletionItem item = Find(result, "always_true")!.Value;

            FilterCompletionApply applied = FilterCompletion.Apply("always_tr", result, item);

            Assert.That(applied.Text, Is.EqualTo("always_true()"));
        }

        [Test]
        public void Apply_Literal_InsertsWithoutBrackets()
        {
            FilterCompletionResult result = Compute("tru", 3);
            FilterCompletionItem item = Find(result, "true")!.Value;

            FilterCompletionApply applied = FilterCompletion.Apply("tru", result, item);

            Assert.That(applied.Text, Is.EqualTo("true"));
        }

        [Test]
        public void Apply_ReplacesOnlyTheWord()
        {
            const string Source = "all(val, x)";
            FilterCompletionResult result = Compute(Source, 7);
            FilterCompletionItem item = Find(result, "value_is")!.Value;

            FilterCompletionApply applied = FilterCompletion.Apply(Source, result, item);

            Assert.That(applied.Text, Is.EqualTo("all(value_is(, x)"));
        }

        [Test]
        public void SignatureAt_FunctionUnderCaret()
        {
            string? signature = FilterCompletion.SignatureAt("value_is", 8, FilterTestHost.Registry);

            Assert.That(signature, Is.Not.Null);
            Assert.That(signature, Does.Contain("value_is"));
            Assert.That(signature, Does.Contain("Int32"));
        }

        [Test]
        public void SignatureAt_AfterOpenParenthesis()
        {
            string? signature = FilterCompletion.SignatureAt("all(", 4, FilterTestHost.Registry);

            Assert.That(signature, Does.Contain("all"));
        }

        [Test]
        public void SignatureAt_Builtin()
        {
            string? signature = FilterCompletion.SignatureAt("not(", 4, FilterTestHost.Registry);

            Assert.That(signature, Does.Contain("not"));
        }

        [Test]
        public void SignatureAt_If()
        {
            string? signature = FilterCompletion.SignatureAt("if(", 3, FilterTestHost.Registry);

            Assert.That(signature, Does.Contain("if"));
            Assert.That(signature, Does.Contain("branch"));
        }

        [Test]
        public void SignatureAt_SideEffectFunction_IsMarked()
        {
            string? signature = FilterCompletion.SignatureAt("bump", 4, FilterTestHost.Registry);

            Assert.That(signature, Does.Contain("bump"));
            Assert.That(signature, Does.Contain("side effects"));
        }

        [Test]
        public void SignatureAt_PureFunction_IsNotMarked()
        {
            string? signature = FilterCompletion.SignatureAt("always_true", 11, FilterTestHost.Registry);

            Assert.That(signature, Does.Not.Contain("side effects"));
        }

        [Test]
        public void SignatureAt_Unknown_ReturnsNull()
        {
            Assert.That(FilterCompletion.SignatureAt("nope", 4, FilterTestHost.Registry), Is.Null);
            Assert.That(FilterCompletion.SignatureAt(string.Empty, 0, FilterTestHost.Registry), Is.Null);
        }
    }
}
