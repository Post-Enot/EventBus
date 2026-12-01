#nullable enable

using PostEnot.Toolkits.EventManagement;
using System;
using System.Reflection;
using NUnit.Framework;

namespace PostEnot.EventBus.Editor.Tests
{
    /// <summary>Подписка с контекстом: payload доходит до колбэка, отписка работает, обёртка наследует поведение.</summary>
    [TestFixture]
    public class TypedEventContextTests
    {
        [Test]
        public void Register_DeliversTypeAndPayload()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            var reference = new TypedEvent<TestEvent>();
            Type? receivedType = null;
            object? receivedPayload = null;
            EventContextCallback callback = (type, payload) =>
            {
                receivedType = type;
                receivedPayload = payload;
            };

            reference.Register(bus, callback);
            bus.Invoke(new TestEvent(7));

            Assert.That(receivedType, Is.EqualTo(typeof(TestEvent)));
            Assert.That(receivedPayload, Is.TypeOf<TestEvent>());
            Assert.That(((TestEvent)receivedPayload!).Value, Is.EqualTo(7));
        }

        [Test]
        public void Unregister_StopsDelivery()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            var reference = new TypedEvent<TestEvent>();
            int calls = 0;
            EventContextCallback callback = (_, _) => calls += 1;

            reference.Register(bus, callback);
            bus.Invoke(new TestEvent(1));
            bool removed = reference.Unregister(bus, callback);
            bus.Invoke(new TestEvent(2));

            Assert.That(removed, Is.True);
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void Register_Twice_DoesNotDuplicateDelivery()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            var reference = new TypedEvent<TestEvent>();
            int calls = 0;
            EventContextCallback callback = (_, _) => calls += 1;

            reference.Register(bus, callback);
            reference.Register(bus, callback);
            bus.Invoke(new TestEvent(1));

            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public void OtherEventType_IsNotDelivered()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            var reference = new TypedEvent<TestEvent>();
            int calls = 0;
            EventContextCallback callback = (_, _) => calls += 1;

            reference.Register(bus, callback);
            bus.Invoke(new OtherTestEvent("x"));

            Assert.That(calls, Is.EqualTo(0));
        }

        [Test]
        public void Wrapper_DeliversContextAndExposesType()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            var wrapper = new TypedEvent();
            SetSource(wrapper, new TypedEvent<TestEvent>());
            object? receivedPayload = null;
            EventContextCallback callback = (_, payload) => receivedPayload = payload;

            wrapper.Register(bus, callback);
            bus.Invoke(new TestEvent(9));

            Assert.That(wrapper.IsConfigured, Is.True);
            Assert.That(wrapper.SupportsContext, Is.True);
            Assert.That(wrapper.EventType, Is.EqualTo(typeof(TestEvent)));
            Assert.That(receivedPayload, Is.TypeOf<TestEvent>());
        }

        [Test]
        public void UnconfiguredWrapper_DoesNothing()
        {
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();
            var wrapper = new TypedEvent();
            bool called = false;
            EventContextCallback callback = (_, _) => called = true;

            wrapper.Register(bus, callback);
            bus.Invoke(new TestEvent(1));

            Assert.That(called, Is.False);
            Assert.That(wrapper.EventType, Is.Null);
            Assert.That(wrapper.SupportsContext, Is.False);
        }

        [Test]
        public void NullArguments_Throw()
        {
            var reference = new TypedEvent<TestEvent>();
            var bus = new PostEnot.Toolkits.EventManagement.EventBus();

            Assert.Throws<ArgumentNullException>(() => reference.Register(null!, (EventContextCallback)((_, _) => { })));
            Assert.Throws<ArgumentNullException>(() => reference.Register(bus, (EventContextCallback)null!));
        }

        private static void SetSource(TypedEvent wrapper, ITypedEvent source)
        {
            FieldInfo? field = typeof(TypedEvent).GetField(
                "source",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field!.SetValue(wrapper, source);
        }
    }
}
