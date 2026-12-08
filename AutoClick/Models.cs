namespace AutoClick;

public enum ActionKind { 左键点击, 右键点击, 输入文字 }
public class Node
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime Time { get; set; } = DateTime.Now.AddMinutes(1);
    public ActionKind Action { get; set; }
    public Rectangle Region { get; set; }
    public string Text { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public long Order { get; set; } = DateTime.UtcNow.Ticks;
    internal bool HasPosition => Region.Width > 0 && Region.Height > 0;
    internal bool IsOnScreen => HasPosition && Screen.AllScreens.Any(screen => screen.Bounds.Contains(X, Y));
    public int X => Region.Left + Region.Width / 2;
    public int Y => Region.Top + Region.Height / 2;
}
public class Job
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "新任务";
    public bool Enabled { get; set; } = true;
    public List<Node> Nodes { get; set; } = [];
}
public enum MascotRole
{
    Bug = 0,
    Cat = 1, // 仅用于读取旧配置，载入时恢复成小虫。
    Robot = 2,
    WhaleGirl = 3
}

public class Config
{
    public List<Job> Jobs { get; set; } = [];
    public bool StarterTaskCreated { get; set; }
    public bool StarterTaskHasSimultaneousClicks { get; set; }
    public string ScreenshotDirectory { get; set; } = Path.Combine(Store.Root, "Screenshots");

    [System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter<MascotRole>))]
    public MascotRole MascotRole
    {
        get;
        set => field = value is MascotRole.Robot or MascotRole.WhaleGirl ? value : MascotRole.Bug;
    } = MascotRole.Bug;
}

public class Record
{
    public Guid JobId { get; set; }
    public string Task { get; set; } = "";
    public Guid NodeId { get; set; }
    public DateTime Planned { get; set; }
    public DateTime? Actual { get; set; }
    public double? DelaySeconds { get; set; }
    public string Action { get; set; } = "";
    public int X { get; set; }
    public int Y { get; set; }
    public string Status { get; set; } = "等待执行";
    public string Screenshot { get; set; } = "";
    public string Error { get; set; } = "";
}




