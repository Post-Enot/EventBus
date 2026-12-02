#nullable enable

using PostEnot.Toolkits.EventManagement.Filtering;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace PostEnot.EventBus.Editor.Tests
{
    /// <summary>Подсветка: классы фрагментов и покрытие текста.</summary>
    [TestFixture]
    public class FilterHighlightingTests
    {
        private static FilterHighlightClass ClassOf(IReadOnlyList<FilterHighlightSpan> spans, int index)
            => spans.First(span => (index >= span.Start) && (index < span.Start + span.Length)).HighlightClass;

        [Test]
        public void Empty_ReturnsNoSpans()
        {
            Assert.That(FilterHighlighting.Describe(string.Empty, FilterTestHost.Registry), Is.Empty);
            Assert.That(FilterHighlighting.Describe(null, FilterTestHost.Registry), Is.Empty);
        }

        [Test]
        public void Expression_IsClassified()
        {
            const string Source = "all(always_true(), value_is(3))";
            var spans = FilterHighlighting.Describe(Source, FilterTestHost.Registry);

            Assert.That(ClassOf(spans, Source.IndexOf("all", System.StringComparison.Ordinal)), Is.EqualTo(FilterHighlightClass.Builtin));
            Assert.That(ClassOf(spans, Source.IndexOf("always_true", System.StringComparison.Ordinal)), Is.EqualTo(FilterHighlightClass.Function));
            Assert.That(ClassOf(spans, 3), Is.EqualTo(FilterHighlightClass.Punctuation));
            Assert.That(ClassOf(spans, Source.IndexOf("3", System.StringComparison.Ordinal)), Is.EqualTo(FilterHighlightClass.Literal));
            Assert.That(ClassOf(spans, Source.IndexOf(' ')), Is.EqualTo(FilterHighlightClass.Plain));
        }

        [Test]
        public void UnknownIdentifier_IsUnknown()
        {
            var spans = FilterHighlighting.Describe("nope()", FilterTestHost.Registry);

            Assert.That(ClassOf(spans, 0), Is.EqualTo(FilterHighlightClass.Unknown));
        }

        [Test]
        public void If_IsBuiltin()
        {
            var spans = FilterHighlighting.Describe("if(always_true())", FilterTestHost.Registry);

            Assert.That(ClassOf(spans, 0), Is.EqualTo(FilterHighlightClass.Builtin));
        }

        [Test]
        public void SideEffectFunction_HasOwnHighlightClass()
        {
            var spans = FilterHighlighting.Describe("bump()", FilterTestHost.Registry);

            Assert.That(ClassOf(spans, 0), Is.EqualTo(FilterHighlightClass.SideEffectFunction));
        }

        [Test]
        public void PureFunction_StaysFunction()
        {
            var spans = FilterHighlighting.Describe("always_true()", FilterTestHost.Registry);

            Assert.That(ClassOf(spans, 0), Is.EqualTo(FilterHighlightClass.Function));
        }

        [Test]
        public void NullRegistry_KeepsBuiltinsButNotFunctions()
        {
            var spans = FilterHighlighting.Describe("all(always_true())", null);

            Assert.That(ClassOf(spans, 0), Is.EqualTo(FilterHighlightClass.Builtin));
            Assert.That(ClassOf(spans, 4), Is.EqualTo(FilterHighlightClass.Unknown));
        }

        [Test]
        public void Spans_CoverWholeText()
        {
            const string Source = "all(always_true(), value_is(3))";
            var spans = FilterHighlighting.Describe(Source, FilterTestHost.Registry);

            Assert.That(spans.Sum(span => span.Length), Is.EqualTo(Source.Length));
            Assert.That(spans[0].Start, Is.EqualTo(0));
            Assert.That(spans[spans.Count - 1].Start + spans[spans.Count - 1].Length, Is.EqualTo(Source.Length));
        }

        [Test]
        public void StringLiteral_IsLiteralEvenWithTagsInside()
        {
            const string Source = "text_is(\"<b>x</b>\")";
            var spans = FilterHighlighting.Describe(Source, FilterTestHost.Registry);

            Assert.That(ClassOf(spans, 8), Is.EqualTo(FilterHighlightClass.Literal));
        }
    }
}
