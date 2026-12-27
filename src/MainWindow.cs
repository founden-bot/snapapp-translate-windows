using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace SnapAppWindows
{
    /// <summary>The app's window (web/translate.html): the two languages and their download, the shortcuts, the settings and Pro.</summary>
    internal sealed class MainWindow : PageWindow
    {
        private readonly Host host; private bool ready, wantsPro; private CancellationTokenSource getting; private int percent = -1; private string trouble;

        public MainWindow(Host host) : base("translate.html", new Size(760, 780), new Size(480, 460))
        {
            this.host = host; Load += async (s, e) => await Open(); FormClosing += (s, e) => getting?.Cancel();
        }

        public void Front() { Raise(); if (ready) Home(); }
        public void Pro() { if (ready) Tell(new { t = "pro" }); else wantsPro = true; }

        private void Home()
        {
            var missing = Languages.Missing(Settings.From, Settings.To);
            Tell(new { t = "home", from = Settings.From, to = Settings.To, froms = Languages.From, tos = Languages.To, megabytes = missing.Count == 0 ? 0 : Math.Max(1, (int)Math.Round(Languages.Bytes(missing) / 1e6)), percent, trouble, keys = Settings.Chosen.Id, begins = Settings.Begins.Select(b => b.Id).ToArray(), letters = Settings.Keys4.Select(k => k.Key.ToString()).ToArray(), taken = host.Taken, start = Settings.StartsWithWindows, startShown = !Updater.IsStore, retroarch = Settings.ForRetroArch && !host.Deaf, deaf = host.Deaf, address = Service.Address });
        }

        protected override async Task Heard(Dictionary<string, object> message)
        {
            switch (Json.Text(message, "t"))
            {
                case "ready": ready = true; Home(); if (wantsPro) { wantsPro = false; Pro(); } host.Warm(); break;
                case "pick": host.Pick(); break;
                case "languages":
                    string from = Json.Text(message, "from"), to = Json.Text(message, "to"); if (!Languages.From.Contains(from) || !Languages.To.Contains(to)) break;
                    if (from == to) { if (from == Settings.From) from = Settings.To; else to = Settings.From; if (!Languages.From.Contains(from)) from = "en"; if (from == to) to = to == "en" ? "ja" : "en"; } // one into itself: they change places
                    getting?.Cancel(); Settings.From = from; Settings.To = to; trouble = null; Home(); host.Warm(); break;
                case "get": await Get(); break;
                case "keys": host.Choose(Settings.Begins.First(b => b.Id == Json.Text(message, "id"))); Home(); break;
                case "start": Settings.StartsWithWindows = Equals(message["on"], true); break;
                case "retroarch": host.Serve(Equals(message["on"], true)); Home(); break;
            }
        }

        private async Task Get()
        {
            if (getting != null) return;
            var mine = getting = new CancellationTokenSource(); trouble = null; percent = 0; Home();
            try { await Task.Run(() => Languages.Get(Languages.Missing(Settings.From, Settings.To), now => { try { BeginInvoke(new Action(() => { if (getting == mine) { percent = now; Tell(new { t = "percent", percent = now }); } })); } catch (InvalidOperationException) { } }, mine.Token)); }
            catch (OperationCanceledException) { }
            catch (Exception e) { Log.Write("languages: " + e.GetType().Name + " " + e.Message); trouble = "downloadFailed"; }
            getting = null; percent = -1; if (IsDisposed) return;
            Home(); host.Warm();
        }
    }
}
