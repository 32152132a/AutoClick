using Microsoft.Win32;

namespace AutoClick;

public sealed class Scheduler : IDisposable
{
    readonly Config config;
    readonly HashSet<Guid> running = [];
    readonly Dictionary<Guid, DateTime> paused = [];
    readonly HashSet<Guid> replanned = [];
    readonly Dictionary<Guid, TimeSpan> scheduleOffsets = [];
    readonly HashSet<Guid> handled = [];
    readonly Dictionary<Guid, CancellationTokenSource> tokens = [];
    readonly System.Windows.Threading.DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(80) };
    bool busy, suspended;

    public event Action? Changed;
    internal event Action<Node, DateTime, CancellationToken>? Approaching;
    internal event Action<Node>? BeforeInput;
    internal event Action<Node, CancellationToken, bool>? Finished;

    public Scheduler(Config config)
    {
        this.config = config;
        timer.Tick += async (_, _) => await Tick();
        SystemEvents.PowerModeChanged += Power;
        SystemEvents.SessionSwitch += Session;
        timer.Start();
    }

    public bool IsRunning(Job job) => running.Contains(job.Id);
    internal bool IsPaused(Job job) => paused.ContainsKey(job.Id);
    internal DateTime PlannedAt(Job job, Node node)
    {
        var ticks = node.Time.Ticks + scheduleOffsets.GetValueOrDefault(job.Id).Ticks;
        return new DateTime(Math.Clamp(ticks, DateTime.MinValue.Ticks, DateTime.MaxValue.Ticks), node.Time.Kind);
    }

    internal bool IsPending(Node node) => node.Enabled && !handled.Contains(node.Id);
    internal bool HasReplanned(Job job) => replanned.Contains(job.Id);

    internal void NoteTimingChange(Job job)
    {
        if (IsPaused(job)) replanned.Add(job.Id);
    }

    internal DateTime PlannedOnResume(Job job, Node node, DateTime now)
    {
        if (HasReplanned(job)) return node.Time;
        if (!paused.TryGetValue(job.Id, out var stoppedAt)) return PlannedAt(job, node);
        var ticks = PlannedAt(job, node).Ticks + (now - stoppedAt).Ticks;
        return new DateTime(Math.Clamp(ticks, DateTime.MinValue.Ticks, DateTime.MaxValue.Ticks), node.Time.Kind);
    }

    public bool Start(Job job)
    {
        if (IsRunning(job) || IsPaused(job) || !job.Enabled || suspended) return false;
        var now = DateTime.Now;
        var enabled = job.Nodes.Where(node => node.Enabled).ToArray();
        if (!enabled.Any(node => node.Time > now)) return false;

        scheduleOffsets.Remove(job.Id);
        foreach (var node in job.Nodes) handled.Remove(node.Id);
        foreach (var node in enabled.Where(node => node.Time <= now))
        {
            Write(job, node, "已错过");
            handled.Add(node.Id);
        }

        RenewToken(job);
        running.Add(job.Id);
        Changed?.Invoke();
        return true;
    }

    internal bool Pause(Job job)
    {
        if (!running.Remove(job.Id)) return false;
        paused[job.Id] = DateTime.Now;
        tokens[job.Id].Cancel();
        Changed?.Invoke();
        return true;
    }

    internal bool Resume(Job job)
    {
        var now = DateTime.Now;
        if (!job.Enabled || suspended || !paused.TryGetValue(job.Id, out var pausedAt)) return false;
        var useEditedTimes = HasReplanned(job);
        if (useEditedTimes && !job.Nodes.Any(node => IsPending(node) && node.Time > now)) return false;

        if (useEditedTimes)
        {
            scheduleOffsets.Remove(job.Id);
            foreach (var node in job.Nodes.Where(node => IsPending(node) && node.Time <= now))
            {
                Write(job, node, "已错过");
                handled.Add(node.Id);
            }
        }
        else
        {
            // 未改时间时恢复剩余等待；改过时间时使用用户明确设置的新计划。
            scheduleOffsets[job.Id] = scheduleOffsets.GetValueOrDefault(job.Id) + (now - pausedAt);
        }

        paused.Remove(job.Id);
        replanned.Remove(job.Id);
        RenewToken(job);
        running.Add(job.Id);
        Changed?.Invoke();
        return true;
    }

    void RenewToken(Job job)
    {
        if (tokens.Remove(job.Id, out var prior)) prior.Dispose();
        tokens[job.Id] = new();
    }

    public void Stop(Job job)
    {
        var wasRunning = running.Remove(job.Id);
        var wasPaused = paused.Remove(job.Id);
        replanned.Remove(job.Id);
        if (!wasRunning && !wasPaused) return;
        tokens[job.Id].Cancel();
        foreach (var node in job.Nodes.Where(node => node.Enabled && !handled.Contains(node.Id)))
        {
            handled.Add(node.Id);
            Write(job, node, "已取消");
        }
        scheduleOffsets.Remove(job.Id);
        Changed?.Invoke();
    }

    public void StopAll() { foreach (var job in config.Jobs.ToArray()) Stop(job); }

    void Session(object? sender, SessionSwitchEventArgs e)
    {
        if (e.Reason is SessionSwitchReason.SessionLock or SessionSwitchReason.SessionLogoff)
            timer.Dispatcher.BeginInvoke(StopAll);
    }

    void Power(object? sender, PowerModeChangedEventArgs e)
    {
        timer.Dispatcher.BeginInvoke(() =>
        {
            if (e.Mode == PowerModes.Suspend) { suspended = true; StopAll(); }
            if (e.Mode == PowerModes.Resume) suspended = false;
        });
    }

    void Write(Job job, Node node, string status) => Store.Log(new()
    {
        JobId = job.Id, Task = job.Name, NodeId = node.Id, Planned = PlannedAt(job, node),
        Action = node.Action.ToString(), X = node.X, Y = node.Y, Status = status
    });

    async Task Tick()
    {
        if (busy || suspended || running.Count == 0) return;
        busy = true;
        try
        {
            var upcoming = config.Jobs.Where(IsRunning)
                .SelectMany(job => job.Nodes.Where(IsPending)
                    .Select(node => (Job: job, Node: node, At: PlannedAt(job, node))))
                .OrderBy(step => step.At).ThenBy(step => step.Node.Order).ThenBy(step => step.Job.Id)
                .Take(3).ToArray();
            var now = DateTime.Now;
            foreach (var step in upcoming)
                if (step.At > now && step.At - now <= Mascot.MaximumLead && step.Node.IsOnScreen)
                    Approaching?.Invoke(step.Node, step.At, tokens[step.Job.Id].Token);

            if (upcoming.Length > 0 && upcoming[0].At <= now)
                await Execute(upcoming[0].Job, upcoming[0].Node, upcoming[0].At);

            foreach (var job in config.Jobs.Where(job => IsRunning(job) || IsPaused(job)).ToArray())
                if (job.Nodes.All(node => !node.Enabled || handled.Contains(node.Id)))
                {
                    running.Remove(job.Id);
                    paused.Remove(job.Id);
                    replanned.Remove(job.Id);
                    scheduleOffsets.Remove(job.Id);
                    Changed?.Invoke();
                }
        }
        catch (Exception ex) { StopAll(); MessageBox.Show("调度停止：" + ex.Message); }
        finally { busy = false; }
    }

    async Task Execute(Job job, Node node, DateTime planned)
    {
        handled.Add(node.Id);
        var token = tokens[job.Id].Token;
        var actual = DateTime.Now;
        var record = new Record
        {
            JobId = job.Id, Task = job.Name, NodeId = node.Id, Planned = planned, Actual = actual,
            DelaySeconds = (actual - planned).TotalSeconds, Action = node.Action.ToString(),
            X = node.X, Y = node.Y, Status = "执行中"
        };
        try
        {
            token.ThrowIfCancellationRequested();
            if (!node.IsOnScreen) throw new InvalidOperationException("目标位置已失效，请重新框选。");
            BeforeInput?.Invoke(node);
            token.ThrowIfCancellationRequested();
            Native.Move(node.X, node.Y);
            token.ThrowIfCancellationRequested();
            Native.Click(node.Action == ActionKind.右键点击);
            if (node.Action == ActionKind.输入文字)
            {
                await Task.Delay(150, token);
                await Task.Run(() => Native.Type(node.Text, token), token);
            }
            record.Status = "已执行";
        }
        catch (OperationCanceledException) { record.Status = "已取消"; }
        catch (Exception ex) { record.Status = "执行失败"; record.Error = ex.Message; }

        if (record.Status != "已取消" && node.IsOnScreen) SaveScreenshot(job, node, record);
        Store.Log(record);
        Finished?.Invoke(node, token, record.Status == "已执行");
        Changed?.Invoke();
    }

    void SaveScreenshot(Job job, Node node, Record record)
    {
        try
        {
            var screen = Screen.FromPoint(new(node.X, node.Y));
            using var bmp = new Bitmap(screen.Bounds.Width, screen.Bounds.Height);
            using (var graphics = Graphics.FromImage(bmp)) graphics.CopyFromScreen(screen.Bounds.Location, Point.Empty, screen.Bounds.Size);
            var dir = Path.Combine(config.ScreenshotDirectory, job.Id.ToString(), DateTime.Now.ToString("yyyy-MM-dd"));
            Directory.CreateDirectory(dir);
            record.Screenshot = Path.Combine(dir, $"Node_{node.Id}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png");
            bmp.Save(record.Screenshot, System.Drawing.Imaging.ImageFormat.Png);
        }
        catch (Exception ex) { record.Error += " 截图失败：" + ex.Message; }
    }

    public void Dispose()
    {
        timer.Stop();
        SystemEvents.PowerModeChanged -= Power;
        SystemEvents.SessionSwitch -= Session;
        StopAll();
        foreach (var token in tokens.Values) token.Dispose();
    }
}



