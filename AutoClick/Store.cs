using System.Text.Json;
namespace AutoClick;

public static class Store
{
    public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoClick");
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    static string ConfigPath => Path.Combine(Root, "Config", "tasks.json");
    public static Config Load()
    {
        if (!File.Exists(ConfigPath)) return new();
        try { return JsonSerializer.Deserialize<Config>(File.ReadAllText(ConfigPath), Options) ?? throw new InvalidDataException("配置为空"); }
        catch (Exception ex)
        {
            if (File.Exists(ConfigPath + ".bak") && MessageBox.Show("配置读取失败：" + ex.Message + "\n是否恢复备份？原文件将保留为 .corrupt 文件。", "配置恢复", MessageBoxButtons.YesNo) == DialogResult.Yes)
            {
                var recovered = JsonSerializer.Deserialize<Config>(File.ReadAllText(ConfigPath + ".bak"), Options) ?? throw new InvalidDataException("备份为空");
                File.Copy(ConfigPath, ConfigPath + ".corrupt-" + DateTime.Now.Ticks); File.Copy(ConfigPath + ".bak", ConfigPath, true); return recovered;
            }
            throw new InvalidDataException("为保护原配置，程序停止启动。", ex);
        }
    }
    public static void Save(Config config) { Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath)!); var temp = ConfigPath + ".tmp"; File.WriteAllText(temp, JsonSerializer.Serialize(config, Options)); if (File.Exists(ConfigPath)) File.Replace(temp, ConfigPath, ConfigPath + ".bak"); else File.Move(temp, ConfigPath); }
    public static void Log(Record record) { Directory.CreateDirectory(Path.Combine(Root, "Logs")); File.AppendAllText(Path.Combine(Root, "Logs", DateTime.Now.ToString("yyyy-MM-dd") + ".jsonl"), JsonSerializer.Serialize(record) + Environment.NewLine); }
    public static List<Record> History() { var list = new List<Record>(); var dir = Path.Combine(Root, "Logs"); if (!Directory.Exists(dir)) return list; foreach (var file in Directory.GetFiles(dir, "*.jsonl")) foreach (var line in File.ReadLines(file)) { try { var r = JsonSerializer.Deserialize<Record>(line); if (r != null) list.Add(r); } catch (JsonException) { } } return list; }
}
