#nullable enable

using PostEnot.Toolkits.EventManagement.Filtering;
using System;
using System.Linq;
using NUnit.Framework;

namespace PostEnot.EventBus.Editor.Tests
{
    /// <summary>Сканирование сборки: что регистрируется, что отбраковывается и почему.</summary>
    [TestFixture]
    public class FilterRegistryTests
    {
        private static FilterRegistry Registry => FilterTestHost.Registry;

        private static bool HasDiagnostic(string fragment)
            => Registry.ScanDiagnostics.Any(diagnostic => diagnostic.Message.Contains(fragment));

        [Test]
        public void Scan_FindsPublicStaticFunctions()
        {
            Assert.That(Registry.GetMethods("always_true"), Is.Not.Empty);
            Assert.That(Registry.GetMethods("value_is"), Has.Count.EqualTo(1));
            Assert.That(Registry.GetMethods("day_is"), Has.Count.EqualTo(1));
        }

        [Test]
        public void Scan_ReportsNonPublicFunction() => Assert.That(HasDiagnostic("PrivateFunction"), Is.True);

        [Test]
        public void Scan_AcceptsIntReturnType()
            => Assert.That(Registry.GetMethods("int_value"), Is.Not.Empty);

        [Test]
        public void Scan_ReportsUnsupportedReturnType()
            => Assert.That(HasDiagnostic("UnsupportedReturnType"), Is.True);

        [Test]
        public void Scan_ReportsTooManyParameters()
            => Assert.That(HasDiagnostic("TooManyParameters"), Is.True);

        [Test]
        public void Scan_ReportsGenericFunction() => Assert.That(HasDiagnostic("Generic"), Is.True);

        [Test]
        public void Scan_ReportsRefParameter() => Assert.That(HasDiagnostic("RefParameter"), Is.True);

        [Test]
        public void Scan_ReportsEnumParameter() => Assert.That(HasDiagnostic("EnumParameter"), Is.True);

        [Test]
        public void Scan_ReportsDuplicateNameAndArity()
        {
            Assert.That(
                Registry.ScanDiagnostics.Any(
                    diagnostic => (diagnostic.Code == FilterDiagnosticCodes.DuplicateFunction)
                        && diagnostic.Message.Contains("dup")),
                Is.True);
        }

        [Test]
        public void MethodInfo_ExposesContextType()
        {
            Assert.That(Registry.GetMethods("value_is")[0].ContextType, Is.EqualTo(typeof(TestContext)));
            Assert.That(Registry.GetMethods("universal")[0].ContextType, Is.Null);
            Assert.That(Registry.GetMethods("interface_based")[0].ContextType, Is.EqualTo(typeof(IFilterContext)));
        }

        [Test]
        public void MethodInfo_ExposesParameterTypes()
        {
            FilterMethodInfo info = Registry.GetMethods("value_is")[0];

            Assert.That(info.ParameterTypes.Count, Is.EqualTo(1));
            Assert.That(info.ParameterTypes[0], Is.EqualTo(typeof(int)));
        }

        [Test]
        public void MethodInfo_SignatureShowsContext()
        {
            FilterMethodInfo info = Registry.GetMethods("value_is")[0];

            Assert.That(info.SignatureWithContext, Does.Contain("TestContext"));
            Assert.That(info.SignatureWithContext, Does.Contain("Int32"));
        }

        [Test]
        public void MethodInfo_ExposesDescription()
        {
            Assert.That(Registry.GetMethods("always_true")[0].Description, Is.EqualTo("Всегда истина"));
        }

        [Test]
        public void FunctionNames_ContainRegisteredNames()
        {
            Assert.That(Registry.FunctionNames, Does.Contain("always_true"));
            Assert.That(Registry.FunctionNames, Does.Contain("day_is"));
        }

        [Test]
        public void EventNames_AreRegistered()
        {
            Assert.That(Registry.GetEventName(typeof(TestEvent)), Is.EqualTo("Test/Event"));
            Assert.That(Registry.EventTypes, Does.Contain(typeof(OtherTestEvent)));
        }

        [Test]
        public void NullAssembly_Throws()
        {
            var registry = new FilterRegistry();

            Assert.Throws<ArgumentNullException>(() => registry.Scan(null!));
            Assert.Throws<ArgumentNullException>(() => registry.AddEventTypes(null!));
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
