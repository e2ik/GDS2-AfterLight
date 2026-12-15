using System;
using System.Collections.Generic;
using NUnit.Framework;

public interface IFakeService
{
    int Value { get; }
}

public sealed class FakeServiceA : IFakeService
{
    public int Value => 1;
}

public sealed class FakeServiceB : IFakeService
{
    public int Value => 2;
}

public class ServicesTests
{
    [SetUp]
    public void SetUp()
    {
        Services.Reset();
    }

    [TearDown]
    public void TearDown()
    {
        Services.Reset();
    }

    [Test]
    public void RegisterThenGetReturnsInstance()
    {
        var a = new FakeServiceA();
        Services.Register<IFakeService>(a);
        Assert.AreSame(a, Services.Get<IFakeService>());
        Assert.IsTrue(Services.TryGet<IFakeService>(out var got));
        Assert.AreSame(a, got);
    }

    [Test]
    public void GetThrowsWhenNotRegistered()
    {
        Assert.Throws<InvalidOperationException>(() => Services.Get<IFakeService>());
        Assert.IsFalse(Services.TryGet<IFakeService>(out _));
    }

    [Test]
    public void RegisterNullThrows()
    {
        Assert.Throws<ArgumentNullException>(() => Services.Register<IFakeService>(null));
    }

    [Test]
    public void UnregisterClearsSlot()
    {
        Services.Register<IFakeService>(new FakeServiceA());
        Services.Unregister<IFakeService>();
        Assert.IsFalse(Services.TryGet<IFakeService>(out _));
    }

    [Test]
    public void UnregisterExpectedOnlyClearsSameInstance()
    {
        var a = new FakeServiceA();
        var b = new FakeServiceB();
        Services.Register<IFakeService>(a);
        Services.Register<IFakeService>(b);
        Services.Unregister<IFakeService>(a); // stale instance must not clear b
        Assert.AreSame(b, Services.Get<IFakeService>());
        Services.Unregister<IFakeService>(b);
        Assert.IsFalse(Services.TryGet<IFakeService>(out _));
    }

    [Test]
    public void DuplicateRegisterSwapsAndLogs()
    {
        var a = new FakeServiceA();
        var b = new FakeServiceB();
        Services.Register<IFakeService>(a);
        Services.Register<IFakeService>(b);
        Assert.AreSame(b, Services.Get<IFakeService>());
        var log = Services.GetSwapLog();
        Assert.AreEqual(1, log.Count);
        StringAssert.Contains("FakeServiceA -> FakeServiceB", log[0]);
    }

    [Test]
    public void ReRegisterSameInstanceDoesNotLog()
    {
        var a = new FakeServiceA();
        Services.Register<IFakeService>(a);
        Services.Register<IFakeService>(a);
        Assert.AreEqual(0, Services.GetSwapLog().Count);
    }

    [Test]
    public void ResetClearsEverything()
    {
        Services.Register<IFakeService>(new FakeServiceA());
        Services.Reset();
        Assert.IsFalse(Services.TryGet<IFakeService>(out _));
        Assert.AreEqual(0, Services.GetSnapshot().Count);
        Assert.AreEqual(0, Services.GetSwapLog().Count);
    }

    [Test]
    public void RegistryVersionBumpsOnChanges()
    {
        int v0 = Services.RegistryVersion;
        Services.Register<IFakeService>(new FakeServiceA());
        Assert.Greater(Services.RegistryVersion, v0);
        int v1 = Services.RegistryVersion;
        Services.Unregister<IFakeService>();
        Assert.Greater(Services.RegistryVersion, v1);
    }

    [Test]
    public void SnapshotListsRegisteredTypes()
    {
        Services.Register<IFakeService>(new FakeServiceA());
        var snap = Services.GetSnapshot();
        Assert.AreEqual(1, snap.Count);
        Assert.AreEqual(typeof(IFakeService), snap[0].ServiceType);
    }
}