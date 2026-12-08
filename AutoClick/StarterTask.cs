namespace AutoClick;

internal static class StarterTask
{
    const string Name = "测试任务";
    const string SampleText = "点点助手：测试输入";
    const int StepSeconds = 4;
    const int OriginalStepCount = 3;

    internal static bool Seed(Config config, DateTime now, Rectangle workingArea)
    {
        var point = new Rectangle(workingArea.Left + workingArea.Width / 4,
                                  workingArea.Top + workingArea.Height / 3, 2, 2);
        if (config.StarterTaskCreated)
        {
            if (config.StarterTaskHasSimultaneousClicks) return false;
            var candidates = config.Jobs.Where(IsOriginalStarterTask).Take(2).ToArray();
            if (candidates.Length != 1) return false;
            var nodes = candidates[0].Nodes;
            if (nodes.Count == 6)
            {
                nodes.RemoveRange(OriginalStepCount, nodes.Count - OriginalStepCount);
                foreach (var node in nodes) node.Region = point;
            }
            InsertSimultaneousClicks(nodes, workingArea);
            config.StarterTaskHasSimultaneousClicks = true;
            return true;
        }

        var start = now.AddMinutes(10);
        start = start.AddTicks(-(start.Ticks % TimeSpan.TicksPerSecond));
        var job = new Job { Name = Name };
        for (var i = 0; i < OriginalStepCount; i++)
        {
            job.Nodes.Add(new Node
            {
                Action = ActionAt(i),
                Text = TextAt(i),
                Time = start.AddSeconds(StepSeconds * i),
                Order = i,
                Region = point
            });
        }

        InsertSimultaneousClicks(job.Nodes, workingArea);
        config.Jobs.Add(job);
        config.StarterTaskCreated = true;
        config.StarterTaskHasSimultaneousClicks = true;
        return true;
    }

    static void InsertSimultaneousClicks(List<Node> nodes, Rectangle workingArea)
    {
        var at = nodes[0].Time;
        nodes.InsertRange(1, [
            new Node { Time = at, Action = ActionKind.左键点击, Region = new Rectangle(
                workingArea.Left + workingArea.Width / 3, workingArea.Top + workingArea.Height / 3, 2, 2) },
            new Node { Time = at, Action = ActionKind.左键点击, Region = new Rectangle(
                workingArea.Left + workingArea.Width / 4, workingArea.Top + workingArea.Height / 2, 2, 2) }
        ]);
        for (var i = 0; i < nodes.Count; i++) nodes[i].Order = i;
    }

    static bool IsOriginalStarterTask(Job job)
    {
        if (job.Name != Name || !job.Enabled || job.Nodes.Count is not (OriginalStepCount or 6)) return false;
        var first = job.Nodes[0];
        if (job.Nodes.Count == 6 ? !first.Region.IsEmpty : first.Region.Size != new Size(2, 2)) return false;
        return job.Nodes.Select((node, index) =>
            node.Enabled && node.Region == first.Region && node.Order == index &&
            node.Action == ActionAt(index) && node.Text == TextAt(index) &&
            (node.Time - first.Time).TotalSeconds == StepSeconds * index).All(matches => matches);
    }

    static ActionKind ActionAt(int index) => index == 2 ? ActionKind.输入文字 : ActionKind.左键点击;
    static string TextAt(int index) => index == 2 ? SampleText : "";
}
