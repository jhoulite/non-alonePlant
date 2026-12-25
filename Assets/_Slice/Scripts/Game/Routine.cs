using System.Collections;
using System.Collections.Generic;

namespace Slice
{
    // 一段可以隨時整段丟掉的流程。yield return null＝等下一步；yield return 另一段流程＝先做完它。
    // 不用 Unity 的 Coroutine，是為了離開時同一步就停，也讓加速試玩一個畫面跑很多步。
    public sealed class Routine
    {
        const int Guard = 10000;
        readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
        public Routine(IEnumerator body) => stack.Push(body);
        public bool Done => stack.Count == 0;
        public void Cancel() => stack.Clear();
        public void Step()
        {
            for (int i = 0; i < Guard && stack.Count > 0; i++)
            {
                var top = stack.Peek(); bool more = top.MoveNext(); if (stack.Count == 0 || stack.Peek() != top) return;      // 自己把自己取消了
                if (!more) { stack.Pop(); continue; }
                if (top.Current is IEnumerator inner) { stack.Push(inner); continue; }
                return;
            }
        }
    }
}
