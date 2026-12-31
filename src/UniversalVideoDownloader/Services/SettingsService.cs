using System;
using System.IO;
using System.Text.Json;

namespace YouTubeShortsDownloader.Services
{
    public sealed class AppSettings
    {
        public string Theme { get; set; } = "dark";          // "dark" | "light"
        public string Language { get; set; } = "en";         // "en" | "si"
        public bool NotificationsEnabled { get; set; } = true;
        public string? LastOutputDir { get; set; }
    }

    public static class SettingsService
    {
        private static string SettingsPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "YouTubeShortsDownloader",
            "settings.json");

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    var json = File.ReadAllText(SettingsPath);
                    var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                    if (loaded != null)
                        return loaded;
                }
            }
            catch
            {
                // Return defaults on corrupt file
            }
            return new AppSettings();
        }

        public static void Save(AppSettings settings)
        {
            try
            {
                var dir = Path.GetDirectoryName(SettingsPath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                var json = JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SettingsPath, json);
            }
            catch
            {
                // Ignore non-fatal settings write errors
            }
        }
    }
}
