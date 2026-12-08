namespace AutoClick;

internal readonly record struct StartIssue(int? NodeNumber, string Title, string Message);

internal static class TaskStartValidation
{
    internal static StartIssue? Check(Job job, DateTime now, Scheduler? resuming = null)
    {
        if (!job.Enabled)
            return new(null, "任务已禁用", $"「{job.Name}」目前已禁用。请在「⋯」中启用这个任务。");
        if (job.Nodes.Count == 0)
            return new(null, "任务还没有节点", $"「{job.Name}」的节点数为 0。请先添加一个节点。");

        var enabled = TaskTimeline.InOrder(job).Select((node, index) =>
                (Node: node, Number: index + 1, At: resuming?.PlannedOnResume(job, node, now) ?? node.Time))
            .Where(step => resuming?.IsPending(step.Node) ?? step.Node.Enabled).ToArray();
        if (resuming != null && enabled.Length == 0 && job.Nodes.Any(node => node.Enabled))
            return new(null, "没有待执行的节点", "这个任务已没有待执行的启用节点。可结束当前任务后重新启动。");
        if (enabled.Length == 0)
            return new(1, "没有启用的节点", $"「{job.Name}」的 {job.Nodes.Count} 个节点均已关闭。请至少启用一个节点。");

        var upcoming = resuming != null && !resuming.HasReplanned(job) ? enabled : enabled.Where(step => step.At > now).ToArray();
        if (upcoming.Length == 0)
        {
            var last = enabled[^1];
            var message = $"计划执行：{last.At:yyyy-MM-dd HH:mm:ss}\n当前时间：{now:yyyy-MM-dd HH:mm:ss}\n\n" +
                          "启用的节点都已错过。请把第一个节点的开始时间改到未来。";
            return new(last.Number, $"节点 {last.Number} · 执行时间已过", message);
        }

        foreach (var step in upcoming)
        {
            var node = step.Node;
            var details = $"操作：{node.Action}\n计划执行：{step.At:yyyy-MM-dd HH:mm:ss}\n";
            if (!node.HasPosition)
                return new(step.Number, $"节点 {step.Number} · 位置未设置",
                    details + "执行位置：未框选\n\n请在这个节点上点「框选」。");
            if (!node.IsOnScreen)
                return new(step.Number, $"节点 {step.Number} · 位置超出屏幕",
                    details + $"执行位置：({node.X}, {node.Y})\n\n请在当前显示器上重新框选位置。");
            if (node.Action == ActionKind.输入文字 && string.IsNullOrEmpty(node.Text))
                return new(step.Number, $"节点 {step.Number} · 输入内容为空",
                    details + "输入内容：未填写\n\n请填写需要输入的文字。");
        }

        return null;
    }
}

