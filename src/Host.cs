using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace SnapAppWindows
{
    /// <summary>
    /// The app as it stands next to the clock: it waits for its shortcuts, has a part of the screen picked, reads and translates
    /// it, and shows the translation over it, once or for as long as that part goes on changing.
    /// </summary>
    internal sealed class Host : ApplicationContext
    {
        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint with, uint key);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hwnd, int id);
        [DllImport("dwmapi.dll")] private static extern int DwmFlush();

        /// <summary>What is free (billing-plans.json, windowsTranslate).</summary>
        private static readonly Dictionary<string, object> free = Json.Read(File.ReadAllText(Path.Combine(Program.Folder, "web", "free.json")));
        private static int Free(string key) => Convert.ToInt32(free[key]);

        private readonly NotifyIcon icon; private readonly HotKeys keys; private readonly Control home = new Control();
        private Engine engine; private Picker picker; private Overlay overlay; private FloatBar bar; private MainWindow window; private Timer leaving, still;
        private Rectangle part; private List<Engine.Block> blocks = new List<Engine.Block>(); private bool original, live; private int run; // each translation begins a run; what an older one still brings is not shown
        private Task<string> update; private readonly Timer daily = new Timer { Interval = 60_000 }; private int minutes;
        public bool Taken { get; private set; }

        public Host(bool quiet)
        {
            home.CreateControl(); var _ = home.Handle; // what other threads hand their work to
            keys = new HotKeys(which => { switch (which) { case 0: Pick(); break; case 1: Again(); break; case 2: Live(); break; case 3: Turn(); break; } }); Choose(Settings.Chosen);
            var menu = new ContextMenuStrip();
            menu.Items.Add(Words.Get("pick"), null, (s, e) => Pick()).Font = new Font(menu.Font, FontStyle.Bold);
            menu.Items.Add(Words.Get("open"), null, (s, e) => Open()); menu.Items.Add(new ToolStripSeparator()); menu.Items.Add(Words.Get("quit"), null, (s, e) => Quit());
            icon = new NotifyIcon { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath), Text = Words.Get("appShort"), ContextMenuStrip = menu, Visible = true };
            icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Pick(); };
            update = Updater.Look(); daily.Tick += (s, e) => Renew(); daily.Start();
            if (Settings.ForRetroArch) Serve(true);
            if (!quiet) Open();
        }

        // ---------- RetroArch ----------
        private Service service; private readonly SemaphoreSlim turn = new SemaphoreSlim(1); private DateTime asked, began; private Canvas seen; private Service.Reply shown; private bool counted; private List<Engine.Block> laid; private Rectangle spot; private Size whole;
        /// <summary>Whether RetroArch's address is another program's.</summary>
        public bool Deaf { get; private set; }
        public void Serve(bool on)
        {
            Settings.ForRetroArch = on; service?.Dispose(); service = null; Deaf = false; if (!on) return;
            service = new Service(ask => { var done = new TaskCompletionSource<Service.Reply>(); Post(async () => { await turn.WaitAsync(); try { done.TrySetResult(await Answer(ask)); } catch (Exception e) { done.TrySetException(e); } finally { turn.Release(); } }); return done.Task; });
            if (!service.Up) { service.Dispose(); service = null; Deaf = true; }
        }

        /// <summary>
        /// The answer as large as RetroArch shows it, so that its letters are sharp, and where the game stands in its window.
        /// Null when it was drawn so before and the window is as it was.
        /// </summary>
        private byte[] Drawn(List<Engine.Block> blocks, Canvas game, bool look, bool anew, string to)
        {
            if (!Stage.Find(game, look, out var all, out var at, out bool moved)) { all = new Size(game.Width, game.Height); at = new Rectangle(Point.Empty, all); }
            if (moved) { laid = blocks; whole = Size.Empty; return Overlay.Png(new List<Engine.Block>(), new Size(game.Width, game.Height), to); }
            if (all == whole && at == spot) { if (!anew) return null; } else Log.Write($"RetroArch: {all.Width}x{all.Height}, the game at {at.X},{at.Y} {at.Width}x{at.Height}");
            laid = blocks; whole = all; spot = at;
            double x = (double)at.Width / game.Width, y = (double)at.Height / game.Height;
            return Overlay.Png(blocks.Select(b => new Engine.Block { At = new Rectangle(at.X + (int)Math.Round(b.At.X * x), at.Y + (int)Math.Round(b.At.Y * y), (int)Math.Round(b.At.Width * x), (int)Math.Round(b.At.Height * y)), Tall = b.Tall * y, Rows = b.Rows, Upright = b.Upright, Text = b.Text, Said = b.Said, Back = b.Back, Ink = b.Ink }).ToList(), all, to);
        }

        /// <summary>One picture of a game from RetroArch. Pressed once is one translation; its live runs count and end as this app's own do.</summary>
        private async Task<Service.Reply> Answer(Service.Ask ask)
        {
            var now = DateTime.UtcNow; bool goes = ask.Live && now - asked < TimeSpan.FromSeconds(12); if (!goes) { began = now; counted = false; }
            using (var picture = new Canvas(ask.Picture.Width, ask.Picture.Height))
            {
                using (var pen = Graphics.FromHdc(picture.Dc)) pen.DrawImageUnscaled(ask.Picture, 0, 0);
                // RetroArch keeps an error to itself, and lays a picture over the game in every one of its modes.
                Service.Reply Sorry(string why, string error = null)
                {
                    asked = DateTime.MinValue; laid = null; whole = Size.Empty; bool there = Stage.Find(picture, !goes, out var all, out var at, out _); if (!there) { all = new Size(picture.Width, picture.Height); at = new Rectangle(Point.Empty, all); }
                    return new Service.Reply { Error = error ?? why, Image = ask.Image || !ask.Text ? Overlay.Note(why, all, at) : null, Text = ask.Text ? why : null };
                }
                string from = ask.From ?? Settings.From, to = ask.To ?? Settings.To; if (from == to && ask.To == null) to = Settings.To == from ? "en" : Settings.To;
                if (!Languages.From.Contains(from) || !Languages.To.Contains(to) || from == to || Languages.Missing(from, to).Count > 0) return Sorry(Words.Get("retroLanguage"));
                if (!ask.Image && !ask.Text) return Sorry(Words.Get("retroMode"));
                bool same = goes && seen != null && shown != null && seen.Width == picture.Width && seen.Height == picture.Height && Watch.Differs(picture, seen) < 0.0015;
                if (!same)
                {
                    var answer = await Reader().Read(picture, from, to, !counted, ask.Live); Told(answer, ask.Live); counted |= answer.Blocks.Count > 0;
                    if (answer.Kind == "locked") return Sorry(Words.Get("locked", Free("translations")) + ". " + Words.Get("retroPro"));
                    if (answer.Kind != "said") { engine?.Close(); return Sorry(Words.Get("failed")); }
                    if (ask.Live && !answer.Pro && now - began > TimeSpan.FromMinutes(Free("liveMinutes"))) return Sorry(Words.Get("liveEnded", Free("liveMinutes")) + ". " + Words.Get("retroPro"));
                    if (answer.Blocks.Count == 0 && !ask.Live) return Sorry(Words.Get("noText"), "No text found."); // RetroArch knows these words
                    shown = new Service.Reply { Goes = ask.Live, Image = ask.Image ? Drawn(answer.Blocks, picture, !goes, true, to) : null, Text = ask.Text ? string.Join("\n", answer.Blocks.Select(b => b.Said)) : null };
                    if (seen == null || seen.Width != picture.Width || seen.Height != picture.Height) { seen?.Dispose(); seen = new Canvas(picture.Width, picture.Height); }
                    seen.From(picture, new Rectangle(0, 0, picture.Width, picture.Height));
                }
                else
                {
                    if (ask.Image && laid != null) { var moved = Drawn(laid, picture, false, false, to); if (moved != null) shown = new Service.Reply { Goes = true, Image = moved, Text = shown.Text }; }
                    await Task.Delay(250); // RetroArch asks again at once: nothing new to say, so let the game have the processor
                }
                asked = ask.Live ? DateTime.UtcNow : DateTime.MinValue; return shown;
            }
        }

        public void Post(Action what) { try { home.BeginInvoke(what); } catch (InvalidOperationException) { } }
        public void Choose(Settings.Begin chosen) { Settings.Chosen = chosen; Taken = !keys.Set(chosen.With); }
        private static string Keys(int which) => Settings.Chosen.Id + "+" + Settings.Keys4[which].Key;

        // ---------- the engine ----------
        private Engine Reader()
        {
            if (engine == null || engine.IsDisposed) { engine = new Engine(); engine.FormClosed += (s, e) => engine = null; engine.Show(); }
            return engine;
        }
        /// <summary>The chosen languages are here: the first translation need not wait for them to be read from the disk.</summary>
        public async void Warm() { if (Languages.Missing(Settings.From, Settings.To).Count == 0) try { await Reader().Warm(Settings.From, Settings.To); } catch (Exception e) { Log.Write("warm: " + e.GetType().Name); } }

        /// <summary>The languages first: without them there is nothing to translate with, and the window says how to get them.</summary>
        private bool Able() { if (Languages.Missing(Settings.From, Settings.To).Count == 0) return true; Open(); return false; }

        // ---------- once ----------
        public async void Pick()
        {
            if (picker != null || !Able()) return;
            End(); Warm();
            bool hid = window != null && window.Visible && window.WindowState != FormWindowState.Minimized;
            if (hid) { window.Hide(); await Task.Delay(220); } // so that it is not in the picture
            if (picker != null) return;
            try { picker = new Picker(); } catch (Exception e) { Log.Write("pick: " + e); if (hid) window?.Front(); return; }
            picker.Chosen += where => Post(async () =>
            {
                var held = picker; if (held == null) return; picker = null;
                if (where.IsEmpty) { held.Close(); held.Dispose(); if (hid) window?.Front(); return; }
                using (var picture = held.Part(where)) { held.Close(); held.Dispose(); part = where; await Once(picture); }
            });
            picker.Show();
        }

        /// <summary>The same part, as it is now.</summary>
        public async void Again()
        {
            if (picker != null || !Able()) return;
            if (part.IsEmpty) { Pick(); return; }
            End(); await Task.Delay(40); DwmFlush();
            using (var picture = new Canvas(part.Width, part.Height)) { picture.Take(part.Location); await Once(picture); }
        }

        private async Task Once(Canvas picture)
        {
            int mine = ++run; original = live = false; blocks = new List<Engine.Block>();
            Bar(Words.Get("reading"));
            var answer = await Reader().Read(picture, Settings.From, Settings.To, true, false);
            Told(answer, false); if (mine != run) return;
            if (!Good(answer)) return;
            if (answer.Blocks.Count == 0) { Bar(Words.Get("noText"), 4500, Button("live"), Button("close")); return; }
            blocks = answer.Blocks; Show(); OnceBar(answer.Pro ? null : Words.Get("freeLeft", answer.Left));
            Leave(picture, mine);
        }

        private void OnceBar(string line = null) => Bar(line ?? Words.Get("done"), 0, Button("live"), Button("copy"), Button(original ? "translation" : "original"), Button("close"));

        /// <summary>A translation that stands over something else than what it translates is worse than none: it goes when what is under it has gone.</summary>
        private void Leave(Canvas read, int mine)
        {
            still?.Dispose(); still = null; if (overlay == null || !overlay.Unseen) return;
            var was = new Canvas(read.Width, read.Height); was.From(read, new Rectangle(0, 0, read.Width, read.Height));
            still = new Timer { Interval = 700 }; still.Disposed += (s, e) => was.Dispose();
            still.Tick += (s, e) => { if (mine != run || live) { still?.Dispose(); still = null; return; } using (var now = new Canvas(was.Width, was.Height)) { now.Take(part.Location); if (Watch.Differs(now, was) > 0.45) End(); } };
            still.Start();
        }

        // ---------- live ----------
        /// <summary>Goes on translating the part that was picked last, or stops doing so.</summary>
        public void Live()
        {
            if (picker != null || !Able()) return;
            if (live) { End(); Note(Words.Get("liveOff")); return; }
            if (part.IsEmpty) part = Desk.ScreenAt(Cursor.Position, out _);
            var going = Follow();
        }

        private async Task Follow()
        {
            int mine = ++run; live = true; original = false; still?.Dispose(); still = null; bool first = true, told = false; int same = 0; var until = DateTime.UtcNow.AddMinutes(Free("liveMinutes")); string before = null;
            Bar(Words.Get("liveOn", Keys(2)), 6000, Button("original"), Button("stop"));
            using (Canvas now = new Canvas(part.Width, part.Height), last = new Canvas(part.Width, part.Height))
                while (mine == run)
                {
                    Take(now);
                    if (!first && Watch.Differs(now, last) < 0.0015) { await Task.Delay(140); continue; }
                    for (int i = 0; i < 4 && !first; i++) // letters that appear one by one, a menu that slides in: let it finish
                    {
                        using (var then = new Canvas(part.Width, part.Height)) { await Task.Delay(130); if (mine != run) return; Take(then); var moves = Watch.Differs(then, now); now.From(then, new Rectangle(Point.Empty, part.Size)); if (moves < 0.0015) break; }
                    }
                    last.From(now, new Rectangle(Point.Empty, part.Size)); var began = DateTime.UtcNow;
                    var answer = await Reader().Read(now, Settings.From, Settings.To, first, true); Told(answer, true);
                    if (mine != run) return;
                    if (!Good(answer)) return;
                    if (!told && !answer.Pro) { told = true; Bar(Words.Get("liveOn", Keys(2)) + "  " + Words.Get("freeLeft", answer.Left), 7000, Button("original"), Button("stop")); }
                    first = first && answer.Blocks.Count == 0; blocks = answer.Blocks; Show();
                    if (!answer.Pro && DateTime.UtcNow > until) { End(); Bar(Words.Get("liveEnded", Free("liveMinutes")), 0, new FloatBar.Button { Name = "pro", Word = Words.Get("getPro"), Main = true }, Button("close")); return; }
                    // A picture behind the words that never stands still brings the same words again and again: ask less often.
                    var says = string.Join("\n", blocks.Select(b => b.Text)); same = says == before ? Math.Min(6, same + 1) : 0; before = says;
                    await Task.Delay(Math.Max(120 + same * 180, (int)((DateTime.UtcNow - began).TotalMilliseconds * 0.7)));
                }
        }

        private void Take(Canvas to)
        {
            bool aside = overlay != null && overlay.Visible && !overlay.Unseen;
            if (aside) { overlay.Opacity = 0; DwmFlush(); DwmFlush(); }
            to.Take(part.Location);
            if (aside) overlay.Opacity = 1;
        }

        // ---------- what is shown ----------
        private void Show()
        {
            if (overlay == null || overlay.Bounds != part) { overlay?.Close(); overlay = new Overlay(part, Settings.To); overlay.Put(blocks); if (!original) overlay.Show(); return; }
            overlay.Put(blocks); if (overlay.Visible == original) overlay.Visible = !original;
        }

        /// <summary>The original again, and back.</summary>
        public void Turn()
        {
            if (overlay == null) return;
            original = !original; overlay.Visible = !original;
            if (live) Bar(Words.Get("liveOn", Keys(2)), 5000, Button(original ? "translation" : "original"), Button("stop")); else OnceBar();
        }

        /// <summary>Whether there is something to show; if not, says why.</summary>
        private bool Good(Engine.Answer answer)
        {
            if (answer.Kind == "said") return true;
            End();
            if (answer.Kind == "locked") { Bar(Words.Get("locked", Free("translations")), 0, new FloatBar.Button { Name = "pro", Word = Words.Get("getPro"), Main = true }, Button("close")); }
            else { Note(Words.Get("failed")); engine?.Close(); }
            return false;
        }

        private void End() { run++; live = original = false; still?.Dispose(); still = null; overlay?.Close(); overlay = null; Bar(null); }

        private static FloatBar.Button Button(string name) => new FloatBar.Button { Name = name, Word = Words.Get(name) };
        private void Note(string line) => Bar(line, 4000);
        /// <summary>Where the part takes the whole screen the bar has to stand in it: then where it covers the least of the translation.</summary>
        private Point Beside(Point at, Size bar, Rectangle screen)
        {
            if (overlay == null || original || overlay.Under(new Rectangle(at, bar)) == 0) return at;
            int left = screen.X + 16, middle = screen.X + (screen.Width - bar.Width) / 2, right = screen.Right - bar.Width - 16, top = screen.Y + 16, bottom = screen.Bottom - bar.Height - 16;
            return new[] { at, new Point(middle, bottom), new Point(right, bottom), new Point(left, bottom), new Point(middle, top), new Point(right, top), new Point(left, top) }.OrderBy(p => overlay.Under(new Rectangle(p, bar))).First();
        }
        private void Bar(string line, int stay = 0, params FloatBar.Button[] buttons)
        {
            leaving?.Dispose(); leaving = null; var old = bar; bar = null;
            if (line != null)
            {
                bar = new FloatBar(new Point(part.X + part.Width / 2, part.Y + part.Height / 2), (size, screen) => Beside(Picker.Place(part, size, screen, 10), size, screen), line, buttons); var mine = bar;
                mine.Pressed += what => Post(() => { if (bar == mine) Pressed(what); });
                mine.Show();
                if (stay > 0) { leaving = new Timer { Interval = stay }; leaving.Tick += (s, e) => { if (bar == mine) Bar(null); }; leaving.Start(); }
            }
            old?.Close();
        }
        private void Pressed(string what)
        {
            switch (what)
            {
                case "close": End(); break;
                case "stop": End(); break;
                case "live": Live(); break;
                case "original": case "translation": Turn(); break;
                case "pro": End(); Open(); window?.Pro(); break;
                case "copy":
                    var text = string.Join(Environment.NewLine, blocks.Select(b => original ? b.Text : b.Said));
                    try { Clipboard.SetDataObject(text, true, 8, 120); OnceBar(Words.Get("copied")); } catch (Exception e) { Log.Write("copy: " + e.GetType().Name); }
                    break;
            }
        }

        /// <summary>For the tests alone: what the last picture said, where they can read it.</summary>
        private int told;
        private void Told(Engine.Answer a, bool live)
        {
            if (App.Setting("SAVE") == null) return;
            try { File.WriteAllText(Path.Combine(Log.Folder, "last.json"), Json.Write(new { n = ++told, a.Kind, a.Why, a.Pro, a.Left, a.Ms, a.Carried, live, shares = engine?.Shares, unseen = overlay?.Unseen, blocks = a.Blocks.Select(b => new { x = b.At.X, y = b.At.Y, w = b.At.Width, h = b.At.Height, text = b.Text, said = b.Said }) })); } catch (Exception e) { Log.Write("told: " + e.GetType().Name); }
        }

        // ---------- the window, staying current, leaving ----------
        public void Open()
        {
            if (picker != null) return;
            if (window == null || window.IsDisposed) { window = new MainWindow(this); window.FormClosed += (s, e) => window = null; window.Show(); }
            window.Front();
        }

        private void Renew()
        {
            if (engine != null && !live && DateTime.UtcNow - engine.Used > TimeSpan.FromMinutes(20)) engine.Close(); // its memory is this PC's again
            if (update.IsCompleted && update.Status == TaskStatus.RanToCompletion && update.Result != null && picker == null && overlay == null && window == null && bar == null) { Quit(); return; }
            if (++minutes % 180 == 0 && update.IsCompleted) update = Updater.Look();
        }

        public void Quit() { icon.Visible = false; service?.Dispose(); End(); picker?.Close(); engine?.Close(); window?.Close(); ExitThread(); }
        public Task<string> Update => update;
        protected override void Dispose(bool all) { if (all) { keys.Dispose(); icon.Dispose(); daily.Dispose(); home.Dispose(); } base.Dispose(all); }

        private sealed class HotKeys : NativeWindow, IDisposable
        {
            private readonly Action<int> pressed; private int on;
            public HotKeys(Action<int> pressed) { this.pressed = pressed; CreateHandle(new CreateParams()); }
            /// <summary>Whether all of them are this app's now; no when another program has one.</summary>
            public bool Set(uint with) { Free(); bool all = true; for (int i = 0; i < Settings.Keys4.Length; i++) if (!RegisterHotKey(Handle, i + 1, with | 0x4000, (uint)Settings.Keys4[i].Key)) all = false; on = Settings.Keys4.Length; return all; }
            private void Free() { for (int i = 0; i < on; i++) UnregisterHotKey(Handle, i + 1); on = 0; }
            protected override void WndProc(ref Message m) { if (m.Msg == 0x0312) pressed(m.WParam.ToInt32() - 1); base.WndProc(ref m); }
            public void Dispose() { Free(); DestroyHandle(); }
        }
    }
}
