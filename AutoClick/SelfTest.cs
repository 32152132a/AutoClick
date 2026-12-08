namespace AutoClick;

internal static class SelfTest
{
    internal static void Run()
    {
        static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
        var n = new Node { Region = new Rectangle(-1920, 100, 100, 50) }; Check(n.X == -1870 && n.Y == 125, "负坐标中心计算失败");
        var time = new DateTime(2026, 11, 5, 21, 0, 0); var a = new Node { Time = time, Order = 2 }; var b = new Node { Time = time, Order = 1 }; var c = new Node { Time = time.AddSeconds(-1), Order = 3 }; Check(new[] { a, b, c }.OrderBy(x => x.Time).ThenBy(x => x.Order).SequenceEqual(new[] { c, b, a }), "时间及创建顺序排序失败");
        var json = System.Text.Json.JsonSerializer.Serialize(new Config { Jobs = [new Job { Nodes = [new Node { Region = n.Region, Text = "中文\n多行" }] }] }); var restored = System.Text.Json.JsonSerializer.Deserialize<Config>(json)!; Check(restored.Jobs[0].Nodes[0].Text == "中文\n多行" && restored.Jobs[0].Nodes[0].X == -1870, "JSON 往返失败");
        var roleJson = System.Text.Json.JsonSerializer.Serialize(new Config { MascotRole = MascotRole.WhaleGirl });
        Check(System.Text.Json.JsonSerializer.Deserialize<Config>(roleJson)?.MascotRole == MascotRole.WhaleGirl, "角色设置未正确恢复");
        Check(System.Text.Json.JsonSerializer.Deserialize<Config>("{}")?.MascotRole == MascotRole.Bug, "旧配置的默认角色不正确");
        Check(System.Text.Json.JsonSerializer.Deserialize<Config>("""{"MascotRole":"Cat"}""")?.MascotRole == MascotRole.Bug, "旧角色配置无法回退");
        var timeline = new[] { new Node { Time = time }, new Node { Time = time.AddSeconds(3) }, new Node { Time = time.AddSeconds(7) } };
        Check(TaskTimeline.ShiftFollowing(timeline, 0, time.AddDays(1)) && TaskTimeline.GapSeconds(timeline[0], timeline[1]) == 3, "改开始时间未保留间隔");
        Check(TaskTimeline.ShiftFollowing(timeline, 1, timeline[0].Time.AddSeconds(8)) && TaskTimeline.GapSeconds(timeline[1], timeline[2]) == 4, "改节点间隔导致后续时间错误");
        Check(!TaskTimeline.ShiftFollowing(timeline, 1, DateTime.MaxValue), "溢出计划时间被保存");
        var sampleConfig = new Config { Jobs = [new Job { Name = "手动任务" }] };
        var workArea = new Rectangle(-1920, 0, 1920, 1040);
        Check(StarterTask.Seed(sampleConfig, time, workArea) && sampleConfig.Jobs.Count == 2, "未保留旧任务或未初始化测试任务");
        var sample = sampleConfig.Jobs[1];
        Check(sample.Nodes.Count == 5 && sample.Nodes[0].Time == time.AddMinutes(10)
            && sample.Nodes.Take(4).All(node => node.Action == ActionKind.左键点击)
            && sample.Nodes[4].Action == ActionKind.输入文字
            && sample.Nodes.Take(3).Select(node => node.Region).Distinct().Count() == 3
            && sample.Nodes.All(node => node.HasPosition && workArea.Contains(node.X, node.Y)),
            "测试任务初始化时间、操作或位置不正确");
        Check(TaskTimeline.InOrder(sample).SequenceEqual(sample.Nodes)
            && sample.Nodes.Select(node => (node.Time - sample.Nodes[0].Time).TotalSeconds).SequenceEqual(new double[] { 0, 0, 0, 4, 8 }),
            "测试任务间隔不正确");
        var reopened = System.Text.Json.JsonSerializer.Deserialize<Config>(System.Text.Json.JsonSerializer.Serialize(sampleConfig))!;
        Check(!StarterTask.Seed(reopened, time.AddHours(1), workArea) && reopened.Jobs[1].Nodes[0].Time == time.AddMinutes(10),
            "重启时重复生成测试任务或重置开始时间");
        var originalSecond = sample.Nodes[3].Id;
        sampleConfig.StarterTaskHasSimultaneousClicks = false;
        sample.Nodes.RemoveRange(1, 2);
        for (var i = 0; i < 3; i++) sample.Nodes[i].Order = i;
        Check(StarterTask.Seed(sampleConfig, time.AddHours(2), workArea) && sample.Nodes.Count == 5
            && sample.Nodes[3].Id == originalSecond && sample.Nodes[0].Time == time.AddMinutes(10),
            "旧测试任务升级时未保留原节点或开始时间");
        sample.Nodes.RemoveRange(1, 2);
        Check(!StarterTask.Seed(sampleConfig, time, workArea) && sample.Nodes.Count == 3,
            "用户删除的新增测试节点被重新创建");
        sampleConfig.StarterTaskHasSimultaneousClicks = false;
        for (var i = 0; i < 6; i++)
        {
            if (i >= 3) sample.Nodes.Add(new Node { Time = time.AddMinutes(10).AddSeconds(4 * i), Order = i });
            sample.Nodes[i].Order = i;
            sample.Nodes[i].Region = Rectangle.Empty;
        }
        var edited = System.Text.Json.JsonSerializer.Deserialize<Config>(System.Text.Json.JsonSerializer.Serialize(sampleConfig))!;
        edited.Jobs[1].Nodes[0].Region = new Rectangle(10, 20, 5, 5);
        Check(!StarterTask.Seed(edited, time, workArea) && edited.Jobs[1].Nodes.Count == 6, "已修改的测试任务被覆盖");
        Check(StarterTask.Seed(sampleConfig, time.AddHours(2), workArea) && sample.Nodes.Count == 5 && sample.Nodes[0].Time == time.AddMinutes(10),
            "未编辑的旧示例无法迁移");
        var missing = new Job { Nodes = [new Node { Time = time.AddSeconds(-1) }, new Node { Time = time.AddSeconds(10) }] };
        Check(TaskStartValidation.Check(missing, time) is { NodeNumber: 2, Message: var missingText } &&
            missingText.Contains("执行位置：未框选") && missingText.Contains("21:00:10"),
            "启动校验未指明后续节点的具体值");
        var expired = new Job { Nodes = [new Node { Time = time.AddMinutes(-1) }] };
        Check(TaskStartValidation.Check(expired, time) is { NodeNumber: 1, Message: var expiredText } &&
            expiredText.Contains("20:59:00") && expiredText.Contains("21:00:00"), "过期提示没有显示计划时间和当前时间");
        missing.Nodes[1].Region = new Rectangle(1_000_000_000, 1_000_000_000, 2, 2);
        Check(TaskStartValidation.Check(missing, time) is { NodeNumber: 2, Message: var positionText } &&
            positionText.Contains("(1000000001, 1000000001)"), "屏幕外位置提示未显示坐标");
        var near = Mascot.TravelTime(Point.Empty, new Point(100, 0));
        var far = Mascot.TravelTime(Point.Empty, new Point(1800, 0));
        Check(near < far && Mascot.TravelTime(new Point(-3000, 0), new Point(3000, 0)) <= Mascot.MaximumLead,
            "角色出发时长未随屏幕距离变化");
        Check(System.Runtime.InteropServices.Marshal.SizeOf<Native.INPUT>() == 40, "x64 INPUT 布局错误"); File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "self-test.txt"), "PASS: negative coordinates, deterministic ordering, Unicode JSON roundtrip, mascot preference, relative timeline, default task, startup node diagnostics, distance-based lead, x64 INPUT layout");
    }
}







