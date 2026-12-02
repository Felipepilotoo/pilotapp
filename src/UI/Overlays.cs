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

                // com alcance grande os carros ficariam minúsculos: tamanho mínimo para continuar visível
                float cw = Math.Max((float)cfg.CarWidth * scale, rad * 0.05f), cl = Math.Max((float)cfg.CarLength * scale, rad * 0.11f);
                Theme.Draw(g, (cfg.RadarRange / 2) + " m", Theme.F(Math.Max(9, rad * 0.07f)), Color.FromArgb(120, 200, 205, 215),
                           new RectangleF(cx + 3, cy - rad * 0.5f - 1, rad, rad * 0.12f), ContentAlignment.TopLeft);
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

}
