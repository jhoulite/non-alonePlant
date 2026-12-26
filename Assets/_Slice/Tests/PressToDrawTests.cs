using NUnit.Framework;

namespace Slice
{
    // 抽牌只按一下：滑過抬起、在牌上放開就抽、滑開取消。每一格給「指著第幾張、有沒有按著」。
    public class PressToDrawTests
    {
        PressToDraw p; [SetUp] public void Up() => p = new PressToDraw();
        bool held; int Frame(int over, bool hold) { bool pressed = hold && !held, released = !hold && held; held = hold; return p.Step(over, pressed, released); }
        [SetUp] public void NoButton() => held = false;

        [Test] public void HoveringLiftsButNeverDraws() { for (int i = 0; i < 5; i++) { Assert.AreEqual(-1, Frame(i, false)); Assert.AreEqual(i, p.Raised); } Assert.AreEqual(-1, Frame(-1, false)); Assert.AreEqual(-1, p.Raised); }
        [Test] public void OneClickDraws() { Frame(2, false); Assert.AreEqual(-1, Frame(2, true)); Assert.AreEqual(2, p.Raised); Assert.AreEqual(2, Frame(2, false)); }
        [Test] public void OneTapWithoutHoveringFirstDraws() { Assert.AreEqual(-1, Frame(3, true)); Assert.AreEqual(3, p.Raised); Assert.AreEqual(3, Frame(3, false)); }
        [Test] public void SlidingToAnotherCardDrawsThatOne() { Frame(1, true); Frame(2, true); Assert.AreEqual(2, p.Raised); Assert.AreEqual(2, Frame(2, false)); }
        [Test] public void SlidingOffAndLettingGoCancels() { Frame(1, true); Frame(-1, true); Assert.AreEqual(-1, p.Raised); Assert.AreEqual(-1, Frame(-1, false)); Assert.AreEqual(-1, Frame(1, false), "coming back without pressing again"); }
        [Test] public void APressThatStartedElsewhereDoesNotDraw() { Frame(-1, true); Frame(2, true); Assert.AreEqual(-1, Frame(2, false)); }
        [Test] public void EscWhileHoldingCancels() { Frame(1, true); p.Cancel(); Assert.AreEqual(-1, Frame(1, false)); Assert.AreEqual(-1, Frame(1, true)); Assert.AreEqual(1, Frame(1, false), "the next press works again"); }
        [Test] public void AButtonHeldSinceBeforeTheTurnDoesNotDraw() { Assert.AreEqual(-1, p.Step(2, false, false)); Assert.AreEqual(-1, p.Step(2, false, true)); }
    }
}
