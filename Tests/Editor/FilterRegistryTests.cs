#nullable enable

using PostEnot.Toolkits.EventManagement.Filtering;
using System.Linq;
using NUnit.Framework;

namespace PostEnot.EventBus.Editor.Tests
{
    /// <summary>Сканирование сборки: что регистрируется, что отбраковывается и почему.</summary>
    [TestFixture]
    public class FilterRegistryTests
    {
        private static FilterRegistry Registry => FilterTestHost.Registry;

        [Test]
        public void Scan_FindsPublicStaticFunctions()
        {
            Assert.That(Registry.GetMethods("always_true"), Is.Not.Empty);
            Assert.That(Registry.GetMethods("value_is"), Has.Count.EqualTo(1));
            Assert.That(Registry.GetMethods("day_is"), Has.Count.EqualTo(1));
        }

        [Test]
        public void Scan_ReportsNonPublicFunction()
        {
            Assert.That(
                Registry.ScanDiagnostics.Any(diagnostic => diagnostic.Message.Contains("PrivateFunction")),
                Is.True);
        }

        [Test]
        public void Scan_ReportsWrongReturnType()
        {
            Assert.That(
                Registry.ScanDiagnostics.Any(diagnostic => diagnostic.Message.Contains("WrongReturnType")),
                Is.True);
        }

        [Test]
        public void Scan_ReportsMissingContext()
        {
            Assert.That(
                Registry.ScanDiagnostics.Any(diagnostic => diagnostic.Message.Contains("NoContext")),
                Is.True);
        }

        [Test]
        public void Scan_ReportsGenericFunction()
        {
            Assert.That(
                Registry.ScanDiagnostics.Any(diagnostic => diagnostic.Message.Contains("Generic")),
                Is.True);
        }

        [Test]
        public void Scan_ReportsRefParameter()
        {
            Assert.That(
                Registry.ScanDiagnostics.Any(diagnostic => diagnostic.Message.Contains("RefParameter")),
                Is.True);
        }

        [Test]
        public void Scan_ReportsDuplicateNameAndArity()
        {
            Assert.That(
                Registry.ScanDiagnostics.Any(
                    diagnostic => diagnostic.Code == FilterDiagnosticCodes.DuplicateFunction
                        && diagnostic.Message.Contains("dup")),
                Is.True);
        }

        [Test]
        public void ScanDiagnostics_AreErrorsWithCodes()
        {
            Assert.That(Registry.ScanDiagnostics, Is.Not.Empty);
            Assert.That(Registry.ScanDiagnostics.All(diagnostic => diagnostic.Code.Length > 0), Is.True);
        }

        [Test]
        public void MethodInfo_ExposesDescriptionAndSignature()
        {
            FilterMethodInfo info = Registry.GetMethods("always_true")[0];

            Assert.That(info.Description, Is.EqualTo("Всегда истина"));
            Assert.That(info.Signature, Is.EqualTo("always_true()"));
            Assert.That(info.ParameterTypes, Is.Empty);
        }

        [Test]
        public void MethodInfo_ExposesParameterTypes()
        {
            FilterMethodInfo info = Registry.GetMethods("value_is")[0];

            Assert.That(info.ParameterTypes.Count, Is.EqualTo(1));
            Assert.That(info.ParameterTypes[0], Is.EqualTo(typeof(int)));
        }

        [Test]
        public void EventTypes_AreRegisteredWithAllNames()
        {
            Assert.That(Registry.GetEventTypes("Test/Event"), Has.Count.EqualTo(1));
            Assert.That(Registry.GetEventTypes("TestEvent"), Has.Count.EqualTo(1));
            Assert.That(Registry.GetEventTypes("test/event"), Has.Count.EqualTo(1), "Имена ищутся без учёта регистра.");
            Assert.That(Registry.GetEventName(typeof(TestEvent)), Is.EqualTo("Test/Event"));
        }

        [TestCase("IsBook", "is_book")]
        [TestCase("InHands", "in_hands")]
        [TestCase("IsUIItem", "is_ui_item")]
        [TestCase("HasTag2", "has_tag2")]
        [TestCase("DayIs", "day_is")]
        public void SnakeCase_ConvertsMethodNames(string source, string expected)
        {
            Assert.That(FilterNaming.ToSnakeCase(source), Is.EqualTo(expected));
        }
    }
}
