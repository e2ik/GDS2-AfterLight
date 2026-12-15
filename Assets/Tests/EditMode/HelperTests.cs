using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class HelperTests
{
    class FakeService { public int Id; }

    [Test]
    public void StepFiresOnFirstNonDefault()
    {
        FakeService bound = null;
        var svc = new FakeService();
        int calls = 0;
        bool fired = ServiceRebind.Step(ref bound, () => svc, _ => calls++);
        Assert.IsTrue(fired);
        Assert.AreEqual(1, calls);
        Assert.AreSame(svc, bound);
    }

    [Test]
    public void StepSkipsWhenUnchanged()
    {
        var svc = new FakeService();
        FakeService bound = svc;
        int calls = 0;
        bool fired = ServiceRebind.Step(ref bound, () => svc, _ => calls++);
        Assert.IsFalse(fired);
        Assert.AreEqual(0, calls);
    }

    [Test]
    public void StepRefiresOnSwap()
    {
        var a = new FakeService();
        var b = new FakeService();
        FakeService bound = a;
        var seen = new List<FakeService>();
        ServiceRebind.Step(ref bound, () => a, seen.Add);
        ServiceRebind.Step(ref bound, () => b, seen.Add);
        ServiceRebind.Step(ref bound, () => b, seen.Add);
        Assert.AreEqual(1, seen.Count);
        Assert.AreSame(b, seen[0]);
    }

    [Test]
    public void CanvasFadeInstantSetsTarget()
    {
        var go = new GameObject("fade");
        try
        {
            var group = go.AddComponent<CanvasGroup>();
            group.alpha = 0.2f;
            IEnumerator e = CanvasFader.Fade(group, 1f, 0f);
            e.MoveNext();
            Assert.AreEqual(1f, group.alpha);
            Assert.IsFalse(e.MoveNext());
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }
}