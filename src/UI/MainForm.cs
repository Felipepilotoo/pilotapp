using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace PilotApp
{
    public class MainForm : Form
    {
        public readonly Settings Cfg;
        public readonly Snapshot Snap = new Snapshot();
        public Voice VoiceRef { get; private set; }
        public Engine EngineRef { get; private set; }
        public Spotter SpotterRef { get; private set; }
        public ITelemetrySource Source { get; private set; }
        public SharedMemorySource SharedSource { get; private set; }
        public bool DemoMode { get; private set; }
        public bool OverlaysUnlocked { get; set; }

        readonly Timer timer = new Timer();
        readonly Stopwatch clock = Stopwatch.StartNew();
        double lastT, radarAlpha;
        int frame;
        bool live;

        readonly Header header;
        readonly NavBar nav;
        readonly Panel content;
        readonly Page[] pages;
        int current = -1;
        RadarOverlay radar;
        readonly System.Collections.Generic.List<HudOverlay> hudOverlays = new System.Collections.Generic.List<HudOverlay>();

        public MainForm(bool demo)
        {
            Cfg = Settings.Load();
            VoiceRef = new Voice(Cfg);
            EngineRef = new Engine();
            SpotterRef = new Spotter(Cfg, VoiceRef);
            EngineRef.LapCompleted += r => SpotterRef.OnLap(r, EngineRef);
            SharedSource = new SharedMemorySource();
            Source = SharedSource;
            if (demo) SetDemo(true);

            Text = "PilotApp — Telemetria & Spotter para Le Mans Ultimate";
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            MinimumSize = new Size(1180, 720);
            Size = new Size(1360, 820);
            StartPosition = FormStartPosition.CenterScreen;
            Font = Theme.F(13);
            DoubleBuffered = true;
            try { Icon = MakeIcon(); } catch (Exception) { }

            content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            nav = new NavBar(this) { Dock = DockStyle.Left, Width = 190 };
            header = new Header(this) { Dock = DockStyle.Top, Height = 56 };
            Controls.Add(content);
            Controls.Add(nav);
            Controls.Add(header);

            pages = new Page[] { new DashboardPage(this), new ChartsPage(this), new LapsPage(this), new SpotterPage(this), new VoicesPage(this), new OverlaysPage(this), new SettingsPage(this) };
            foreach (var p in pages) { p.Dock = DockStyle.Fill; p.Visible = false; content.Controls.Add(p); }
            ShowPage(0);

            timer.Interval = 15;
            timer.Tick += OnTick;
            Load += (s, e) => { CreateOverlays(); timer.Start(); };
            FormClosing += (s, e) =>
            {
                timer.Stop();
                Recorder.Cancel();
                Cfg.Save();
                if (radar != null) radar.Close();
                foreach (var ov in hudOverlays) ov.Close();
                Source.Close();
                VoiceRef.Dispose();
            };
        }

        public static readonly string[] PageNames = { "Painel", "Gráficos", "Voltas", "Spotter", "Vozes", "Overlays", "Configurações" };
        public int CurrentPage { get { return current; } }

        public void ShowPage(int i)
        {
            if (i == current) return;
            if (current >= 0) pages[current].Visible = false;
            current = i;
            pages[i].Visible = true;
            pages[i].OnShown();
            nav.Invalidate();
        }

        public void SetDemo(bool on)
        {
            DemoMode = on;
            if (on) Source = new DemoSource();
            else { Source = SharedSource; }
            EngineRef.Persist = !on;
            EngineRef.ComboKey = ""; // força recomeçar a sessão ao trocar de fonte
            Snap.Valid = false;
            if (header != null) header.Invalidate();
        }

        // ------------------- overlays -------------------
        public int DefaultRadarSize() { return Math.Max(180, (int)(Screen.PrimaryScreen.Bounds.Height * 0.19)); }

        void CreateOverlays()
        {
            radar = new RadarOverlay(this);
            radar.Moved += (s, e) => { Cfg.RadarX = radar.Left; Cfg.RadarY = radar.Top; Cfg.Save(); };
            foreach (var def in Huds.All)
            {
                var ov = new HudOverlay(this, def);
                ov.Moved += (s, e) => { var c = Cfg.Hud(ov.Def.Key); c.X = ov.Left; c.Y = ov.Top; Cfg.Save(); };
                hudOverlays.Add(ov);
            }
            ApplyOverlayLayout();
        }

        /// <summary>
        /// Posições padrão pensadas para ultrawide (3440×1440): radar no centro um pouco abaixo,
        /// delta no alto e o grupo do HUD (gráfico, pedais, volante, marcha, combustível) à direita do radar.
        /// </summary>
        public void ApplyOverlayLayout()
        {
            if (radar == null) return;
            var b = Screen.PrimaryScreen.Bounds;
            int size = Cfg.RadarSize > 0 ? Cfg.RadarSize : DefaultRadarSize();
            radar.Size = new Size(size, size);
            radar.Location = Cfg.RadarX >= 0 ? new Point(Cfg.RadarX, Cfg.RadarY) : new Point(b.X + b.Width / 2 - size / 2, b.Y + (int)(b.Height * 0.56));

            double k0 = b.Height / 1080.0;
            int gx = b.X + b.Width / 2 + size / 2 + (int)(30 * k0);
            if (gx + Huds.GroupW * k0 > b.Right - 10) gx = (int)(b.Right - 10 - Huds.GroupW * k0); // telas estreitas
            int gy = b.Y + (int)(b.Height * 0.58);
            foreach (var ov in hudOverlays)
            {
                var c = Cfg.Hud(ov.Def.Key);
                double k = k0 * Math.Max(40, c.Scale) / 100.0;
                int w = (int)(ov.Def.BaseW * k), h = (int)(ov.Def.BaseH * k);
                ov.Size = new Size(w, h);
                Point def = ov.Def.TopCenter ? new Point(b.X + b.Width / 2 - w / 2, b.Y + (int)(b.Height * 0.06))
                                             : new Point(gx + (int)(ov.Def.DefX * k0), gy + (int)(ov.Def.DefY * k0));
                ov.Location = c.X >= 0 ? new Point(c.X, c.Y) : def;
            }
        }

        /// <summary>Interruptor geral dos overlays (botão no topo, aba Overlays ou Ctrl+Shift+O).</summary>
        public void SetOverlaysOff(bool off)
        {
            Cfg.OverlaysOff = off;
            if (off) OverlaysUnlocked = false;
            Cfg.Save();
            header.Invalidate();
        }

        // ---- atalho global Ctrl+Shift+O (funciona com outro aplicativo em foco) ----
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd, int id, int mods, int vk);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        const int HotkeyId = 0x5041, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_NOREPEAT = 0x4000, WM_HOTKEY = 0x312;
        public bool HotkeyOk { get; private set; }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            HotkeyOk = RegisterHotKey(Handle, HotkeyId, MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT, (int)Keys.O);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            UnregisterHotKey(Handle, HotkeyId);
            base.OnHandleDestroyed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HotkeyId) { SetOverlaysOff(!Cfg.OverlaysOff); return; }
            base.WndProc(ref m);
        }

        void HideAllOverlays()
        {
            if (radar.Visible) radar.Hide();
            foreach (var ov in hudOverlays) if (ov.Visible) ov.Hide();
        }

        void UpdateOverlays()
        {
            if (radar == null) return;
            if (Cfg.OverlaysOff) { HideAllOverlays(); return; }
            bool onTrack = live && Snap.Valid && Snap.InRealtime;

            // radar
            bool wantRadar = Cfg.RadarOverlay && (OverlaysUnlocked || onTrack);
            double target = 1;
            if (!OverlaysUnlocked && Cfg.RadarAutoHide)
                target = (SpotterRef.Left || SpotterRef.Right || SpotterRef.NearestDist < Cfg.RadarRange * 1.15) ? 1 : 0;
            radarAlpha += (target - radarAlpha) * (target > radarAlpha ? 0.35 : 0.08);
            if (wantRadar && radarAlpha > 0.02)
            {
                if (radar.Locked == OverlaysUnlocked) radar.Locked = !OverlaysUnlocked;
                if (!radar.Visible) { radar.Show(); }
                radar.Opacity255 = (int)(Cfg.RadarOpacity * 2.55);
                radar.Alpha = OverlaysUnlocked ? 1 : radarAlpha;
                radar.RefreshOverlay();
            }
            else if (radar.Visible) radar.Hide();

            // elementos do HUD, cada um independente
            foreach (var ov in hudOverlays)
            {
                bool want = Cfg.Hud(ov.Def.Key).On && (OverlaysUnlocked || onTrack);
                if (want)
                {
                    if (ov.Locked == OverlaysUnlocked) ov.Locked = !OverlaysUnlocked;
                    if (!ov.Visible) ov.Show();
                    ov.Opacity255 = (int)(Cfg.RadarOpacity * 2.55);
                    if (ov.Def.EveryFrame || frame % 3 == 0 || OverlaysUnlocked) ov.RefreshOverlay();
                }
                else if (ov.Visible) ov.Hide();
            }
        }

        // ------------------- laço principal -------------------
        void OnTick(object sender, EventArgs e)
        {
            double now = clock.Elapsed.TotalSeconds;
            double dt = Math.Min(0.1, Math.Max(0.001, now - lastT));
            lastT = now;
            frame++;

            bool ok = false;
            try { ok = Source.Read(Snap); } catch (Exception) { ok = false; }
            live = ok && Source.Live;
            if (live) EngineRef.Update(Snap, dt);
            SpotterRef.Update(Snap, live, now);
            VoiceRef.Pump();

            UpdateOverlays();

            if (WindowState != FormWindowState.Minimized && frame % 2 == 0)
            {
                if (current >= 0) pages[current].Tick();
                if (frame % 6 == 0) nav.Invalidate();
                if (frame % 10 == 0) header.Invalidate();
            }
        }

        static Icon MakeIcon()
        {
            using (var bmp = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    Theme.Setup(g);
                    g.Clear(Color.Transparent);
                    Theme.FillRound(g, Theme.Accent, new RectangleF(1, 1, 30, 30), 7);
                    Theme.Draw(g, "P", Theme.F(22, true), Color.Black, new RectangleF(0, 0, 32, 32), ContentAlignment.MiddleCenter);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        // ------------------- cabeçalho -------------------
        class Header : Control
        {
            readonly MainForm f;
            Rectangle demoBtn;
            public Header(MainForm f)
            {
                this.f = f;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
                Cursor = Cursors.Default;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                Theme.Setup(g);
                g.Clear(Theme.Panel);
                using (var p = new Pen(Theme.Border)) g.DrawLine(p, 0, Height - 1, Width, Height - 1);
                Theme.FillRound(g, Theme.Accent, new RectangleF(16, 14, 28, 28), 7);
                Theme.Draw(g, "P", Theme.F(19, true), Color.Black, new RectangleF(16, 14, 28, 28), ContentAlignment.MiddleCenter);
                Theme.Draw(g, "PILOTAPP", Theme.F(17, true), Theme.Text, new RectangleF(52, 8, 140, 22), ContentAlignment.MiddleLeft);
                Theme.Draw(g, "telemetria & spotter · LMU", Theme.F(11), Theme.Muted, new RectangleF(52, 28, 200, 18), ContentAlignment.MiddleLeft);

                var s = f.Snap;
                string st = f.Source.Status;
                Color dot = f.DemoMode ? Theme.Blue : f.live ? Theme.Green : st.StartsWith("LMU conectado") ? Theme.Yellow : Theme.Muted;
                float x = 260;
                using (var b = new SolidBrush(dot)) g.FillEllipse(b, x, 23, 10, 10);
                Theme.Draw(g, st, Theme.F(13, true), Theme.Text, new RectangleF(x + 18, 8, 520, 40), ContentAlignment.MiddleLeft);
                if (s.Valid)
                {
                    string info = s.TrackName + "  ·  " + s.VehicleName + (s.VehicleClass.Length > 0 ? " (" + s.VehicleClass + ")" : "") + "  ·  " + s.SessionName;
                    Theme.Draw(g, info, Theme.F(13), Theme.Muted, new RectangleF(x + 18 + 330, 8, Width - x - 18 - 330 - 400, 40), ContentAlignment.MiddleLeft);
                }

                demoBtn = new Rectangle(Width - 186, 12, 170, 32);
                Theme.FillRound(g, f.DemoMode ? Theme.Blue : Theme.Panel2, demoBtn, 6);
                Theme.Draw(g, f.DemoMode ? "Sair do modo demo" : "Modo demonstração", Theme.F(13, true), Theme.Text, demoBtn, ContentAlignment.MiddleCenter);

                // interruptor geral dos overlays
                bool off = f.Cfg.OverlaysOff;
                ovBtn = new Rectangle(Width - 186 - 10 - 190, 12, 190, 32);
                Theme.FillRound(g, off ? Theme.Panel2 : Theme.Lerp(Theme.Panel, Theme.Green, 0.25), ovBtn, 6);
                using (var b = new SolidBrush(off ? Theme.Muted : Theme.Green)) g.FillEllipse(b, ovBtn.X + 14, ovBtn.Y + 12, 9, 9);
                Theme.Draw(g, off ? "Overlays desligados" : "Overlays ligados", Theme.F(13, true), off ? Theme.Muted : Theme.Text,
                           new Rectangle(ovBtn.X + 28, ovBtn.Y, ovBtn.Width - 34, ovBtn.Height), ContentAlignment.MiddleCenter);
            }

            Rectangle ovBtn;
            readonly ToolTip tip = new ToolTip();
            bool tipShown;

            protected override void OnMouseMove(MouseEventArgs e)
            {
                bool overOv = ovBtn.Contains(e.Location);
                Cursor = demoBtn.Contains(e.Location) || overOv ? Cursors.Hand : Cursors.Default;
                if (overOv && !tipShown) { tip.Show("Liga/desliga todos os overlays de uma vez (atalho: Ctrl+Shift+O)", this, ovBtn.X, ovBtn.Bottom + 4, 3000); tipShown = true; }
                else if (!overOv && tipShown) { tip.Hide(this); tipShown = false; }
            }

            protected override void OnMouseClick(MouseEventArgs e)
            {
                if (demoBtn.Contains(e.Location)) { f.SetDemo(!f.DemoMode); Invalidate(); }
                else if (ovBtn.Contains(e.Location)) f.SetOverlaysOff(!f.Cfg.OverlaysOff);
            }
        }

        // ------------------- menu lateral -------------------
        class NavBar : Control
        {
            readonly MainForm f;
            int hover = -1;
            const int ItemH = 46, Top0 = 16;
            static readonly string[] Icons = { "◉", "∿", "≡", "◎", "♪", "▣", "⚙" };

            public NavBar(MainForm f)
            {
                this.f = f;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                Theme.Setup(g);
                g.Clear(Theme.Panel);
                using (var p = new Pen(Theme.Border)) g.DrawLine(p, Width - 1, 0, Width - 1, Height);
                for (int i = 0; i < PageNames.Length; i++)
                {
                    var r = new RectangleF(10, Top0 + i * ItemH, Width - 20, ItemH - 6);
                    bool sel = i == f.CurrentPage;
                    if (sel) Theme.FillRound(g, Theme.Lerp(Theme.Panel, Theme.Accent, 0.16), r, 8);
                    else if (i == hover) Theme.FillRound(g, Theme.Panel2, r, 8);
                    if (sel) Theme.FillRound(g, Theme.Accent, new RectangleF(r.X, r.Y + 9, 4, r.Height - 18), 2);
                    Color c = sel ? Theme.Text : Theme.Muted;
                    Theme.Draw(g, Icons[i], Theme.F(16), sel ? Theme.Accent : c, new RectangleF(r.X + 12, r.Y, 26, r.Height), ContentAlignment.MiddleCenter);
                    Theme.Draw(g, PageNames[i], Theme.F(14, sel), c, new RectangleF(r.X + 44, r.Y, r.Width - 44, r.Height), ContentAlignment.MiddleLeft);
                }

                // mini-indicador do spotter
                var sp = f.SpotterRef;
                float by = Height - 92;
                Theme.Draw(g, "SPOTTER", Theme.F(11, true), Theme.Muted, new RectangleF(20, by, Width - 40, 16), ContentAlignment.TopLeft);
                var l = new RectangleF(20, by + 22, (Width - 50) / 2f, 26);
                var r2 = new RectangleF(l.Right + 10, by + 22, l.Width, 26);
                Theme.FillRound(g, sp.Left ? Theme.Red : Theme.Panel2, l, 6);
                Theme.FillRound(g, sp.Right ? Theme.Red : Theme.Panel2, r2, 6);
                Theme.Draw(g, "ESQ", Theme.F(12, true), sp.Left ? Color.White : Theme.Muted, l, ContentAlignment.MiddleCenter);
                Theme.Draw(g, "DIR", Theme.F(12, true), sp.Right ? Color.White : Theme.Muted, r2, ContentAlignment.MiddleCenter);
                Theme.Draw(g, f.Cfg.SpotterEnabled ? (f.Cfg.VoiceEnabled ? "voz ligada" : "voz desligada") : "desativado",
                           Theme.F(11), Theme.Muted, new RectangleF(20, by + 52, Width - 40, 16), ContentAlignment.TopLeft);
            }

            int Hit(Point p)
            {
                int i = (p.Y - Top0) / ItemH;
                return p.Y >= Top0 && i >= 0 && i < PageNames.Length ? i : -1;
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                int h = Hit(e.Location);
                if (h != hover) { hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); }
            }

            protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); }

            protected override void OnMouseClick(MouseEventArgs e)
            {
                int h = Hit(e.Location);
                if (h >= 0) f.ShowPage(h);
            }
        }

        public void InvalidateNav() { nav.Invalidate(); }
    }
}
