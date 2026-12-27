using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace SnapAppWindows
{
    /// <summary>
    /// The languages: which there are (web/languages.json), which are on this PC, and fetching the ones someone chose. Each is
    /// a pack of a few files, checked against the sums the app carries before it is used. After that it needs no internet.
    /// </summary>
    internal static class Languages
    {
        public static readonly string Folder = Path.Combine(Log.Folder, "Languages");
        private static Dictionary<string, object> list;
        private static Dictionary<string, object> List => list ?? (list = Json.Read(File.ReadAllText(Path.Combine(Program.Folder, "web", "languages.json"))));
        private static Dictionary<string, object> Pack(string name) => (Dictionary<string, object>)((Dictionary<string, object>)List["packs"])[name];
        private static string[] Names(string key) => ((System.Collections.ArrayList)List[key]).Cast<string>().ToArray();

        /// <summary>What it reads, and what it translates into.</summary>
        public static string[] From => Names("from");
        public static string[] To => Names("to");

        /// <summary>The packs for one language into another: straight when one of them is English, through English when not, and the reader of its alphabet.</summary>
        public static List<string> For(string from, string to)
        {
            var need = from == "en" || to == "en" ? new List<string> { from + to } : new List<string> { from + "en", "en" + to };
            if (((Dictionary<string, object>)List["readers"]).TryGetValue(from, out var reader)) need.Add((string)reader);
            return need;
        }
        public static bool Has(string pack) => File.Exists(Path.Combine(Folder, pack, "parts.json"));
        public static List<string> Missing(string from, string to) => For(from, to).Where(p => !Has(p)).ToList();
        public static long Bytes(IEnumerable<string> packs) => packs.Sum(p => Convert.ToInt64(Pack(p)["bytes"]));

        /// <summary>The language of this Windows, as this list names it.</summary>
        public static string Mine(CultureInfo culture, string[] have)
        {
            var name = culture.Name; var two = culture.TwoLetterISOLanguageName;
            if (two == "zh") return name.Contains("Hant") || name.EndsWith("TW") || name.EndsWith("HK") || name.EndsWith("MO") ? "zh-Hant" : "zh-Hans";
            return have.Contains(two) ? two : "en";
        }

        /// <summary>Fetches packs one after another; says how many hundredths of all of it are here.</summary>
        public static async Task Get(List<string> packs, Action<int> here, CancellationToken stop)
        {
            long all = Math.Max(1, Bytes(packs)), done = 0; var said = -1;
            using (var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan })
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd(App.Agent + "/" + Program.Version);
                foreach (var pack in packs)
                {
                    Directory.CreateDirectory(Folder); var file = Path.Combine(Folder, pack + ".part");
                    using (var answer = await http.GetAsync((App.Setting("PACKS") ?? (string)List["release"]) + pack + ".zip", HttpCompletionOption.ResponseHeadersRead, stop).ConfigureAwait(false))
                    {
                        answer.EnsureSuccessStatusCode();
                        using (var from = await answer.Content.ReadAsStreamAsync().ConfigureAwait(false)) using (var to = File.Create(file))
                        {
                            var some = new byte[1 << 17]; int n;
                            while ((n = await Within(from.ReadAsync(some, 0, some.Length, stop)).ConfigureAwait(false)) > 0)
                            {
                                to.Write(some, 0, n); done += n; int now = (int)Math.Min(99, done * 100 / all); if (now != said) here(said = now);
                            }
                        }
                    }
                    Unpack(pack, file); File.Delete(file);
                }
            }
            here(100);
        }

        /// <summary>A line that says nothing for half a minute has gone.</summary>
        private static async Task<int> Within(Task<int> read) => await Task.WhenAny(read, Task.Delay(30_000)).ConfigureAwait(false) == read ? await read.ConfigureAwait(false) : throw new IOException("the line went quiet");

        /// <summary>Only the files the app knows, each with the sum it knows; the list of its parts last, since that says the pack is whole.</summary>
        private static void Unpack(string pack, string file)
        {
            var home = Path.Combine(Folder, pack); var sums = (Dictionary<string, object>)Pack(pack)["files"];
            if (Directory.Exists(home)) Directory.Delete(home, true); Directory.CreateDirectory(home);
            using (var zip = ZipFile(file))
                foreach (var one in sums)
                {
                    var from = zip.GetEntry(one.Key) ?? throw new InvalidDataException(pack + " lacks " + one.Key); var to = Path.Combine(home, one.Key);
                    using (var s = from.Open()) using (var t = File.Create(to)) s.CopyTo(t);
                    using (var s = File.OpenRead(to)) using (var sha = SHA256.Create()) if (string.Concat(sha.ComputeHash(s).Select(x => x.ToString("x2"))) != (string)one.Value) { s.Dispose(); Directory.Delete(home, true); throw new InvalidDataException(pack + "/" + one.Key + " is not the one it should be"); }
                }
            File.WriteAllText(Path.Combine(home, "parts.json"), Json.Write(sums.Keys.ToArray()));
        }
        private static ZipArchive ZipFile(string file) => new ZipArchive(File.OpenRead(file), ZipArchiveMode.Read, false);
    }
}
