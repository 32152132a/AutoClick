using Microsoft.Win32;
namespace AutoClick;

public sealed class Scheduler : IDisposable
{
    readonly Config config; readonly HashSet<Guid> running = []; readonly HashSet<Guid> handled = []; readonly Dictionary<Guid, CancellationTokenSource> tokens = [];
    readonly System.Windows.Threading.DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(80) }; bool busy; bool suspended;
    public event Action? Changed;
    internal event Action<Node, CancellationToken>? Approaching;
    internal event Action<Node, CancellationToken, bool>? Finished;
    public Scheduler(Config c) { config = c; timer.Tick += async (_, _) => await Tick(); SystemEvents.PowerModeChanged += Power; SystemEvents.SessionSwitch += Session; timer.Start(); }
    public bool IsRunning(Job j) => running.Contains(j.Id);
    public void Start(Job j) { if (IsRunning(j) || !j.Enabled) return; tokens[j.Id] = new(); foreach (var n in j.Nodes) handled.Remove(n.Id); running.Add(j.Id); foreach (var n in j.Nodes.Where(n => n.Enabled && n.Time <= DateTime.Now)) { handled.Add(n.Id); Write(j, n, "已错过"); } Changed?.Invoke(); }
    public void Stop(Job j) { if (!running.Remove(j.Id)) return; tokens[j.Id].Cancel(); foreach (var n in j.Nodes.Where(n => n.Enabled && !handled.Contains(n.Id))) { handled.Add(n.Id); Write(j, n, "已取消"); } Changed?.Invoke(); }
    public void StopAll() { foreach (var j in config.Jobs.ToArray()) Stop(j); }
    void Session(object? sender, SessionSwitchEventArgs e) { if (e.Reason == SessionSwitchReason.SessionLock || e.Reason == SessionSwitchReason.SessionLogoff) timer.Dispatcher.BeginInvoke(StopAll); }
    void Power(object? sender, PowerModeChangedEventArgs e) { timer.Dispatcher.BeginInvoke(() => { if (e.Mode == PowerModes.Suspend) { suspended = true; StopAll(); } if (e.Mode == PowerModes.Resume) suspended = false; }); }
    void Write(Job j, Node n, string status) { Store.Log(new() { JobId = j.Id, Task = j.Name, NodeId = n.Id, Planned = n.Time, Action = n.Action.ToString(), X = n.X, Y = n.Y, Status = status }); }
    async Task Tick()
    {
        if (busy || suspended) return; busy = true; try
        {
            var next = config.Jobs.Where(j => running.Contains(j.Id)).SelectMany(j => j.Nodes.Where(n => n.Enabled && !handled.Contains(n.Id)).Select(n => (j, n))).OrderBy(p => p.n.Time).ThenBy(p => p.n.Order).ThenBy(p => p.j.Id).FirstOrDefault();
            if (next.j != null && next.n.Time > DateTime.Now && next.n.Time <= DateTime.Now.AddMilliseconds(1500)) Approaching?.Invoke(next.n, tokens[next.j.Id].Token);
            if (next.j != null && next.n.Time <= DateTime.Now)
            {
                var (j, n) = next; handled.Add(n.Id); var token = tokens[j.Id].Token; var r = new Record { JobId = j.Id, Task = j.Name, NodeId = n.Id, Planned = n.Time, Actual = DateTime.Now, Action = n.Action.ToString(), X = n.X, Y = n.Y, Status = "执行中" }; r.DelaySeconds = (r.Actual.Value - n.Time).TotalSeconds;
                try { token.ThrowIfCancellationRequested(); Native.Move(n.X, n.Y); token.ThrowIfCancellationRequested(); Native.Click(n.Action == ActionKind.右键点击); if (n.Action == ActionKind.输入文字) { await Task.Delay(150, token); await Task.Run(() => Native.Type(n.Text, token), token); } r.Status = "已执行"; } catch (OperationCanceledException) { r.Status = "已取消"; } catch (Exception ex) { r.Status = "执行失败"; r.Error = ex.Message; }
                if (r.Status != "已取消") try { var screen = Screen.FromPoint(new(n.X, n.Y)); using var bmp = new Bitmap(screen.Bounds.Width, screen.Bounds.Height); using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(screen.Bounds.Location, Point.Empty, screen.Bounds.Size); var dir = Path.Combine(config.ScreenshotDirectory, j.Id.ToString(), DateTime.Now.ToString("yyyy-MM-dd")); Directory.CreateDirectory(dir); r.Screenshot = Path.Combine(dir, $"Node_{n.Id}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.png"); bmp.Save(r.Screenshot, System.Drawing.Imaging.ImageFormat.Png); } catch (Exception ex) { r.Error += " 截图失败：" + ex.Message; }
                Store.Log(r); Finished?.Invoke(n, token, r.Status == "已执行"); Changed?.Invoke();
            }
            foreach (var j in config.Jobs.Where(j => running.Contains(j.Id)).ToArray()) if (j.Nodes.All(n => !n.Enabled || handled.Contains(n.Id))) { running.Remove(j.Id); Changed?.Invoke(); }
        }
        catch (Exception ex) { StopAll(); MessageBox.Show("调度停止：" + ex.Message); }
        finally { busy = false; }
    }
    public void Dispose() { timer.Stop(); SystemEvents.PowerModeChanged -= Power; SystemEvents.SessionSwitch -= Session; StopAll(); foreach (var t in tokens.Values) t.Dispose(); }
}



