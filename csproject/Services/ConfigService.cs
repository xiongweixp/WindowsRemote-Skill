using Newtonsoft.Json;
using System.IO;
using Win11RemoteControl.Models;

namespace Win11RemoteControl.Services;

public class ConfigService
{
    private static readonly string ConfigDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Win11RemoteControl");
    private static readonly string ConfigPath = Path.Combine(ConfigDir, "config.json");

    public AppConfig Current { get; private set; } = new();

    public ConfigService()
    {
        Load();
    }

    public void Load()
    {
        try
        {
            if (File.Exists(ConfigPath))
            {
                var json = File.ReadAllText(ConfigPath);
                Current = JsonConvert.DeserializeObject<AppConfig>(json) ?? new AppConfig();
            }
            else
            {
                Current = new AppConfig();
                Save();
            }
        }
        catch
        {
            Current = new AppConfig();
        }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(ConfigDir);
            var json = JsonConvert.SerializeObject(Current, Formatting.Indented);
            File.WriteAllText(ConfigPath, json);
        }
        catch { }
    }

    public static string ConfigDirectory => ConfigDir;
}
