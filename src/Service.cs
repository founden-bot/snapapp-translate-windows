using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace SnapAppWindows
{
    /// <summary>
    /// RetroArch's AI Service, on this PC: RetroArch sends the picture of the game when someone presses its translate key, and
    /// gets the translation back as a picture to lay over it (https://docs.libretro.com/guides/ai-service/). It listens on
    /// RetroArch's own standard address, only while the switch in the window is on, and only to programs on this PC.
    /// http://localhost:4404 translates once; http://localhost:4404/live goes on until the key is pressed again.
    /// </summary>
    internal sealed class Service : IDisposable
    {
        public const int Port = 4404; public const string Address = "http://localhost:4404";
        private const int Most = 96 << 20; // a picture of an 8K screen, as text

        public sealed class Ask { public string From, To; public bool Image, Text, Sound, Live; public Bitmap Picture; }
        /// <summary>What RetroArch gets: a picture, a text, or the reason why there is neither.</summary>
        public sealed class Reply { public byte[] Image; public string Text, Error; public bool Goes; }

        private readonly Func<Ask, Task<Reply>> work; private readonly List<TcpListener> ears = new List<TcpListener>(); private bool over;
        /// <summary>Whether it could take its address. Another program may have it.</summary>
        public bool Up { get; }

        public Service(Func<Ask, Task<Reply>> work)
        {
            this.work = work;
            foreach (var where in new[] { IPAddress.Loopback, IPAddress.IPv6Loopback }) // "localhost" is either of them
                try { var ear = new TcpListener(where, Port) { ExclusiveAddressUse = true }; ear.Start(8); ears.Add(ear); var _ = Hear(ear); }
                catch (SocketException e) { Log.Write("service: " + where + " " + e.SocketErrorCode); if (where.Equals(IPAddress.Loopback)) return; }
            Up = true;
        }
        public void Dispose() { over = true; foreach (var ear in ears) ear.Stop(); }

        private async Task Hear(TcpListener ear)
        {
            while (!over)
                try { var line = await ear.AcceptTcpClientAsync().ConfigureAwait(false); var _ = Task.Run(() => Serve(line)); }
                catch (Exception e) when (e is ObjectDisposedException || e is SocketException || e is InvalidOperationException) { if (over) return; await Task.Delay(200).ConfigureAwait(false); }
        }

        private async Task Serve(TcpClient line)
        {
            using (line)
                try
                {
                    line.NoDelay = true; var stream = line.GetStream();
                    var reading = Request.Read(stream); if (await Task.WhenAny(reading, Task.Delay(20_000)).ConfigureAwait(false) != reading) return;
                    var request = await reading.ConfigureAwait(false); if (request == null) return;
                    if (!request.Ours) { await Write(stream, "403 Forbidden", "{}").ConfigureAwait(false); return; }
                    if (request.Method != "POST") { await Write(stream, "200 OK", Json.Write(new { app = App.Name, version = Program.Version })).ConfigureAwait(false); return; }
                    Reply reply; Ask ask = null;
                    try { ask = Read(request); reply = await work(ask).ConfigureAwait(false); }
                    catch (Exception e) { Log.Write("service: " + e.GetType().Name + " " + e.Message); reply = new Reply { Error = Words.Get("failed") }; }
                    finally { ask?.Picture?.Dispose(); }
                    await Write(stream, "200 OK", Say(reply)).ConfigureAwait(false);
                }
                catch (Exception e) when (e is IOException || e is SocketException || e is ObjectDisposedException) { }
                catch (Exception e) { Log.Write("service: " + e.GetType().Name + " " + e.Message); }
        }

        private static string Say(Reply reply)
        {
            var says = new Dictionary<string, object>();
            if (reply.Error != null) says["error"] = reply.Error;
            if (reply.Image != null) says["image"] = Convert.ToBase64String(reply.Image);
            if (reply.Text != null) says["text"] = reply.Text;
            if (reply.Goes) says["auto"] = "auto";
            return Json.Write(says);
        }
        private static async Task Write(Stream to, string status, string body)
        {
            var bytes = Encoding.UTF8.GetBytes(body); var head = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: application/json\r\nContent-Length: " + bytes.Length + "\r\nConnection: close\r\n\r\n");
            await to.WriteAsync(head, 0, head.Length).ConfigureAwait(false); await to.WriteAsync(bytes, 0, bytes.Length).ConfigureAwait(false); await to.FlushAsync().ConfigureAwait(false);
        }

        internal static Ask Read(Request request)
        {
            var says = Json.Read(request.Body); var wants = (request.Asked("output") ?? "image").Split(',').SelectMany(w => new[] { "image", "sound", "text" }.Where(k => w.Contains(k))).ToList();
            // Its picture is of a game: a small one is made larger, so that its letters are large enough to read and the translation has room.
            using (var sent = new MemoryStream(Convert.FromBase64String(Json.Text(says, "image") ?? ""))) using (var small = new Bitmap(sent))
                return new Ask { From = Language(request.Asked("source_lang")), To = Language(request.Asked("target_lang")), Image = wants.Contains("image"), Text = wants.Contains("text"), Sound = wants.Contains("sound"), Live = request.Path.TrimEnd('/').EndsWith("/live"), Picture = Larger(small) };
        }

        /// <summary>RetroArch's name of a language as this app's; null when RetroArch leaves it open.</summary>
        internal static string Language(string theirs) { switch (theirs) { case null: case "": return null; case "jp": return "ja"; case "zh-CN": case "zh": return "zh-Hans"; case "zh-TW": return "zh-Hant"; case "no": return "nb"; default: return theirs; } }

        internal static int Times(Size of) => Math.Max(1, Math.Min(5, (int)Math.Round(1100.0 / Math.Max(1, of.Width))));
        private static Bitmap Larger(Bitmap small)
        {
            int times = Times(small.Size); var large = new Bitmap(small.Width * times, small.Height * times, PixelFormat.Format32bppRgb);
            using (var pen = Graphics.FromImage(large)) { pen.InterpolationMode = InterpolationMode.HighQualityBicubic; pen.PixelOffsetMode = PixelOffsetMode.Half; using (var edge = new ImageAttributes()) { edge.SetWrapMode(WrapMode.TileFlipXY); pen.DrawImage(small, new Rectangle(Point.Empty, large.Size), 0, 0, small.Width, small.Height, GraphicsUnit.Pixel, edge); } }
            return large;
        }

        /// <summary>One request: its first line, its headers and its text, and nothing longer than a picture can be.</summary>
        internal sealed class Request
        {
            public string Method, Path, Query, Body; public readonly Dictionary<string, string> Heads = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            private string Head(string name) => Heads.TryGetValue(name, out var value) ? value : null;
            /// <summary>A program on this PC, never a web page: a browser says where a page's request comes from, or asks for another host's name.</summary>
            public bool Ours => Head("Origin") == null && Head("Sec-Fetch-Site") == null && new[] { "localhost", "127.0.0.1", "[::1]" }.Contains((Head("Host") ?? "localhost").Replace(":" + Port, "").Trim().ToLowerInvariant());
            public string Asked(string key) => Query.Split('&').Select(p => p.Split(new[] { '=' }, 2)).Where(p => p.Length == 2 && p[0] == key).Select(p => Uri.UnescapeDataString(p[1])).FirstOrDefault();

            public static Request First(string head)
            {
                var lines = head.Split(new[] { "\r\n" }, StringSplitOptions.None); var first = lines[0].Split(' '); if (first.Length < 2) return null;
                var path = first[1].Split(new[] { '?' }, 2); var request = new Request { Method = first[0], Path = path[0], Query = path.Length == 2 ? path[1].Replace("?", "&") : "" };
                foreach (var line in lines.Skip(1)) { int at = line.IndexOf(':'); if (at > 0) request.Heads[line.Substring(0, at).Trim()] = line.Substring(at + 1).Trim(); }
                return request;
            }
            public static async Task<Request> Read(Stream from)
            {
                var some = new byte[1 << 16]; var all = new MemoryStream(); int end = -1;
                while (end < 0)
                {
                    int n = await from.ReadAsync(some, 0, some.Length).ConfigureAwait(false); if (n == 0) return null; all.Write(some, 0, n);
                    var has = all.GetBuffer(); for (int i = Math.Max(0, (int)all.Length - n - 3); i + 3 < all.Length; i++) if (has[i] == 13 && has[i + 1] == 10 && has[i + 2] == 13 && has[i + 3] == 10) { end = i; break; }
                    if (end < 0 && all.Length > 1 << 15) return null;
                }
                var request = First(Encoding.ASCII.GetString(all.GetBuffer(), 0, end)); if (request == null || !request.Ours) return request;
                int length = int.TryParse(request.Head("Content-Length"), out int said) ? said : 0; if (length < 0 || length > Most) return null;
                if (request.Head("Expect") != null) { var go = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n"); await from.WriteAsync(go, 0, go.Length).ConfigureAwait(false); }
                while (all.Length < end + 4 + length) { int n = await from.ReadAsync(some, 0, some.Length).ConfigureAwait(false); if (n == 0) return null; all.Write(some, 0, n); }
                request.Body = Encoding.UTF8.GetString(all.GetBuffer(), end + 4, length); return request;
            }
        }
    }
}
