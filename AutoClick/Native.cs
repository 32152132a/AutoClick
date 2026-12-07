using System.Runtime.InteropServices;
namespace AutoClick;

internal static class Native
{
    [StructLayout(LayoutKind.Sequential)] internal struct INPUT { public uint type; public UNION data; }
    [StructLayout(LayoutKind.Explicit)] internal struct UNION { [FieldOffset(0)] public MOUSE mouse; [FieldOffset(0)] public KEY key; }
    [StructLayout(LayoutKind.Sequential)] internal struct MOUSE { public int x, y; public uint data, flags, time; public UIntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] internal struct KEY { public ushort vk, scan; public uint flags, time; public UIntPtr extra; }
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint count, INPUT[] inputs, int size);
    [DllImport("user32.dll")] internal static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] internal static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    static void Send(params INPUT[] inputs) { if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>()) != inputs.Length) throw new InvalidOperationException("Windows 拒绝输入；请检查目标程序权限和桌面状态。"); }
    internal static void Move(int x, int y) { var b = SystemInformation.VirtualScreen; if (!b.Contains(x, y)) throw new InvalidOperationException("目标坐标已不在当前显示器范围，请重新框选。"); Send(new INPUT { type = 0, data = new UNION { mouse = new MOUSE { x = (int)Math.Round((x - b.Left) * 65535d / Math.Max(1, b.Width - 1)), y = (int)Math.Round((y - b.Top) * 65535d / Math.Max(1, b.Height - 1)), flags = 0xC001 } } }); }
    internal static void Click(bool right) { uint down = right ? 8u : 2u; Send(new INPUT { data = new UNION { mouse = new MOUSE { flags = down } } }, new INPUT { data = new UNION { mouse = new MOUSE { flags = down * 2 } } }); }
    internal static void Type(string text, CancellationToken token) { foreach (char c in text.Replace("\r\n", "\n").Replace('\r', '\n')) { token.ThrowIfCancellationRequested(); ushort scan = c == '\n' ? (ushort)13 : c; uint flags = c == '\n' ? 0u : 4u; Send(new INPUT { type = 1, data = new UNION { key = new KEY { vk = flags == 0 ? scan : (ushort)0, scan = flags == 0 ? (ushort)0 : scan, flags = flags } } }, new INPUT { type = 1, data = new UNION { key = new KEY { vk = flags == 0 ? scan : (ushort)0, scan = flags == 0 ? (ushort)0 : scan, flags = flags | 2 } } }); } }
}
