namespace AutoClick;

internal static class SelfTest
{
    internal static void Run()
    {
        static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
        var n = new Node { Region = new Rectangle(-1920, 100, 100, 50) }; Check(n.X == -1870 && n.Y == 125, "负坐标中心计算失败");
        var time = new DateTime(2026, 11, 5, 21, 0, 0); var a = new Node { Time = time, Order = 2 }; var b = new Node { Time = time, Order = 1 }; var c = new Node { Time = time.AddSeconds(-1), Order = 3 }; Check(new[] { a, b, c }.OrderBy(x => x.Time).ThenBy(x => x.Order).SequenceEqual(new[] { c, b, a }), "时间及创建顺序排序失败");
        var json = System.Text.Json.JsonSerializer.Serialize(new Config { Jobs = [new Job { Nodes = [new Node { Region = n.Region, Text = "中文\n多行" }] }] }); var restored = System.Text.Json.JsonSerializer.Deserialize<Config>(json)!; Check(restored.Jobs[0].Nodes[0].Text == "中文\n多行" && restored.Jobs[0].Nodes[0].X == -1870, "JSON 往返失败");
        Check(System.Runtime.InteropServices.Marshal.SizeOf<Native.INPUT>() == 40, "x64 INPUT 布局错误"); File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "self-test.txt"), "PASS: negative coordinates, deterministic ordering, Unicode JSON roundtrip, x64 INPUT layout");
    }
}
