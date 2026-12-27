using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

namespace SnapAppWindows
{
    /// <summary>What the person chose: the two languages, the keys, and whether the app starts with Windows. Kept on this PC only.</summary>
    internal static class Settings
    {
        /// <summary>The four shortcuts share the keys they begin with. MOD_ALT 1, MOD_CONTROL 2, MOD_SHIFT 4.</summary>
        public sealed class Begin { public string Id; public uint With; }
        public static readonly Begin[] Begins = { new Begin { Id = "Alt+Shift", With = 5 }, new Begin { Id = "Ctrl+Alt", With = 3 }, new Begin { Id = "Ctrl+Shift", With = 6 }, new Begin { Id = "Ctrl+Alt+Shift", With = 7 } };
        public static readonly (string Name, Keys Key)[] Keys4 = { ("pick", Keys.T), ("again", Keys.R), ("live", Keys.L), ("original", Keys.O) };

        private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private static readonly string file = Path.Combine(Log.Folder, "settings.json");
        private static Dictionary<string, object> kept;
        private static Dictionary<string, object> Kept { get { if (kept == null) try { kept = File.Exists(file) ? Json.Read(File.ReadAllText(file)) : new Dictionary<string, object>(); } catch (Exception) { kept = new Dictionary<string, object>(); } return kept; } }
        private static void Keep(string key, object value) { if (value == null) Kept.Remove(key); else Kept[key] = value; try { Directory.CreateDirectory(Log.Folder); File.WriteAllText(file, Json.Write(Kept)); } catch (Exception e) { Log.Write("settings: " + e.GetType().Name); } }

        public static Begin Chosen { get => Begins.FirstOrDefault(s => s.Id == Json.Text(Kept, "keys")) ?? Begins[0]; set => Keep("keys", value.Id); }

        private static CultureInfo Culture => App.Setting("LANGUAGE") is string asked && asked != "" ? CultureInfo.GetCultureInfo(asked) : CultureInfo.CurrentUICulture;
        /// <summary>Into the language of this Windows; from Japanese for who reads English, else from English.</summary>
        public static string To { get { var has = Json.Text(Kept, "to"); return Languages.To.Contains(has) ? has : Languages.Mine(Culture, Languages.To); } set => Keep("to", value); }
        public static string From { get { var has = Json.Text(Kept, "from"); return Languages.From.Contains(has) ? has : To == "en" ? "ja" : "en"; } set => Keep("from", value); }

        /// <summary>Whether RetroArch's translate key works with this app (Service.cs).</summary>
        public static bool ForRetroArch { get => Kept.TryGetValue("retroarch", out var on) && Equals(on, true); set => Keep("retroarch", value); }

        public static bool StartsWithWindows
        {
            get { using (var key = Registry.CurrentUser.OpenSubKey(Run)) return key?.GetValue(App.Name) != null; }
            set { using (var key = Registry.CurrentUser.CreateSubKey(Run)) if (value) key.SetValue(App.Name, "\"" + Application.ExecutablePath + "\" --tray"); else key.DeleteValue(App.Name, false); }
        }
        /// <summary>The first start after the app was installed: its shortcuts work after a restart too. Its first screen has the switch for it.</summary>
        public static void FirstStart()
        {
            if (Kept.ContainsKey("since") || App.Setting("HOME") != null) return;
            Keep("since", Program.Version);
            if (!Updater.IsStore) StartsWithWindows = true;
        }
        /// <summary>Before the app is removed: nothing of it stays in Windows' own settings.</summary>
        public static void Leave() { StartsWithWindows = false; }
    }
}
