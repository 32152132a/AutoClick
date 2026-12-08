namespace AutoClick;

internal static class TaskTimeline
{
    internal static Node[] InOrder(Job job) => job.Nodes.OrderBy(node => node.Time).ThenBy(node => node.Order).ToArray();

    internal static long GapSeconds(Node previous, Node current) =>
        (long)Math.Round((current.Time - previous.Time).TotalSeconds);

    internal static bool ShiftFollowing(Node[] nodes, int index, DateTime time)
    {
        if (index > 0 && time < nodes[index - 1].Time) return false;
        var shift = time.Ticks - nodes[index].Time.Ticks;
        if (nodes[^1].Time.Ticks + shift > DateTime.MaxValue.Ticks) return false;

        for (var i = 0; i < nodes.Length; i++)
        {
            if (i >= index) nodes[i].Time = nodes[i].Time.AddTicks(shift);
            // 保存相同时间时的顺序，避免改成 0 秒间隔后两个节点互换。
            nodes[i].Order = i;
        }
        return true;
    }
}
