using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PilotApp
{
    /// <summary>Gráficos: entradas ao vivo e comparação da última volta com o seu recorde.</summary>
    public class ChartsPage : Page
    {
        public ChartsPage(MainForm m) : base(m) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Setup(g);
            g.Clear(Theme.Bg);
            float m = 14, W = Width - 2 * m, H = Height - 2 * m;
            float h1 = H * 0.42f;
            DrawLive(g, new RectangleF(m, m, W, h1));
            DrawCompare(g, new RectangleF(m, m + h1 + m, W, H - h1 - m));
        }

        void Legend(Graphics g, float x, float y, params object[] items)
        {
            for (int i = 0; i + 1 < items.Length; i += 2)
            {
                var c = (Color)items[i + 1];
                Theme.FillRound(g, c, new RectangleF(x, y + 5, 12, 4), 2);
                string t = (string)items[i];
                Theme.Draw(g, t, Theme.F(12), Theme.Text, new RectangleF(x + 16, y, 200, 16), ContentAlignment.TopLeft);
                x += 26 + g.MeasureString(t, Theme.F(12)).Width;
            }
        }

        void DrawLive(Graphics g, RectangleF r)
        {
            var a = Theme.Card(g, r, "Entradas — últimos 20 segundos");
            var en = Main.EngineRef;
            Legend(g, a.Right - 560, r.Y + 9, "Acelerador", Theme.Green, "Freio", Theme.Red, "TC atuando", Theme.Tc, "ABS atuando", Theme.Abs,
                   "Volante", Color.FromArgb(150, 150, 160, 255), "Velocidade", Theme.Muted);
            Grid(g, a, 4);
            int n = en.HCount;
            if (n < 2) return;
            Series(g, a, en.HSpeed, n, en.HPos, 0, 340, Color.FromArgb(150, Theme.Muted), 1.5f);
            Series(g, a, en.HSteer, n, en.HPos, -1, 1, Color.FromArgb(150, 150, 160, 255), 1.5f);
            var aid = new byte[n];
            for (int i = 0; i < n; i++) aid[i] = en.HAid[(en.HPos - n + i + Engine.HistLen) % Engine.HistLen];
            Theme.HighlightLine(g, Points(a, en.HThr, n, en.HPos, 0, 1), aid, Engine.AidTc, Theme.Green, Theme.Tc, 2f);
            Theme.HighlightLine(g, Points(a, en.HBrk, n, en.HPos, 0, 1), aid, Engine.AidAbs, Theme.Red, Theme.Abs, 2f);
        }

        static PointF[] Points(RectangleF a, float[] buf, int count, int pos, float min, float max)
        {
            int len = buf.Length;
            var pts = new PointF[count];
            for (int i = 0; i < count; i++)
            {
                int idx = (pos - count + i + len) % len;
                float v = Math.Max(0, Math.Min(1, (buf[idx] - min) / (max - min)));
                pts[i] = new PointF(a.X + a.Width * (i + (len - count)) / (len - 1), a.Bottom - v * a.Height);
            }
            return pts;
        }

        static void Grid(Graphics g, RectangleF a, int rows)
        {
            using (var p = new Pen(Color.FromArgb(40, 255, 255, 255)))
                for (int i = 0; i <= rows; i++)
                {
                    float y = a.Y + a.Height * i / rows;
                    g.DrawLine(p, a.X, y, a.Right, y);
                }
        }

        static void Series(Graphics g, RectangleF a, float[] buf, int count, int pos, float min, float max, Color c, float width)
        {
            int len = buf.Length;
            var pts = new PointF[count];
            for (int i = 0; i < count; i++)
            {
                int idx = (pos - count + i + len) % len;
                float v = (buf[idx] - min) / (max - min);
                v = Math.Max(0, Math.Min(1, v));
                pts[i] = new PointF(a.X + a.Width * (i + (len - count)) / (len - 1), a.Bottom - v * a.Height);
            }
            using (var p = new Pen(c, width) { LineJoin = LineJoin.Round }) g.DrawLines(p, pts);
        }

        void DrawCompare(Graphics g, RectangleF r)
        {
            var en = Main.EngineRef;
            var a = Theme.Card(g, r, "Última volta x recorde pessoal (velocidade e delta por distância)");
            Legend(g, a.Right - 330, r.Y + 9, "Última volta", Theme.Accent, "Recorde pessoal", Theme.Purple, "Delta", Theme.Yellow);
            var last = en.LastTrace; var best = en.BestTrace;
            if ((last == null || last.Count < 10) && (best == null || best.Count < 10))
            {
                Theme.Draw(g, "Complete uma volta para ver a comparação.", Theme.F(15), Theme.Muted, a, ContentAlignment.MiddleCenter);
                return;
            }
            var sp = new RectangleF(a.X + 40, a.Y, a.Width - 40, a.Height * 0.68f);
            var dl = new RectangleF(a.X + 40, sp.Bottom + 14, a.Width - 40, a.Height - sp.Height - 14);
            float maxDist = 1;
            if (last != null && last.Count > 0) maxDist = Math.Max(maxDist, last[last.Count - 1].Dist);
            if (best != null && best.Count > 0) maxDist = Math.Max(maxDist, best[best.Count - 1].Dist);
            float maxSpeed = 50;
            foreach (var l in new[] { last, best }) if (l != null) foreach (var p in l) maxSpeed = Math.Max(maxSpeed, p.Speed);
            maxSpeed = (float)Math.Ceiling(maxSpeed / 50) * 50;

            Grid(g, sp, 4);
            for (int i = 0; i <= 4; i++)
                Theme.Draw(g, (maxSpeed * (4 - i) / 4).ToString("0"), Theme.F(10), Theme.Muted, new RectangleF(a.X, sp.Y + sp.Height * i / 4 - 7, 36, 14), ContentAlignment.MiddleRight);
            if (best != null) Trace(g, sp, best, maxDist, maxSpeed, Theme.Purple);
            if (last != null) Trace(g, sp, last, maxDist, maxSpeed, Theme.Accent);

            // delta acumulado ao longo da volta
            using (var p = new Pen(Color.FromArgb(60, 255, 255, 255))) g.DrawLine(p, dl.X, dl.Y + dl.Height / 2, dl.Right, dl.Y + dl.Height / 2);
            if (last != null && best != null && last != best)
            {
                var pts = new List<PointF>();
                double maxAbs = 0.5;
                var vals = new List<double>();
                foreach (var p in last)
                {
                    double tb = Engine.TimeAt(best, p.Dist);
                    vals.Add(double.IsNaN(tb) ? double.NaN : p.Time - tb);
                    if (!double.IsNaN(tb)) maxAbs = Math.Max(maxAbs, Math.Abs(p.Time - tb));
                }
                for (int i = 0; i < last.Count; i++)
                {
                    if (double.IsNaN(vals[i])) continue;
                    pts.Add(new PointF(dl.X + dl.Width * last[i].Dist / maxDist, dl.Y + dl.Height / 2 - (float)(vals[i] / maxAbs) * dl.Height / 2));
                }
                if (pts.Count > 1) using (var pen = new Pen(Theme.Yellow, 1.8f)) g.DrawLines(pen, pts.ToArray());
                Theme.Draw(g, "+" + maxAbs.ToString("0.0") + "s", Theme.F(10), Theme.Muted, new RectangleF(a.X, dl.Y, 36, 14), ContentAlignment.TopRight);
                Theme.Draw(g, "−" + maxAbs.ToString("0.0") + "s", Theme.F(10), Theme.Muted, new RectangleF(a.X, dl.Bottom - 14, 36, 14), ContentAlignment.BottomRight);
            }
            else Theme.Draw(g, "Delta aparece quando houver uma volta diferente do recorde.", Theme.F(12), Theme.Muted, dl, ContentAlignment.MiddleCenter);
        }

        static void Trace(Graphics g, RectangleF a, List<TracePoint> tr, float maxDist, float maxSpeed, Color c)
        {
            if (tr.Count < 2) return;
            var pts = new PointF[tr.Count];
            for (int i = 0; i < tr.Count; i++)
                pts[i] = new PointF(a.X + a.Width * tr[i].Dist / maxDist, a.Bottom - a.Height * tr[i].Speed / maxSpeed);
            using (var p = new Pen(c, 1.8f) { LineJoin = LineJoin.Round }) g.DrawLines(p, pts);
        }
    }
}
