#nullable enable

using PostEnot.Toolkits.EventManagement.Filtering;
using System;
using NUnit.Framework;



namespace PostEnot.EventBus.Editor.Tests
{
    /// <summary>Рантайм и каналы: подписка на событие, вычисление на контексте, отписка.</summary>
    [TestFixture]
    public class FilterRuntimeTests
    {
        [Test]
        public void Tap_DeliversMatchingEvents()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            using var runtime = new FilterRuntime(FilterTestHost.Registry, bus);
            FilterChannel<EventContext<TestEvent>> channel = runtime.Tap<TestEvent>();
            int calls = 0;
            _ = channel.When("event_value_is(5)", () => calls += 1);

            bus.Invoke(new TestEvent(5));

            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void Tap_DoesNotDeliverNonMatchingEvents()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            using var runtime = new FilterRuntime(FilterTestHost.Registry, bus);
            FilterChannel<EventContext<TestEvent>> channel = runtime.Tap<TestEvent>();
            int calls = 0;
            _ = channel.When("event_value_is(5)", () => calls += 1);

            bus.Invoke(new TestEvent(4));

            Assert.That(calls, Is.EqualTo(0));
        }

        [Test]
        public void Tap_PassesScopeToContext()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            using var runtime = new FilterRuntime(FilterTestHost.Registry, bus);
            FilterChannel<EventContext<TestEvent>> channel = runtime.Tap<TestEvent>(new TestWorld { Day = 2 });
            int calls = 0;
            _ = channel.When("event_day_is(2)", () => calls += 1);

            bus.Invoke(new TestEvent(1));

            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void Tap_SupportsComposedFilters()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            using var runtime = new FilterRuntime(FilterTestHost.Registry, bus);
            FilterChannel<EventContext<TestEvent>> channel = runtime.Tap<TestEvent>();
            int calls = 0;
            _ = channel.When("all(event_always_true(), event_value_is(5))", () => calls += 1);

            bus.Invoke(new TestEvent(5));
            bus.Invoke(new TestEvent(6));

            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void SubscriptionDispose_StopsCallback()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            using var runtime = new FilterRuntime(FilterTestHost.Registry, bus);
            FilterChannel<EventContext<TestEvent>> channel = runtime.Tap<TestEvent>();
            int calls = 0;
            IDisposable subscription = channel.When("event_always_true()", () => calls += 1);

            subscription.Dispose();
            bus.Invoke(new TestEvent(1));

            Assert.That(calls, Is.EqualTo(0));
        }

        [Test]
        public void RuntimeDispose_UnsubscribesFromBus()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            var runtime = new FilterRuntime(FilterTestHost.Registry, bus);
            FilterChannel<EventContext<TestEvent>> channel = runtime.Tap<TestEvent>();
            int calls = 0;
            _ = channel.When("event_always_true()", () => calls += 1);

            runtime.Dispose();
            bus.Invoke(new TestEvent(1));

            Assert.That(calls, Is.EqualTo(0));
        }

        [Test]
        public void CreateChannel_DispatchUsesCustomContext()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            using var runtime = new FilterRuntime(FilterTestHost.Registry, bus);
            FilterChannel<TestContext> channel = runtime.CreateChannel<TestContext>();
            int calls = 0;
            _ = channel.When("value_is(7)", () => calls += 1);
            TestContext context = FilterTestHost.Context(7);

            channel.Dispatch(context);

            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void When_AfterDispose_Throws()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            using var runtime = new FilterRuntime(FilterTestHost.Registry, bus);
            FilterChannel<TestContext> channel = runtime.CreateChannel<TestContext>();
            channel.Dispose();

            Assert.Throws<ObjectDisposedException>(() => channel.When("value_is(1)", () => { }));
        }

        [Test]
        public void NotApplicableExpression_IsSilentlyFalse()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            using var runtime = new FilterRuntime(FilterTestHost.Registry, bus);
            FilterChannel<EventContext<TestEvent>> channel = runtime.Tap<TestEvent>();
            int calls = 0;
            _ = channel.When("value_is(5)", () => calls += 1);

            bus.Invoke(new TestEvent(5));

            Assert.That(calls, Is.EqualTo(0), "Функция под другой контекст не должна срабатывать.");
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
