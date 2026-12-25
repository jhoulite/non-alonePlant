using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Slice
{
    public class PlayTests
    {
        static IEnumerator Inner(List<string> log) { log.Add("inner 1"); yield return null; log.Add("inner 2"); }
        static IEnumerator Outer(List<string> log) { log.Add("outer 1"); yield return Inner(log); log.Add("outer 2"); yield return null; log.Add("outer 3"); }

        [Test] public void NestedStepsRunInOrder()
        {
            var log = new List<string>(); var r = new Routine(Outer(log));
            r.Step(); Assert.AreEqual(new[] { "outer 1", "inner 1" }, log); Assert.IsFalse(r.Done);
            r.Step(); Assert.AreEqual(new[] { "outer 1", "inner 1", "inner 2", "outer 2" }, log); r.Step(); Assert.IsTrue(r.Done); Assert.AreEqual("outer 3", log.Last());
        }
        [Test] public void CancelStopsEverythingInTheSameStep() { var log = new List<string>(); var r = new Routine(Outer(log)); r.Step(); r.Cancel(); r.Step(); Assert.IsTrue(r.Done); Assert.AreEqual(2, log.Count); }
        static IEnumerator CancelsItself(List<string> log, Routine[] me) { yield return null; me[0].Cancel(); log.Add("still this line"); yield return null; log.Add("never"); }
        [Test] public void ARoutineMayCancelItself() { var log = new List<string>(); var me = new Routine[1]; me[0] = new Routine(CancelsItself(log, me)); for (int i = 0; i < 4; i++) me[0].Step(); Assert.AreEqual(new[] { "still this line" }, log); Assert.IsTrue(me[0].Done); }

        [Test] public void SoundVariantsNeverRepeatTwiceInARow()
        {
            var p = new VariantPicker(3); var got = Enumerable.Range(0, 300).Select(_ => p.Next("card_tuck", 3)).ToArray();
            for (int i = 1; i < got.Length; i++) Assert.AreNotEqual(got[i - 1], got[i]); Assert.AreEqual(new[] { 0, 1, 2 }, got.Distinct().OrderBy(x => x).ToArray());
        }
    }
}
