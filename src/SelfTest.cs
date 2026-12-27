using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace SnapAppWindows
{
    /// <summary>The rules, checked on every build: `SnapApp Translate.exe --self-test report.txt` (exit code 0: all right).</summary>
    internal static class SelfTest
    {
        public static int Run(string file)
        {
            var report = new StringBuilder(); int passed = 0, failed = 0;
            void Is(string what, object got, object want) { if (Equals(got, want)) passed++; else { failed++; report.AppendLine("FAILED " + what + ": got <" + got + ">, want <" + want + ">"); } }

            var screen = new Rectangle(0, 0, 1920, 1040); var bar = new Size(400, 56);
            Is("the bar stands under the part", Picker.Place(new Rectangle(300, 200, 600, 300), bar, screen, 10), new Point(400, 510));
            Is("above it at the foot of the screen", Picker.Place(new Rectangle(300, 700, 600, 330), bar, screen, 10), new Point(400, 634));
            Is("inside when the part fills the screen", Picker.Place(screen, bar, screen, 10), new Point(760, 974));

            Is("Japanese into English is one pack", string.Join(" ", Languages.For("ja", "en")), "jaen");
            Is("Korean brings its reader", string.Join(" ", Languages.For("ko", "en")), "koen reader-ko");
            Is("Japanese into Russian goes through English", string.Join(" ", Languages.For("ja", "ru")), "jaen enru");
            Is("and so does Russian into Turkish", string.Join(" ", Languages.For("ru", "tr")), "ruen entr reader-ru");
            foreach (var from in Languages.From) foreach (var to in Languages.To) if (from != to) Is(from + " to " + to + " has its packs", Languages.Bytes(Languages.For(from, to)) > 5_000_000, true);
            foreach (var (culture, want) in new[] { ("de-AT", "de"), ("pt-BR", "pt"), ("zh-Hant-TW", "zh-Hant"), ("zh-CN", "zh-Hans"), ("ja-JP", "ja"), ("he-IL", "en") }) Is("into the language of " + culture, Languages.Mine(CultureInfo.GetCultureInfo(culture), Languages.To), want);

            Lays(Is); Serves(Is);
            using (var a = new Canvas(300, 90)) using (var b = new Canvas(300, 90))
            {
                using (var pen = Graphics.FromHdc(a.Dc)) pen.Clear(Color.Navy); b.From(a, new Rectangle(0, 0, 300, 90));
                Is("the same picture is the same", Watch.Differs(a, b), 0.0);
                using (var pen = Graphics.FromHdc(b.Dc)) pen.FillRectangle(Brushes.White, 0, 0, 150, 90);
                Is("half of it another", Math.Round(Watch.Differs(a, b), 2), 0.5);
            }

            var have = new[] { "en", "de", "pt_BR", "zh_CN", "zh_TW" }.ToList();
            foreach (var (culture, want) in new[] { ("de-AT", "de"), ("pt-BR", "pt_BR"), ("zh-Hant-TW", "zh_TW"), ("ar-SA", "en") }) Is("words of " + culture, Words.Pick(CultureInfo.GetCultureInfo(culture), have), want);
            Words.Load(Path.Combine(Program.Folder, "web"));
            var all = Json.Read(File.ReadAllText(Path.Combine(Program.Folder, "web", "words.json")));
            foreach (var language in all) foreach (var key in ((Dictionary<string, object>)all["en"]).Keys) Is(language.Key + " has " + key, ((Dictionary<string, object>)language.Value).ContainsKey(key), true);
            foreach (var name in new[] { "engine.html", "engine.js", "engine/find.onnx", "engine/read.onnx", "engine/bergamot.wasm", "engine/ort-wasm-simd-threaded.wasm" }) Is(name + " is there", File.Exists(Path.Combine(Program.Folder, "web", name.Replace('/', '\\'))), true);

            Is("newer", Updater.Newer("1.0.10", "1.0.9"), true); Is("not newer", Updater.Newer("1.0.9", "1.0.9"), false);
            // Signed with the release key for this app alone.
            var sha = string.Concat(Enumerable.Repeat("ab", 32));
            const string signature = "zrygS29j6zT9d0NdpijaJxczePjspCn8NA8796Eo/J2ICC72JyH7xEWb/Kq5vY6WdjuqdIOFnq/vUPch/9GKcRUUwg6JeZsW7kveLK4oZz8E68vi4y6JqWmYCJ/mMURAvAEPY+AUw4bmUuTHQRizqfBP2OjGONWEpGruQ+d8aR5Mh4OtGyayWEjD+a8mBJgrbyVn3HIpwMkIMaikMVKKZgqjrtyT/1kdsdf3mb9OWeng3Tl7QrTQGvjHLUPxVrYI/fgGPZYBJC+dsWubYhEReALnKP5XLszA2eFAwCI8U4Kd/KRiEUM7kYqMg9pAfl4MXgO69i19CHS+ingiP+cAClvQyPZLe+deHI8otNChMAvJbd4oEt2imSqHBNkYJ2/xoqRi5/uYQR8lLFEH66HXMJCOCqm4iX3fL89ZZ4QfOMKg8yM8D4YmIdBXPKVSIa2M7ra0F8sG0mH51D60RKn6fKvVSrPUMXjeBdIUNsFhraWljUbdVbfOnngu9ujFGYH2";
            Is("a signed update", Updater.Signed("9.9.9", sha, signature), true); Is("another version under that signature", Updater.Signed("9.9.8", sha, signature), false); Is("another file under that signature", Updater.Signed("9.9.9", sha.Replace("ab", "ac"), signature), false); Is("no signature", Updater.Signed("9.9.9", "00", ""), false);

            report.Insert(0, passed + " of " + (passed + failed) + " rules passed" + Environment.NewLine);
            File.WriteAllText(file, report.ToString());
            return failed == 0 ? 0 : 1;
        }

        /// <summary>What RetroArch asks and gets: its address, its names of languages, and a picture that is clear where nothing is written.</summary>
        private static void Serves(Action<string, object, object> Is)
        {
            var asked = Service.Request.First("POST /live?source_lang=jp&target_lang=en&output=image,png HTTP/1.1\r\nHost: localhost:4404\r\nContent-Length: 5");
            Is("RetroArch's request", asked.Method + asked.Path + Service.Language(asked.Asked("source_lang")) + asked.Asked("target_lang") + asked.Asked("output") + asked.Ours, "POST/livejaenimage,pngTrue");
            Is("a page's request is refused", Service.Request.First("POST / HTTP/1.1\r\nHost: localhost:4404\r\nOrigin: https://example.com").Ours, false);
            Is("and one to another name of this PC", Service.Request.First("POST / HTTP/1.1\r\nHost: example.com:4404").Ours, false);
            Is("an open language", Service.Language(Service.Request.First("POST /?output=image HTTP/1.1").Asked("source_lang")), null);
            foreach (var (wide, times) in new[] { (160, 5), (256, 4), (320, 3), (640, 2), (1280, 1), (1920, 1) }) Is("a picture " + wide + " wide", Service.Times(new Size(wide, 100)), times);
            Is("a game between two bars", Stage.Match(new Rectangle(0, 0, 1024, 896), new Size(1024, 896), new Rectangle(236, 0, 768, 672), new Size(1240, 672)), new Rectangle(236, 0, 768, 672));
            Is("whose own left third is dark", Stage.Match(new Rectangle(256, 0, 768, 896), new Size(1024, 896), new Rectangle(428, 0, 576, 672), new Size(1240, 672)), new Rectangle(236, 0, 768, 672));
            Is("a message over the bars", Stage.Match(new Rectangle(0, 0, 1024, 896), new Size(1024, 896), new Rectangle(10, 0, 994, 672), new Size(1240, 672)), new Rectangle(172, 0, 896, 672));
            Is("a scene all in the dark", Stage.Match(Rectangle.Empty, new Size(1024, 896), Rectangle.Empty, new Size(1920, 1080)), new Rectangle(240, 0, 1440, 1080));
            var says = System.Text.Encoding.ASCII.GetBytes("Bold\0[INFO] Built: Nov 20 2025\n"); Is("the day RetroArch was made", Stage.Day(says, says.Length), new DateTime(2025, 11, 20));
            says = System.Text.Encoding.ASCII.GetBytes("Built: Dec  3 2026\n"); Is("and early in a month", Stage.Day(says, says.Length), new DateTime(2026, 12, 3)); Is("no day", Stage.Day(says, 12), null);
            using (var barred = new Canvas(400, 200)) { using (var pen = Graphics.FromHdc(barred.Dc)) { pen.Clear(Color.Black); pen.FillRectangle(Brushes.SteelBlue, 70, 0, 260, 200); } Is("what is not black", Stage.Inside(barred), new Rectangle(70, 0, 260, 200)); using (var pen = Graphics.FromHdc(barred.Dc)) using (var line = new Pen(Color.FromArgb(0, 255, 0))) pen.DrawRectangle(line, 0, 0, 399, 199); var rest = Stage.Inside(barred); Is("and without RetroArch's green line", rest.X == 70 && rest.Right == 330, true); }
            var one = new Engine.Block { At = new Rectangle(40, 40, 200, 40), Tall = 40, Rows = 1, Text = "?", Said = "Start", Back = Color.FromArgb(10, 20, 90), Ink = Color.White };
            using (var file = new MemoryStream(Overlay.Png(new List<Engine.Block> { one }, new Size(400, 200), "en"))) using (var seen = new Bitmap(file))
            {
                Is("clear where nothing is written", seen.GetPixel(390, 190).A, (byte)0); Is("the words stand on the picture's own colour", seen.GetPixel(230, 60).ToArgb(), one.Back.ToArgb());
                int white = 0; for (int x = 40; x < 240; x++) for (int y = 40; y < 80; y++) if (seen.GetPixel(x, y).GetBrightness() > 0.9 && seen.GetPixel(x, y).A == 255) white++; Is("and can be read", white > 100, true);
            }
        }

        /// <summary>Where translations go: in their own place, on to the right where there is room, smaller or over more rows where there is not, and never out of the part.</summary>
        private static void Lays(Action<string, object, object> Is)
        {
            Engine.Block Text(int x, int y, int w, int h, string said, int rows = 1, bool upright = false) => new Engine.Block { At = new Rectangle(x, y, w, h), Tall = h / (double)rows, Rows = rows, Upright = upright, Text = "?", Said = said, Back = Color.Navy, Ink = Color.White };
            var all = new Size(1000, 400); List<Overlay.Piece> Lay(params Engine.Block[] blocks) => Overlay.Lay(blocks.ToList(), all, "Segoe UI");
            var one = Lay(Text(60, 60, 150, 40, "Start"))[0]; Is("a short one keeps its place and size", one.Box.Contains(new Rectangle(60, 60, 150, 40)) && one.Size > 28, true);
            var wide = Lay(Text(60, 60, 150, 40, "Continue the journey from here"))[0]; Is("a longer row runs on to the right", wide.Box.Width > 300 && wide.Box.Height < 60, true);
            var beside = Lay(Text(60, 60, 150, 40, "Continue the journey from here"), Text(260, 60, 150, 40, "End")); Is("but not over its neighbour", beside[0].Box.Right <= 260, true);
            var rows = Lay(Text(60, 200, 700, 90, "It is said that an old treasure sleeps in the cave ahead. Let us go on, and carefully, because nobody has come back from there in many years.", 2))[0]; Is("two rows keep to their room", rows.Box.Right <= 1000 && rows.Box.Bottom <= 400 && rows.Box.Height < 150, true);
            var foot = Lay(Text(700, 370, 290, 28, "A sentence that is a good deal longer than the place there is for it at the foot of the picture, and then some more of it."))[0]; Is("nothing goes out of the part", foot.Box.Bottom <= 400 && foot.Box.X >= 0, true);
            Is("nothing is drawn where there is nothing", Lay().Count, 0);
        }
    }
}
