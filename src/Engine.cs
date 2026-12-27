using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

namespace SnapAppWindows
{
    /// <summary>
    /// Reads a picture and translates it, on this PC: a page nobody sees (web/engine.html) runs the reader and the translator,
    /// and gets the picture and the languages from here. It is there from the first translation until nobody has used it a while.
    /// </summary>
    internal sealed class Engine : PageWindow
    {
        /// <summary>One text in the picture: where it is, what it says, what that is in the other language, and its colours.</summary>
        public sealed class Block { public Rectangle At; public double Tall; public int Rows; public bool Upright; public string Text, Said; public Color Back, Ink; }
        /// <summary>Kind: "said", "locked" (the free ones are used up) or "failed".</summary>
        public sealed class Answer { public string Kind, Why; public bool Pro; public int Left, Ms, Carried; public List<Block> Blocks = new List<Block>(); }

        private readonly Dictionary<int, byte[]> pictures = new Dictionary<int, byte[]>();
        private readonly Dictionary<int, TaskCompletionSource<Answer>> waiting = new Dictionary<int, TaskCompletionSource<Answer>>();
        private readonly TaskCompletionSource<bool> ready = new TaskCompletionSource<bool>();
        private int count;
        /// <summary>At most four of this PC's processors, and never more than half of them: a game needs the rest.</summary>
        private static readonly int threads = Math.Max(1, Math.Min(4, Environment.ProcessorCount / 2));
        public DateTime Used { get; private set; } = DateTime.UtcNow;
        /// <summary>Whether it may use more than one processor, for the tests.</summary>
        public bool Shares { get; private set; }

        public Engine() : base("engine.html", new Size(200, 120), new Size(10, 10))
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; Location = new Point(-31000, -31000); Text = "Engine"; // not the name of the window people see
            Load += async (s, e) => { if (!await Open()) ready.TrySetResult(false); };
            FormClosed += (s, e) => { ready.TrySetResult(false); foreach (var one in waiting.Values.ToArray()) one.TrySetResult(new Answer { Kind = "failed", Why = "closed" }); };
        }
        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams { get { var p = base.CreateParams; p.ExStyle |= Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW; return p; } }

        /// <summary>Everything the page asks for comes from here, with the two headers that let it use more than one processor.</summary>
        protected override void Opened(CoreWebView2 web)
        {
            web.ClearVirtualHostNameToFolderMapping(new Uri(App.Origin).Host); // a mapped folder answers first, without those headers and without the languages
            web.AddWebResourceRequestedFilter(App.Origin + "/*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
            web.WebResourceRequested += (s, e) =>
            {
                var path = Uri.UnescapeDataString(new Uri(e.Request.Uri).AbsolutePath).TrimStart('/'); Stream body = null;
                if (path.StartsWith("picture/", StringComparison.Ordinal)) { if (int.TryParse(path.Substring(8), out int id) && pictures.TryGetValue(id, out var picture)) { pictures.Remove(id); body = new MemoryStream(picture, false); } }
                else
                {
                    var root = Path.GetFullPath(path.StartsWith("languages/", StringComparison.Ordinal) ? Languages.Folder : Path.Combine(Program.Folder, "web")) + "\\";
                    var file = Path.GetFullPath(Path.Combine(root, path.StartsWith("languages/", StringComparison.Ordinal) ? path.Substring(10) : path));
                    if (file.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(file)) body = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
                }
                e.Response = web.Environment.CreateWebResourceResponse(body, body == null ? 404 : 200, body == null ? "Not found" : "OK", "Content-Type: " + Kind(path) + "\r\nCross-Origin-Opener-Policy: same-origin\r\nCross-Origin-Embedder-Policy: require-corp\r\nCross-Origin-Resource-Policy: same-origin\r\nCache-Control: no-store");
            };
        }
        private static string Kind(string path) { switch (Path.GetExtension(path)) { case ".html": return "text/html; charset=utf-8"; case ".js": case ".mjs": return "text/javascript; charset=utf-8"; case ".json": return "application/json"; case ".wasm": return "application/wasm"; default: return "application/octet-stream"; } }

        protected override Task Heard(Dictionary<string, object> m)
        {
            int Number(string key) => m.TryGetValue(key, out var v) ? Convert.ToInt32(v) : 0; bool Yes(string key) => m.TryGetValue(key, out var v) && Equals(v, true);
            switch (Json.Text(m, "t"))
            {
                case "ready": Shares = Yes("threads"); ready.TrySetResult(true); break;
                case "failed": case "locked": case "said":
                    var answer = new Answer { Kind = Json.Text(m, "t"), Why = Json.Text(m, "why"), Pro = Yes("pro"), Left = Number("left"), Ms = Number("ms"), Carried = Number("carried") };
                    if (answer.Why != null) Log.Write("engine: " + answer.Why);
                    if (m.TryGetValue("blocks", out var all)) foreach (Dictionary<string, object> b in (System.Collections.ArrayList)all)
                    {
                        int N(string key) => Convert.ToInt32(b[key]);
                        answer.Blocks.Add(new Block { At = new Rectangle(N("x"), N("y"), N("w"), N("h")), Tall = Convert.ToDouble(b["tall"]), Rows = N("count"), Upright = Equals(b["upright"], true), Text = (string)b["text"], Said = (string)b["said"], Back = ColorTranslator.FromHtml((string)b["back"]), Ink = ColorTranslator.FromHtml((string)b["ink"]) });
                    }
                    if (waiting.TryGetValue(Number("id"), out var who)) who.TrySetResult(answer);
                    break;
            }
            return Task.CompletedTask;
        }

        /// <summary>Gets everything ready, so that the first translation does not wait for it.</summary>
        public async Task Warm(string from, string to) { Used = DateTime.UtcNow; if (await ready.Task) Tell(new { t = "warm", from, to, threads }); }

        /// <param name="first">Someone asked for this one: it counts as one of the free ones. The next pictures of a live run do not.</param>
        public async Task<Answer> Read(Canvas picture, string from, string to, bool first, bool live)
        {
            Used = DateTime.UtcNow;
            if (!await ready.Task) return new Answer { Kind = "failed", Why = "no engine" };
            var points = new byte[picture.Width * picture.Height * 4]; Marshal.Copy(picture.Bits, points, 0, points.Length);
            int id = ++count; var done = new TaskCompletionSource<Answer>(); pictures[id] = points; waiting[id] = done;
            Tell(new { t = "read", id, w = picture.Width, h = picture.Height, from, to, first, live, threads });
            var answer = await Task.WhenAny(done.Task, Task.Delay(60_000)) == done.Task ? done.Task.Result : new Answer { Kind = "failed", Why = "no answer" };
            waiting.Remove(id); pictures.Remove(id); Used = DateTime.UtcNow;
            return answer;
        }
    }
}
