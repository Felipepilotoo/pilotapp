using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace PilotApp
{
    public static class Theme
    {
        public static readonly Color Bg = Color.FromArgb(12, 15, 20);
        public static readonly Color Panel = Color.FromArgb(21, 26, 33);
        public static readonly Color Panel2 = Color.FromArgb(30, 37, 47);
        public static readonly Color Border = Color.FromArgb(42, 50, 62);
        public static readonly Color Text = Color.FromArgb(230, 237, 243);
        public static readonly Color Muted = Color.FromArgb(132, 146, 160);
        public static readonly Color Accent = Color.FromArgb(255, 122, 26);
        public static readonly Color Green = Color.FromArgb(46, 204, 113);
        public static readonly Color Red = Color.FromArgb(239, 68, 68);
        public static readonly Color Yellow = Color.FromArgb(245, 197, 66);
        public static readonly Color Blue = Color.FromArgb(59, 130, 246);
        public static readonly Color Cyan = Color.FromArgb(34, 211, 238);
        public static readonly Color Purple = Color.FromArgb(168, 85, 247);

        static readonly Dictionary<string, Font> cache = new Dictionary<string, Font>();
        static string numFamily;

        public static Font F(float size, bool bold = false)
        {
            return Get("Segoe UI", size, bold);
        }

        /// <summary>Fonte para números (Bahnschrift, padrão do Windows 10/11).</summary>
        public static Font Num(float size, bool bold = false)
        {
            if (numFamily == null)
            {
                using (var f = new Font("Bahnschrift", 10f))
                    numFamily = f.Name == "Bahnschrift" ? "Bahnschrift" : "Segoe UI";
            }
            return Get(numFamily, size, bold);
        }

        static Font Get(string fam, float size, bool bold)
        {
            string k = fam + size + bold;
            Font f;
            if (!cache.TryGetValue(k, out f))
            {
                f = new Font(fam, Math.Max(5f, size), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
                cache[k] = f;
            }
            return f;
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 1) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Color c, RectangleF r, float rad)
        {
            using (var p = Round(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        /// <summary>Desenha um cartão com título e devolve a área interna.</summary>
        public static RectangleF Card(Graphics g, RectangleF r, string title)
        {
            using (var p = Round(r, 10))
            {
                using (var b = new SolidBrush(Panel)) g.FillPath(b, p);
                using (var pen = new Pen(Border)) g.DrawPath(pen, p);
            }
            if (!string.IsNullOrEmpty(title))
            {
                Draw(g, title.ToUpperInvariant(), F(12, true), Muted, new RectangleF(r.X + 14, r.Y + 9, r.Width - 28, 18), ContentAlignment.MiddleLeft);
                return new RectangleF(r.X + 14, r.Y + 32, r.Width - 28, r.Height - 44);
            }
            return new RectangleF(r.X + 14, r.Y + 12, r.Width - 28, r.Height - 24);
        }

        static readonly Dictionary<ContentAlignment, StringFormat> formats = new Dictionary<ContentAlignment, StringFormat>();

        public static StringFormat Fmt(ContentAlignment a)
        {
            StringFormat sf;
            if (formats.TryGetValue(a, out sf)) return sf;
            sf = new StringFormat(StringFormatFlags.NoWrap);
            sf.Trimming = StringTrimming.EllipsisCharacter;
            int ai = (int)a;
            sf.Alignment = (ai & 0x111) != 0 ? StringAlignment.Near : (ai & 0x222) != 0 ? StringAlignment.Center : StringAlignment.Far;
            sf.LineAlignment = ai <= 4 ? StringAlignment.Near : ai <= 64 ? StringAlignment.Center : StringAlignment.Far;
            formats[a] = sf;
            return sf;
        }

        public static void Draw(Graphics g, string s, Font f, Color c, RectangleF r, ContentAlignment a)
        {
            using (var b = new SolidBrush(c)) g.DrawString(s, f, b, r, Fmt(a));
        }

        /// <summary>Texto com quebra de linha.</summary>
        public static void DrawWrap(Graphics g, string s, Font f, Color c, RectangleF r)
        {
            using (var b = new SolidBrush(c)) g.DrawString(s, f, b, r);
        }

        /// <summary>Valor rotulado: rótulo pequeno em cima, valor embaixo.</summary>
        public static void Stat(Graphics g, RectangleF r, string label, string value, Color valueColor, float valueSize)
        {
            Draw(g, label, F(12), Muted, new RectangleF(r.X, r.Y, r.Width, 16), ContentAlignment.TopLeft);
            Draw(g, value, Num(valueSize), valueColor, new RectangleF(r.X, r.Y + 16, r.Width, r.Height - 16), ContentAlignment.TopLeft);
        }

        public static void Bar(Graphics g, RectangleF r, double frac, Color c, bool vertical)
        {
            FillRound(g, Panel2, r, 4);
            frac = Math.Max(0, Math.Min(1, frac));
            if (frac <= 0.001) return;
            RectangleF f = vertical ? new RectangleF(r.X, r.Bottom - r.Height * (float)frac, r.Width, r.Height * (float)frac)
                                    : new RectangleF(r.X, r.Y, r.Width * (float)frac, r.Height);
            FillRound(g, c, f, 4);
        }

        public static Color Lerp(Color a, Color b, double t)
        {
            t = Math.Max(0, Math.Min(1, t));
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        /// <summary>Azul (frio) → verde (ideal) → vermelho (quente).</summary>
        public static Color TempColor(double v, double cold, double ideal, double hot)
        {
            if (double.IsNaN(v) || v < -100) return Muted;
            if (v <= ideal) return Lerp(Blue, Green, (v - cold) / Math.Max(1, ideal - cold));
            return Lerp(Green, Red, (v - ideal) / Math.Max(1, hot - ideal));
        }

        public static string LapTime(double t)
        {
            if (t <= 0 || double.IsNaN(t)) return "-:--.---";
            int m = (int)(t / 60);
            double s = t - m * 60;
            return m + ":" + s.ToString("00.000", CultureInfo.InvariantCulture);
        }

        public static string Sec(double t)
        {
            if (t <= 0 || double.IsNaN(t)) return "--.---";
            return t.ToString("0.000", CultureInfo.InvariantCulture);
        }

        public static string Delta(double d)
        {
            if (double.IsNaN(d)) return "--.--";
            return (d >= 0 ? "+" : "−") + Math.Abs(d).ToString("0.00", CultureInfo.InvariantCulture);
        }

        public static string Clock(double sec)
        {
            if (sec < 0) return "--:--";
            var ts = TimeSpan.FromSeconds(sec);
            return ts.TotalHours >= 1 ? string.Format("{0}:{1:00}:{2:00}", (int)ts.TotalHours, ts.Minutes, ts.Seconds)
                                      : string.Format("{0}:{1:00}", ts.Minutes, ts.Seconds);
        }

        /// <summary>Cor de destaque do controle de tração na linha do acelerador.</summary>
        public static readonly Color Tc = Color.FromArgb(255, 214, 10);
        /// <summary>Cor de destaque do ABS na linha do freio.</summary>
        public static readonly Color Abs = Color.FromArgb(56, 225, 255);

        /// <summary>
        /// Desenha a linha inteira na cor normal e, por cima, mais grossa e na cor de destaque,
        /// os trechos em que <paramref name="flags"/>[i] tem o bit <paramref name="bit"/>.
        /// </summary>
        public static void HighlightLine(Graphics g, PointF[] pts, byte[] flags, byte bit, Color normal, Color highlight, float width)
        {
            if (pts.Length < 2) return;
            using (var pen = new Pen(normal, width) { LineJoin = LineJoin.Round }) g.DrawLines(pen, pts);
            using (var glow = new Pen(Color.FromArgb(70, highlight), width * 3.2f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var pen = new Pen(highlight, width * 1.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                int i = 0;
                while (i < pts.Length)
                {
                    if ((flags[i] & bit) == 0) { i++; continue; }
                    int start = Math.Max(0, i - 1);
                    while (i < pts.Length && (flags[i] & bit) != 0) i++;
                    int end = Math.Min(pts.Length - 1, i);
                    if (end - start >= 1)
                    {
                        var seg = new PointF[end - start + 1];
                        Array.Copy(pts, start, seg, 0, seg.Length);
                        g.DrawLines(glow, seg);
                        g.DrawLines(pen, seg);
                    }
                }
            }
        }

        /// <summary>Luzinha "TC"/"ABS" que acende quando o auxílio atua.</summary>
        public static void AidLight(Graphics g, RectangleF r, string label, bool on, Color c)
        {
            FillRound(g, on ? c : Color.FromArgb(40, 255, 255, 255), r, 4);
            Draw(g, label, F(10, true), on ? Color.Black : Muted, r, ContentAlignment.MiddleCenter);
        }

        public static void Setup(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        }
    }

    /// <summary>Página base: controle com pintura própria e double buffer.</summary>
    public class Page : Control
    {
        protected readonly MainForm Main;
        public Page(MainForm main)
        {
            Main = main;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
        }
        public virtual void Tick() { Invalidate(); }
        public virtual void OnShown() { }
    }

    /// <summary>Fábrica de controles WinForms com o tema escuro.</summary>
    public static class Ui
    {
        public static Label Label(Control parent, string text, int x, int y, int w, float size = 13, bool bold = false, Color? color = null)
        {
            var l = new Label { Text = text, Left = x, Top = y, Width = w, AutoSize = false, Height = (int)(size * 1.6f) + 4,
                                ForeColor = color ?? Theme.Text, BackColor = Color.Transparent, Font = Theme.F(size, bold) };
            parent.Controls.Add(l);
            return l;
        }

        public static CheckBox Check(Control parent, string text, int x, int y, int w, bool value, Action<bool> changed)
        {
            var c = new CheckBox { Text = text, Left = x, Top = y, Width = w, Height = 24, Checked = value, ForeColor = Theme.Text,
                                   BackColor = Color.Transparent, Font = Theme.F(13), FlatStyle = FlatStyle.Standard, Cursor = Cursors.Hand };
            c.CheckedChanged += (s, e) => changed(c.Checked);
            parent.Controls.Add(c);
            return c;
        }

        public static Button Button(Control parent, string text, int x, int y, int w, Action click, bool accent = false)
        {
            var b = new Button { Text = text, Left = x, Top = y, Width = w, Height = 32, FlatStyle = FlatStyle.Flat,
                                 BackColor = accent ? Theme.Accent : Theme.Panel2, ForeColor = accent ? Color.Black : Theme.Text,
                                 Font = Theme.F(13, accent), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderColor = accent ? Theme.Accent : Theme.Border;
            b.FlatAppearance.MouseOverBackColor = accent ? Theme.Lerp(Theme.Accent, Color.White, 0.2) : Theme.Border;
            b.Click += (s, e) => click();
            parent.Controls.Add(b);
            return b;
        }

        /// <summary>Slider com rótulo e valor formatado.</summary>
        public static TrackBar Slider(Control parent, string label, int x, int y, int w, int min, int max, int value, Func<int, string> fmt, Action<int> changed)
        {
            var l = Label(parent, label, x, y, w - 90, 12, false, Theme.Muted);
            var v = Label(parent, fmt(value), x + w - 90, y, 90, 12, true);
            v.TextAlign = ContentAlignment.TopRight;
            var t = new TrackBar { Left = x - 4, Top = y + 20, Width = w + 8, Minimum = min, Maximum = max,
                                   Value = Math.Max(min, Math.Min(max, value)), TickStyle = TickStyle.None, BackColor = Theme.Panel, AutoSize = false, Height = 28 };
            t.ValueChanged += (s, e) => { v.Text = fmt(t.Value); changed(t.Value); };
            parent.Controls.Add(t);
            return t;
        }

        public static ComboBox Combo(Control parent, int x, int y, int w, IEnumerable<string> items, string selected, Action<string> changed)
        {
            var c = new ComboBox { Left = x, Top = y, Width = w, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                                   BackColor = Theme.Panel2, ForeColor = Theme.Text, Font = Theme.F(13) };
            foreach (var i in items) c.Items.Add(i);
            if (selected != null && c.Items.Contains(selected)) c.SelectedItem = selected;
            else if (c.Items.Count > 0) c.SelectedIndex = 0;
            c.SelectedIndexChanged += (s, e) => changed((string)c.SelectedItem);
            parent.Controls.Add(c);
            return c;
        }

        /// <summary>Painel-cartão (container para controles).</summary>
        public static Panel CardPanel(Control parent, string title, int x, int y, int w, int h)
        {
            var p = new CardBox(title) { Left = x, Top = y, Width = w, Height = h };
            parent.Controls.Add(p);
            return p;
        }
    }

    public class CardBox : Panel
    {
        readonly string title;
        public CardBox(string title)
        {
            this.title = title;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Panel;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Setup(g);
            g.Clear(Theme.Panel);
            using (var pen = new Pen(Theme.Border)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            if (!string.IsNullOrEmpty(title))
                Theme.Draw(g, title.ToUpperInvariant(), Theme.F(12, true), Theme.Muted, new RectangleF(14, 9, Width - 28, 18), ContentAlignment.MiddleLeft);
        }
    }
}
