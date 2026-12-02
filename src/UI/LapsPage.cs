using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PilotApp
{
    /// <summary>Histórico das SUAS voltas (nenhum dado de outros pilotos).</summary>
    public class LapsPage : Page
    {
        int scroll;

        public LapsPage(MainForm m) : base(m)
        {
            var b = Ui.Button(this, "Abrir pasta de dados", 0, 0, 190, () =>
            {
                try { Process.Start("explorer.exe", Settings.DataDir); } catch (Exception) { }
            });
            b.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            Resize += (s, e) => { b.Left = Width - 14 - b.Width; b.Top = 14; };
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            scroll = Math.Max(0, scroll - Math.Sign(e.Delta) * 3);
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { Focus(); base.OnMouseEnter(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Setup(g);
            g.Clear(Theme.Bg);
            var en = Main.EngineRef;
            float m = 14, W = Width - 2 * m - 204;

            var valid = en.Laps.Where(l => l.Valid && !l.Pit).Select(l => l.Time).ToList();
            double avg = valid.Count > 0 ? valid.Skip(Math.Max(0, valid.Count - 5)).Average() : -1;
            double sd = -1;
            if (valid.Count >= 3)
            {
                var last = valid.Skip(Math.Max(0, valid.Count - 10)).ToList();
                double mu = last.Average();
                sd = Math.Sqrt(last.Sum(v => (v - mu) * (v - mu)) / last.Count);
            }
            double ideal = en.BestS1 > 0 && en.BestS2 > 0 && en.BestS3 > 0 ? en.BestS1 + en.BestS2 + en.BestS3 : -1;

            string[] labels = { "Recorde pessoal", "Melhor da sessão", "Volta ideal (setores)", "Média últimas 5", "Consistência (σ)" };
            string[] values = { Theme.LapTime(en.PersonalBest), Theme.LapTime(en.SessionBest), Theme.LapTime(ideal), Theme.LapTime(avg),
                                sd >= 0 ? "±" + sd.ToString("0.000") + "s" : "--" };
            Color[] cols = { Theme.Purple, Theme.Green, Theme.Cyan, Theme.Text, Theme.Text };
            float cw = (W - m * 4) / 5;
            for (int i = 0; i < 5; i++)
            {
                var a = Theme.Card(g, new RectangleF(m + i * (cw + m), m, cw, 78), null);
                Theme.Stat(g, a, labels[i], values[i], cols[i], 24);
            }

            var tr = new RectangleF(m, m + 78 + m, Width - 2 * m, Height - 78 - 3 * m);
            var ta = Theme.Card(g, tr, "Suas voltas — " + (Main.Snap.TrackName.Length > 0 ? Main.Snap.TrackName : "sem pista"));
            string[] heads = { "Volta", "Tempo", "S1", "S2", "S3", "Δ recorde", "Combustível", "TC", "ABS", "Sessão", "Obs." };
            float[] widths = { 0.06f, 0.13f, 0.09f, 0.09f, 0.09f, 0.1f, 0.1f, 0.07f, 0.07f, 0.1f, 0.1f };
            float rowH = 28, y = ta.Y;
            float x = ta.X;
            for (int c = 0; c < heads.Length; c++)
            {
                Theme.Draw(g, heads[c], Theme.F(12, true), Theme.Muted, new RectangleF(x, y, ta.Width * widths[c], rowH), ContentAlignment.MiddleLeft);
                x += ta.Width * widths[c];
            }
            y += rowH;
            using (var p = new Pen(Theme.Border)) g.DrawLine(p, ta.X, y, ta.Right, y);

            var laps = en.Laps.AsEnumerable().Reverse().ToList();
            int visible = (int)((ta.Bottom - y) / rowH);
            scroll = Math.Min(scroll, Math.Max(0, laps.Count - visible));
            if (laps.Count == 0)
                Theme.Draw(g, "Nenhuma volta completa ainda. As voltas são salvas em Documentos\\PilotApp\\voltas.csv", Theme.F(14), Theme.Muted,
                           new RectangleF(ta.X, y + 20, ta.Width, 30), ContentAlignment.MiddleCenter);

            for (int i = scroll; i < laps.Count && y + rowH <= ta.Bottom + 4; i++)
            {
                var l = laps[i];
                if ((i % 2) == 0) Theme.FillRound(g, Color.FromArgb(14, 255, 255, 255), new RectangleF(ta.X - 6, y + 1, ta.Width + 12, rowH - 2), 4);
                Color tc = !l.Valid ? Theme.Red : l.PersonalBest ? Theme.Purple : l.SessionBest ? Theme.Green : Theme.Text;
                string delta = l.Valid && en.PersonalBest > 0 ? Theme.Delta(l.Time - en.PersonalBest) : "";
                string obs = (!l.Valid ? "inválida " : "") + (l.Pit ? "box " : "") + (l.PersonalBest ? "recorde " : l.SessionBest ? "melhor " : "");
                string[] cells = { l.Number.ToString(), Theme.LapTime(l.Time), Theme.Sec(l.S1), Theme.Sec(l.S2), Theme.Sec(l.S3), delta,
                                   l.FuelUsed > 0 ? l.FuelUsed.ToString("0.00") + " L" : "--",
                                   l.TcSec > 0.05 ? l.TcSec.ToString("0.0") + " s" : "—", l.AbsSec > 0.05 ? l.AbsSec.ToString("0.0") + " s" : "—",
                                   l.Session, obs.Trim() };
                x = ta.X;
                for (int c = 0; c < cells.Length; c++)
                {
                    Color cc = c == 1 ? tc : c == 5 ? (l.Time - en.PersonalBest <= 0 ? Theme.Green : Theme.Muted) : c == 10 ? Theme.Muted : Theme.Text;
                    if (c == 7) cc = l.TcSec > 0.05 ? Theme.Tc : Theme.Muted;
                    if (c == 8) cc = l.AbsSec > 0.05 ? Theme.Abs : Theme.Muted;
                    Color sc = cc;
                    if (c >= 2 && c <= 4)
                    {
                        double sv = c == 2 ? l.S1 : c == 3 ? l.S2 : l.S3;
                        double sb = c == 2 ? en.BestS1 : c == 3 ? en.BestS2 : en.BestS3;
                        if (sv > 0 && sb > 0 && Math.Abs(sv - sb) < 0.0005) sc = Theme.Purple;
                        cc = sc;
                    }
                    Theme.Draw(g, cells[c], c == 1 ? Theme.Num(16, true) : Theme.Num(15), cc, new RectangleF(x, y, ta.Width * widths[c], rowH), ContentAlignment.MiddleLeft);
                    x += ta.Width * widths[c];
                }
                y += rowH;
            }
        }
    }
}
