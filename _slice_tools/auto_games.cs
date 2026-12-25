using System; using System.IO; using System.Linq; using System.Collections.Generic; using Slice;
// 自動跑牌局，印出輸率與抽牌次數（和測試 TenThousandGames 用同一份規則、不同種子）
var b = Balance.Parse(File.ReadAllText("Assets/_Slice/Config/slice_balance.json")); int n = b.check.autoGames; var sb = new System.Text.StringBuilder();
foreach (int seed in new[] { 1, 2, 3 }) {
    var rng = new Random(seed); var lose = new int[3]; var draws = new List<int>(); var mine = new List<int>(); int redeal = 0, still = 0;
    for (int k = 0; k < n; k++) { var g = CardGame.Deal(b.card, rng); redeal += g.Redeals; while (g.BeginTurn(out _, out _)) { g.Draw(g.BotPick()); g.Place(); } lose[(int)g.Loser.Value]++; draws.Add(g.Records.Count); mine.Add(g.Records.Count(r => r.Drawer == Actor.Player)); if (g.Records.All(r => r.Card != 0)) still++; }
    draws.Sort(); mine.Sort(); sb.AppendLine($"seed {seed}: {n} games, lose stranger {lose[0] * 100.0 / n:0.0}% grandpa {lose[1] * 100.0 / n:0.0}% player {lose[2] * 100.0 / n:0.0}%, draws median {draws[n / 2]} p10 {draws[n / 10]} p90 {draws[n * 9 / 10]} max {draws[n - 1]}, player draws median {mine[n / 2]} min {mine[0]}, ghost never moved {still * 100.0 / n:0.0}%, redeals {redeal / (double)n:0.00}");
}
return sb.ToString();
