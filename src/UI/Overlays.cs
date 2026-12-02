using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PilotApp
{
    /// <summary>
    /// Janela de overlay com transparência por pixel, sempre no topo e "click-through"
    /// (não rouba o foco do jogo). Para funcionar sobre o LMU, use o modo de tela
    /// "Sem bordas" (Borderless) no jogo.
    /// </summary>
    public abstract class LayeredOverlay : Form
    {
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; public SIZE(int w, int h) { W = w; H = h; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr hObject);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        const int GWL_EXSTYLE = -20, WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80,
                  WS_EX_NOACTIVATE = 0x8000000, WS_EX_TOPMOST = 0x8, WM_NCHITTEST = 0x84, HTCAPTION = 2, WM_EXITSIZEMOVE = 0x232;

        bool locked = true;
        Bitmap buffer;
        public double Alpha = 1.0;      // 0..1 (fade)
        public int Opacity255 = 230;
        public event EventHandler Moved;

        protected LayeredOverlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST;
                if (locked) cp.ExStyle |= WS_EX_TRANSPARENT;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        /// <summary>Travado = clique atravessa; destravado = pode arrastar com o mouse.</summary>
        public bool Locked
        {
            get { return locked; }
            set
            {
                locked = value;
                if (!IsHandleCreated) return;
                int ex = GetWindowLong(Handle, GWL_EXSTYLE);
                ex = value ? (ex | WS_EX_TRANSPARENT) : (ex & ~WS_EX_TRANSPARENT);
                SetWindowLong(Handle, GWL_EXSTYLE, ex);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCHITTEST && !locked) { m.Result = (IntPtr)HTCAPTION; return; }
            if (m.Msg == WM_EXITSIZEMOVE && Moved != null) Moved(this, EventArgs.Empty);
            base.WndProc(ref m);
        }

        protected abstract void Render(Graphics g, int w, int h);

        public void RefreshOverlay()
        {
            if (!IsHandleCreated || Width <= 0 || Height <= 0) return;
            if (buffer == null || buffer.Width != Width || buffer.Height != Height)
            {
                if (buffer != null) buffer.Dispose();
                buffer = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
            }
            using (var g = Graphics.FromImage(buffer))
            {
                g.Clear(Color.Transparent);
                Theme.Setup(g);
                Render(g, Width, Height);
            }
            IntPtr screenDc = GetDC(IntPtr.Zero);
            IntPtr memDc = CreateCompatibleDC(screenDc);
            IntPtr hBmp = buffer.GetHbitmap(Color.FromArgb(0));
            IntPtr old = SelectObject(memDc, hBmp);
            try
            {
                var size = new SIZE(Width, Height);
                var src = new POINT(0, 0);
                var top = new POINT(Left, Top);
                var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, AlphaFormat = 1,
                    SourceConstantAlpha = (byte)Math.Max(0, Math.Min(255, Opacity255 * Alpha)) };
                UpdateLayeredWindow(Handle, screenDc, ref top, ref size, memDc, ref src, 0, ref blend, 2);
            }
            finally
            {
                SelectObject(memDc, old);
                DeleteObject(hBmp);
                DeleteDC(memDc);
                ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && buffer != null) { buffer.Dispose(); buffer = null; }
            base.Dispose(disposing);
        }
    }

    /// <summary>Desenho do radar (usado no overlay e na prévia da aba Spotter).</summary>
    public static class RadarRenderer
    {
        public static void Draw(Graphics g, RectangleF r, Spotter sp, Settings cfg, bool showHint)
        {
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            float rad = Math.Min(r.Width, r.Height) / 2 - 4;
            float scale = rad / Math.Max(8, cfg.RadarRange);
            var circle = new RectangleF(cx - rad, cy - rad, rad * 2, rad * 2);

            using (var path = new GraphicsPath())
            {
                path.AddEllipse(circle);
                using (var pg = new PathGradientBrush(path))
                {
                    pg.CenterColor = Color.FromArgb(185, 18, 22, 28);
                    pg.SurroundColors = new[] { Color.FromArgb(120, 10, 12, 16) };
                    g.FillPath(pg, path);
                }
                using (var pen = new Pen(Color.FromArgb(120, 90, 100, 115), 1.5f)) g.DrawPath(pen, path);

                var oldClip = g.Clip;
                g.SetClip(path);

                using (var pen = new Pen(Color.FromArgb(55, 160, 170, 185), 1f) { DashStyle = DashStyle.Dash })
                {
                    float half = rad * 0.5f;
                    g.DrawEllipse(pen, cx - half, cy - half, half * 2, half * 2);
                    g.DrawLine(pen, cx, cy - rad, cx, cy + rad);
                }
                // faixa de "lado a lado"
                float laneW = (float)cfg.MaxLateral * scale, laneL = (float)cfg.CarLength * scale;
                using (var b = new SolidBrush(Color.FromArgb(22, 255, 255, 255)))
                    g.FillRectangle(b, cx - laneW, cy - laneL, laneW * 2, laneL * 2);

                // indicadores laterais
                DrawSide(g, circle, true, sp.Left);
                DrawSide(g, circle, false, sp.Right);

                float cw = (float)cfg.CarWidth * scale, cl = (float)cfg.CarLength * scale;
                foreach (var c in sp.Radar)
                {
                    float x = cx + (float)c.Right * scale, y = cy - (float)c.Fwd * scale;
                    Color col = c.Overlap ? Theme.Red : c.Closing ? Theme.Yellow : c.OtherClass ? Theme.Cyan : Color.FromArgb(225, 225, 232);
                    DrawCar(g, x, y, cw, cl, (float)(c.Heading * 180 / Math.PI), col);
                }
                DrawCar(g, cx, cy, cw, cl, 0, Theme.Accent);
                g.Clip = oldClip;
            }

            if (showHint)
            {
                Theme.Draw(g, "Arraste para posicionar", Theme.F(12, true), Color.White,
                    new RectangleF(r.X, r.Bottom - 26, r.Width, 20), ContentAlignment.MiddleCenter);
            }
        }

        static void DrawSide(Graphics g, RectangleF circle, bool left, bool on)
        {
            if (!on) return;
            float start = left ? 140 : -40;
            using (var pen = new Pen(Color.FromArgb(90, Theme.Red), 14f)) g.DrawArc(pen, Inflate(circle, -7), start, 80);
            using (var pen = new Pen(Theme.Red, 6f)) g.DrawArc(pen, Inflate(circle, -4), start, 80);
        }

        static RectangleF Inflate(RectangleF r, float d) { r.Inflate(d, d); return r; }

        static void DrawCar(Graphics g, float x, float y, float w, float l, float angleDeg, Color c)
        {
            var st = g.Save();
            g.TranslateTransform(x, y);
            g.RotateTransform(angleDeg);
            var rect = new RectangleF(-w / 2, -l / 2, w, l);
            using (var p = Theme.Round(rect, Math.Min(w, l) * 0.3f))
            {
                using (var b = new SolidBrush(c)) g.FillPath(b, p);
                using (var pen = new Pen(Color.FromArgb(160, 0, 0, 0), 1.2f)) g.DrawPath(pen, p);
            }
            // para-brisa (indica a frente)
            using (var b = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
                g.FillRectangle(b, -w * 0.32f, -l * 0.2f, w * 0.64f, l * 0.14f);
            g.Restore(st);
        }
    }

    public class RadarOverlay : LayeredOverlay
    {
        readonly MainForm main;
        public RadarOverlay(MainForm main) { this.main = main; Text = "PilotApp Radar"; }
        protected override void Render(Graphics g, int w, int h)
        {
            if (!Locked)
            {
                using (var p = Theme.Round(new RectangleF(1, 1, w - 2, h - 2), 12))
                {
                    using (var b = new SolidBrush(Color.FromArgb(70, 255, 122, 26))) g.FillPath(b, p);
                    using (var pen = new Pen(Theme.Accent, 2)) g.DrawPath(pen, p);
                }
            }
            RadarRenderer.Draw(g, new RectangleF(0, 0, w, h), main.SpotterRef, main.Cfg, !Locked);
        }
    }

    /// <summary>Pequeno HUD: delta para o seu recorde, última volta e combustível.</summary>
    public class DeltaOverlay : LayeredOverlay
    {
        readonly MainForm main;
        public DeltaOverlay(MainForm main) { this.main = main; Text = "PilotApp Delta"; }
        protected override void Render(Graphics g, int w, int h)
        {
            var e = main.EngineRef;
            var r = new RectangleF(1, 1, w - 2, h - 2);
            using (var p = Theme.Round(r, 12))
            {
                using (var b = new SolidBrush(Color.FromArgb(200, 14, 17, 22))) g.FillPath(b, p);
                using (var pen = new Pen(Locked ? Color.FromArgb(90, 120, 130, 145) : Theme.Accent, Locked ? 1 : 2)) g.DrawPath(pen, p);
            }
            double d = e.Delta;
            Color dc = double.IsNaN(d) ? Theme.Muted : d <= 0 ? Theme.Green : Theme.Red;
            Theme.Draw(g, "DELTA", Theme.F(11, true), Theme.Muted, new RectangleF(14, 8, 120, 14), ContentAlignment.TopLeft);
            Theme.Draw(g, Theme.Delta(d), Theme.Num(h * 0.42f, true), dc, new RectangleF(10, 18, w * 0.42f, h - 30), ContentAlignment.MiddleLeft);

            // barra de delta (±1 s)
            var bar = new RectangleF(14, h - 14, w * 0.42f - 10, 6);
            Theme.FillRound(g, Theme.Panel2, bar, 3);
            if (!double.IsNaN(d))
            {
                float mid = bar.X + bar.Width / 2;
                float len = (float)Math.Max(-1, Math.Min(1, d)) * bar.Width / 2;
                var fr = len >= 0 ? new RectangleF(mid, bar.Y, len, bar.Height) : new RectangleF(mid + len, bar.Y, -len, bar.Height);
                Theme.FillRound(g, dc, fr, 3);
            }

            float x2 = w * 0.47f;
            var s = main.Snap;
            Theme.Draw(g, "ÚLTIMA", Theme.F(11, true), Theme.Muted, new RectangleF(x2, 8, 100, 14), ContentAlignment.TopLeft);
            Theme.Draw(g, Theme.LapTime(s.LastLap), Theme.Num(20, true), Theme.Text, new RectangleF(x2, 22, w - x2 - 10, 24), ContentAlignment.TopLeft);
            string fuel = e.FuelLapsLeft > 0 ? e.FuelLapsLeft.ToString("0.0") + " voltas" : s.Fuel.ToString("0.0") + " L";
            Color fc = e.FuelLapsLeft > 0 && e.FuelLapsLeft < 2 ? Theme.Red : e.FuelLapsLeft > 0 && e.FuelLapsLeft < 4 ? Theme.Yellow : Theme.Text;
            Theme.Draw(g, "COMB.", Theme.F(11, true), Theme.Muted, new RectangleF(x2, 48, 60, 14), ContentAlignment.TopLeft);
            Theme.Draw(g, fuel, Theme.Num(15, true), fc, new RectangleF(x2 + 50, 44, w - x2 - 56, 20), ContentAlignment.TopLeft);
            if (!Locked)
                Theme.Draw(g, "Arraste", Theme.F(11, true), Theme.Accent, new RectangleF(w - 70, 6, 60, 14), ContentAlignment.TopRight);
        }
    }
}
