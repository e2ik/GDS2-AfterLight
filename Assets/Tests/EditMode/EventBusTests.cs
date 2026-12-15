using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public struct FakeDamageEvent
{
    public int Amount;
}

public class EventBusTests
{
    private EventBus _bus;

    [SetUp]
    public void SetUp()
    {
        _bus = new EventBus();
    }

    [Test]
    public void PublishReachesSubscriber()
    {
        int received = 0;
        _bus.Subscribe<FakeDamageEvent>(e => received += e.Amount);
        _bus.Publish(new FakeDamageEvent { Amount = 7 });
        Assert.AreEqual(7, received);
    }

    [Test]
    public void DuplicateSubscribeIgnored()
    {
        int calls = 0;
        void Handler(FakeDamageEvent e) { calls++; }
        _bus.Subscribe<FakeDamageEvent>(Handler);
        _bus.Subscribe<FakeDamageEvent>(Handler);
        _bus.Publish(new FakeDamageEvent());
        Assert.AreEqual(1, calls);
    }

    [Test]
    public void UnsubscribeStopsDelivery()
    {
        int calls = 0;
        void Handler(FakeDamageEvent e) { calls++; }
        _bus.Subscribe<FakeDamageEvent>(Handler);
        _bus.Unsubscribe<FakeDamageEvent>(Handler);
        _bus.Publish(new FakeDamageEvent());
        Assert.AreEqual(0, calls);
    }

    [Test]
    public void UnsubscribeUnknownIsNoOp()
    {
        _bus.Unsubscribe<FakeDamageEvent>(e => { });
        _bus.Publish(new FakeDamageEvent()); // must not throw
    }

    [Test]
    public void ThrowingHandlerDoesNotBlockOthers()
    {
        int received = 0;
        _bus.Subscribe<FakeDamageEvent>(e => throw new InvalidOperationException("boom"));
        _bus.Subscribe<FakeDamageEvent>(e => received += e.Amount);
        LogAssert.Expect(LogType.Exception, "InvalidOperationException: boom");
        _bus.Publish(new FakeDamageEvent { Amount = 3 });
        Assert.AreEqual(3, received);
    }

    [Test]
    public void ClearRemovesAllHandlers()
    {
        int calls = 0;
        _bus.Subscribe<FakeDamageEvent>(e => calls++);
        _bus.Clear();
        _bus.Publish(new FakeDamageEvent());
        Assert.AreEqual(0, calls);
    }

    [Test]
    public void PublishWithNoSubscribersIsNoOp()
    {
        _bus.Publish(new FakeDamageEvent()); // must not throw
    }
}