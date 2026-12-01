#nullable enable

using PostEnot.Toolkits.EventManagement;
using PostEnot.Toolkits.EventManagement.Filtering;
using System;
using NUnit.Framework;

namespace PostEnot.EventBus.Editor.Tests
{
    /// <summary>Рантайм фильтров: перехват событий, контекст, кэш, буфер последних событий, отписка.</summary>
    [TestFixture]
    public class FilterRuntimeTests
    {
        [Test]
        public void AddTap_Generic_DeliversEvent()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            using var runtime = new FilterRuntime(FilterTestHost.Registry, bus);
            bool received = false;
            FilterContext context = default;
            runtime.EventReceived += value =>
            {
                received = true;
                context = value;
            };

            runtime.AddTap<TestEvent>();
            bus.Invoke(new TestEvent(5));

            Assert.That(received, Is.True);
            Assert.That(context.EventType, Is.EqualTo(typeof(TestEvent)));
            Assert.That(context.TryGetPayload<TestEvent>(out TestEvent payload), Is.True);
            Assert.That(payload.Value, Is.EqualTo(5));
        }

        [Test]
        public void AddTap_ByType_DeliversEvent()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            using var runtime = new FilterRuntime(FilterTestHost.Registry, bus);
            int calls = 0;
            runtime.EventReceived += _ => calls += 1;

            runtime.AddTap(typeof(TestEvent));
            bus.Invoke(new TestEvent(1));

            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void AddTapsFromAssembly_DeliversAllMarkedEvents()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            using var runtime = new FilterRuntime(FilterTestHost.Registry, bus);
            int calls = 0;
            runtime.EventReceived += _ => calls += 1;

            runtime.AddTapsFromAssembly(typeof(FilterRuntimeTests).Assembly);
            bus.Invoke(new TestEvent(1));
            bus.Invoke(new OtherTestEvent("x"));

            Assert.That(calls, Is.EqualTo(2));
        }

        [Test]
        public void Compile_IsCachedBySourceText()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            using var runtime = new FilterRuntime(FilterTestHost.Registry, bus);

            FilterProgram first = runtime.Compile("always_true()");
            FilterProgram second = runtime.Compile("always_true()");

            Assert.That(ReferenceEquals(first, second), Is.True);
        }

        [Test]
        public void Evaluate_UsesRegistry()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            using var runtime = new FilterRuntime(FilterTestHost.Registry, bus);
            FilterContext context = FilterContext.FromEvent(typeof(TestEvent), new TestEvent(3));

            Assert.That(runtime.Evaluate("value_is(3)", context), Is.True);
            Assert.That(runtime.Evaluate("value_is(4)", context), Is.False);
        }

        [Test]
        public void Scope_IsPassedToContext()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            using var runtime = new FilterRuntime(FilterTestHost.Registry, bus, new TestScope { Day = 3 });
            bool matched = false;
            runtime.EventReceived += context => matched = runtime.Evaluate("day_is(3)", context);

            runtime.AddTap<TestEvent>();
            bus.Invoke(new TestEvent(1));

            Assert.That(matched, Is.True);
        }

        [Test]
        public void RecentEvents_AreTrimmed()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            using var runtime = new FilterRuntime(FilterTestHost.Registry, bus);
            runtime.AddTap<TestEvent>();

            for (int i = 0; i < FilterRuntime.RecentEventsCapacity + 8; i += 1)
            {
                bus.Invoke(new TestEvent(i));
            }

            Assert.That(runtime.RecentEvents.Count, Is.EqualTo(FilterRuntime.RecentEventsCapacity));
            Assert.That(runtime.RecentEvents[runtime.RecentEvents.Count - 1].TryGetPayload<TestEvent>(out TestEvent last), Is.True);
            Assert.That(last.Value, Is.EqualTo(FilterRuntime.RecentEventsCapacity + 7));
        }

        [Test]
        public void Dispose_StopsDelivery()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            var runtime = new FilterRuntime(FilterTestHost.Registry, bus);
            int calls = 0;
            runtime.EventReceived += _ => calls += 1;
            runtime.AddTap<TestEvent>();

            runtime.Dispose();
            bus.Invoke(new TestEvent(1));

            Assert.That(calls, Is.EqualTo(0));
        }

        [Test]
        public void NullArguments_Throw()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();

            Assert.Throws<ArgumentNullException>(() => new FilterRuntime(null!, bus));
            Assert.Throws<ArgumentNullException>(() => new FilterRuntime(FilterTestHost.Registry, null!));
        }
    }
}
