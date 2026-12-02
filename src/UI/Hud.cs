using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PilotApp
{
    /// <summary>Definição de um elemento do HUD (cada um vira uma janela de overlay independente).</summary>
    public class HudDef
    {
        public string Key, Name, Description;
        public int BaseW, BaseH;          // tamanho de desenho em 100% numa tela de 1080 p
        public float DefX, DefY;          // posição padrão relativa ao "grupo" do HUD, em unidades base
        public bool TopCenter;            // posição padrão no alto e centralizado (delta)
        public bool EveryFrame = true;    // redesenhar a cada quadro (pedais/volante) ou a cada 3
        public Action<Graphics, MainForm, bool> Draw; // (g, main, destravado)
    }

    public class HudOverlay : LayeredOverlay
    {
        public readonly HudDef Def;
        readonly MainForm main;
        public HudOverlay(MainForm main, HudDef def) { this.main = main; Def = def; Text = "PilotApp " + def.Name; }

        protected override void Render(Graphics g, int w, int h)
        {
            float k = (float)w / Def.BaseW;
            g.ScaleTransform(k, k);
            Def.Draw(g, main, !Locked);
        }
    }

    /// <summary>Todos os elementos do HUD e como cada um é desenhado.</summary>
    public static class Huds
    {
        public static readonly HudDef[] All =
        {
            new HudDef { Key = "troca", Name = "Luzes de troca", Description = "LEDs de rotação; pisca TROCA! na hora certa",
                         BaseW = 520, BaseH = 46, DefX = 310, DefY = 0, Draw = Shift },
            new HudDef { Key = "grafico", Name = "Gráfico dos pedais", Description = "acelerador e freio dos últimos 6 segundos",
                         BaseW = 300, BaseH = 140, DefX = 0, DefY = 56, Draw = PedalGraph },
            new HudDef { Key = "pedais", Name = "Pedais", Description = "barras do acelerador e do freio",
                         BaseW = 130, BaseH = 230, DefX = 310, DefY = 56, Draw = Pedals },
            new HudDef { Key = "volante", Name = "Volante e velocidade", Description = "círculo que gira com o volante, velocidade no meio",
                         BaseW = 200, BaseH = 200, DefX = 450, DefY = 56, Draw = Wheel },
            new HudDef { Key = "marcha", Name = "Marcha", Description = "marcha atual (azul na hora de trocar)",
                         BaseW = 96, BaseH = 84, DefX = 502, DefY = 264, Draw = Gear },
            new HudDef { Key = "combustivel", Name = "Combustível", Description = "tanque, gasto por volta, média e autonomia",
                         BaseW = 170, BaseH = 250, DefX = 660, DefY = 56, EveryFrame = false, Draw = Fuel },
            new HudDef { Key = "delta", Name = "Delta", Description = "delta para o recorde, última volta e combustível",
                         BaseW = 300, BaseH = 76, TopCenter = true, EveryFrame = false, Draw = Delta },
        };

        /// <summary>Largura total do grupo padrão (unidades base), para não sair da tela.</summary>
        public const float GroupW = 830;

        // ---------------- helpers ----------------
        static void Bg(Graphics g, float w, float h, bool unlocked)
        {
            using (var p = Theme.Round(new RectangleF(1, 1, w - 2, h - 2), Math.Min(14, h / 4)))
            {
                using (var b = new SolidBrush(Color.FromArgb(252, 12, 15, 20))) g.FillPath(b, p);
                using (var pen = new Pen(unlocked ? Theme.Accent : Color.FromArgb(90, 120, 130, 145), unlocked ? 2 : 1)) g.DrawPath(pen, p);
            }
        }

        static void DragHint(Graphics g, float w, float h, bool unlocked)
        {
            if (unlocked)
                Theme.Draw(g, "arraste", Theme.F(10, true), Theme.Accent, new RectangleF(4, h - 15, w - 8, 12), ContentAlignment.MiddleRight);
        }

        static bool ShiftNow(Snapshot s) { return s.MaxRpm > 0 && s.Rpm / s.MaxRpm >= 0.965; }

        // ---------------- elementos ----------------
        static void Shift(Graphics g, MainForm m, bool unlocked)
        {
            const float W = 520, H = 46;
            Bg(g, W, H, unlocked);
            var s = m.Snap;
            double frac = s.MaxRpm > 0 ? s.Rpm / s.MaxRpm : 0;
            bool shift = ShiftNow(s);
            bool flash = shift && (Environment.TickCount / 80) % 2 == 0;
            int leds = 15;
            float lx = 12, ly = 12, area = W - 12 - 96, lw = (area - (leds - 1) * 5) / leds, lh = 22;
            for (int i = 0; i < leds; i++)
            {
                double th = 0.72 + 0.24 * i / (leds - 1);
                Color c = i < 5 ? Theme.Green : i < 10 ? Theme.Yellow : Theme.Red;
                if (shift) c = flash ? Theme.Blue : Color.FromArgb(40, 255, 255, 255);
                else if (frac < th) c = Color.FromArgb(32, 255, 255, 255);
                Theme.FillRound(g, c, new RectangleF(lx + i * (lw + 5), ly, lw, lh), 4);
            }
            if (shift)
                Theme.Draw(g, "TROCA!", Theme.F(15, true), Color.White, new RectangleF(lx, ly, area, lh), ContentAlignment.MiddleCenter);
            Theme.Draw(g, s.Rpm.ToString("0"), Theme.Num(18, true), shift ? Theme.Blue : Color.White, new RectangleF(W - 96, 6, 84, 22), ContentAlignment.MiddleRight);
            Theme.Draw(g, "rpm", Theme.F(10), Theme.Muted, new RectangleF(W - 96, 26, 84, 12), ContentAlignment.MiddleRight);
        }

        static void PedalGraph(Graphics g, MainForm m, bool unlocked)
        {
            const float W = 300, H = 140;
            Bg(g, W, H, unlocked);
            var e = m.EngineRef;
            Theme.Draw(g, "PEDAIS", Theme.F(10, true), Theme.Muted, new RectangleF(12, 6, 60, 12), ContentAlignment.TopLeft);
            Theme.Draw(g, "acel", Theme.F(10, true), Theme.Green, new RectangleF(62, 6, 30, 12), ContentAlignment.TopLeft);
            Theme.Draw(g, "freio", Theme.F(10, true), Theme.Red, new RectangleF(92, 6, 36, 12), ContentAlignment.TopLeft);
            // luzes que acendem quando o auxílio atua
            Theme.AidLight(g, new RectangleF(W - 92, 4, 34, 15), "TC", e.TcActive, Theme.Tc);
            Theme.AidLight(g, new RectangleF(W - 52, 4, 40, 15), "ABS", e.AbsActive, Theme.Abs);
            var a = new RectangleF(12, 24, W - 24, H - 36);
            using (var pen = new Pen(Color.FromArgb(35, 255, 255, 255)))
                for (int i = 0; i <= 4; i++) g.DrawLine(pen, a.X, a.Y + a.Height * i / 4, a.Right, a.Y + a.Height * i / 4);

            int n = Math.Min(e.HCount, 360); // ~6 s
            if (n >= 2)
            {
                var thr = new PointF[n];
                var brk = new PointF[n];
                var aid = new byte[n];
                int len = e.HThr.Length;
                for (int i = 0; i < n; i++)
                {
                    int idx = (e.HPos - n + i + len) % len;
                    aid[i] = e.HAid[idx];
                    float x = a.X + a.Width * (i + 360 - n) / 359f;
                    thr[i] = new PointF(x, a.Bottom - a.Height * Clamp01(e.HThr[idx]));
                    brk[i] = new PointF(x, a.Bottom - a.Height * Clamp01(e.HBrk[idx]));
                }
                using (var path = new GraphicsPath())
                {
                    path.AddLines(thr);
                    path.AddLine(thr[n - 1].X, a.Bottom, thr[0].X, a.Bottom);
                    path.CloseFigure();
                    using (var b = new SolidBrush(Color.FromArgb(45, Theme.Green))) g.FillPath(b, path);
                }
                // linha muda de cor onde o TC (acelerador) ou o ABS (freio) atuou
                Theme.HighlightLine(g, thr, aid, Engine.AidTc, Theme.Green, Theme.Tc, 2.2f);
                Theme.HighlightLine(g, brk, aid, Engine.AidAbs, Theme.Red, Theme.Abs, 2.2f);
            }
            DragHint(g, W, H, unlocked);
        }

        static float Clamp01(float v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        static void Pedals(Graphics g, MainForm m, bool unlocked)
        {
            const float W = 130, H = 230;
            Bg(g, W, H, unlocked);
            var s = m.Snap;
            float by = 30, bh = H - by - 30, bw = 36;
            var e = m.EngineRef;
            Bar(g, new RectangleF(18, by, bw, bh), s.Throttle, e.TcActive ? Theme.Tc : Theme.Green, e.TcActive ? "TC" : "ACEL");
            Bar(g, new RectangleF(W - 18 - bw, by, bw, bh), s.Brake, e.AbsActive ? Theme.Abs : Theme.Red, e.AbsActive ? "ABS" : "FREIO");
        }

        static void Bar(Graphics g, RectangleF r, double v, Color c, string label)
        {
            v = Math.Max(0, Math.Min(1, v));
            Theme.FillRound(g, Color.FromArgb(40, 255, 255, 255), r, 6);
            if (v > 0.005)
                Theme.FillRound(g, c, new RectangleF(r.X, r.Bottom - r.Height * (float)v, r.Width, r.Height * (float)v), 6);
            Theme.Draw(g, (v * 100).ToString("0"), Theme.Num(14, true), Color.White, new RectangleF(r.X - 12, r.Y - 20, r.Width + 24, 18), ContentAlignment.BottomCenter);
            Theme.Draw(g, label, Theme.F(10, true), Theme.Muted, new RectangleF(r.X - 14, r.Bottom + 5, r.Width + 28, 14), ContentAlignment.TopCenter);
        }

        static void Wheel(Graphics g, MainForm m, bool unlocked)
        {
            const float W = 200, H = 200;
            Bg(g, W, H, unlocked);
            var s = m.Snap;
            float cx = W / 2, cy = H / 2, r = 78;
            using (var pen = new Pen(Color.FromArgb(70, 255, 255, 255), 9)) g.DrawEllipse(pen, cx - r, cy - r, r * 2, r * 2);
            double range = s.SteeringRangeDeg > 1 ? s.SteeringRangeDeg : m.Cfg.WheelRotationDeg;
            float ang = (float)(s.Steering * range / 2); // graus do volante (positivo = direita)
            if (Math.Abs(ang) > 0.5f)
            {
                float sweep = Math.Max(-359, Math.Min(359, ang));
                using (var pen = new Pen(Theme.Cyan, 9) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(pen, cx - r, cy - r, r * 2, r * 2, -90, sweep);
            }
            double rad = (ang - 90) * Math.PI / 180;
            float mx = cx + (float)Math.Cos(rad) * r, my = cy + (float)Math.Sin(rad) * r;
            using (var b = new SolidBrush(Theme.Accent)) g.FillEllipse(b, mx - 10, my - 10, 20, 20);
            using (var pen = new Pen(Color.White, 2.5f)) g.DrawEllipse(pen, mx - 10, my - 10, 20, 20);
            Theme.Draw(g, s.SpeedKmh.ToString("0"), Theme.Num(50, true), Color.White, new RectangleF(cx - r, cy - 36, r * 2, 56), ContentAlignment.MiddleCenter);
            Theme.Draw(g, "km/h", Theme.F(13), Theme.Muted, new RectangleF(cx - r, cy + 20, r * 2, 18), ContentAlignment.TopCenter);
        }

        static void Gear(Graphics g, MainForm m, bool unlocked)
        {
            const float W = 96, H = 84;
            Bg(g, W, H, unlocked);
            var s = m.Snap;
            string gear = s.Gear < 0 ? "R" : s.Gear == 0 ? "N" : s.Gear.ToString();
            Theme.Draw(g, gear, Theme.Num(56, true), ShiftNow(s) ? Theme.Blue : Theme.Accent, new RectangleF(0, 2, W, H - 14), ContentAlignment.MiddleCenter);
            if (s.Limiter)
                Theme.Draw(g, "LIMITADOR", Theme.F(10, true), Theme.Yellow, new RectangleF(0, H - 16, W, 12), ContentAlignment.MiddleCenter);
        }

        static void Fuel(Graphics g, MainForm m, bool unlocked)
        {
            const float W = 170, H = 250;
            Bg(g, W, H, unlocked);
            var s = m.Snap; var e = m.EngineRef;
            float x = 14, w = W - 28, y = 10;
            Theme.Draw(g, "COMBUSTÍVEL", Theme.F(11, true), Theme.Muted, new RectangleF(x, y, w, 14), ContentAlignment.TopLeft);
            Theme.Draw(g, s.Fuel.ToString("0.0") + " L", Theme.Num(28, true), Color.White, new RectangleF(x, y + 14, w, 34), ContentAlignment.TopLeft);
            double cap = s.FuelCapacity > 0 ? s.FuelCapacity : 100;
            double lf = e.FuelLapsLeft;
            Color fc = lf > 0 && lf < 2 ? Theme.Red : lf > 0 && lf < 4 ? Theme.Yellow : Theme.Green;
            Theme.Bar(g, new RectangleF(x, y + 52, w, 7), s.Fuel / cap, fc, false);
            Row(g, x, y + 68, w, "nesta volta", e.FuelThisLap.ToString("0.00") + " L", Color.White);
            Row(g, x, y + 98, w, "última volta", e.FuelLastLap > 0 ? e.FuelLastLap.ToString("0.00") + " L" : "--", Color.White);
            Row(g, x, y + 128, w, "média/volta", e.FuelAvg > 0 ? e.FuelAvg.ToString("0.00") + " L" : "medindo", Color.White);
            Row(g, x, y + 158, w, "dá para", lf > 0 ? lf.ToString("0.0") + " voltas" : "--", fc);
            if (!double.IsNaN(e.FuelToEnd))
                Row(g, x, y + 188, w, "p/ terminar", e.FuelToEnd > 0 ? "+" + e.FuelToEnd.ToString("0.0") + " L" : "sobra",
                    e.FuelToEnd > 0 ? Theme.Yellow : Theme.Green);
            DragHint(g, W, H, unlocked);
        }

        static void Row(Graphics g, float x, float y, float w, string label, string value, Color c)
        {
            Theme.Draw(g, label, Theme.F(11), Theme.Muted, new RectangleF(x, y, w, 13), ContentAlignment.TopLeft);
            Theme.Draw(g, value, Theme.Num(16, true), c, new RectangleF(x, y + 12, w, 18), ContentAlignment.TopLeft);
        }

        static void Delta(Graphics g, MainForm m, bool unlocked)
        {
            const float W = 300, H = 76;
            Bg(g, W, H, unlocked);
            var e = m.EngineRef; var s = m.Snap;
            double d = e.Delta;
            Color dc = double.IsNaN(d) ? Theme.Muted : d <= 0 ? Theme.Green : Theme.Red;
            Theme.Draw(g, "DELTA", Theme.F(10, true), Theme.Muted, new RectangleF(14, 7, 120, 12), ContentAlignment.TopLeft);
            Theme.Draw(g, Theme.Delta(d), Theme.Num(32, true), dc, new RectangleF(10, 18, 130, 40), ContentAlignment.MiddleLeft);
            var bar = new RectangleF(14, H - 13, 120, 6);
            Theme.FillRound(g, Theme.Panel2, bar, 3);
            if (!double.IsNaN(d))
            {
                float mid = bar.X + bar.Width / 2, len = (float)Math.Max(-1, Math.Min(1, d)) * bar.Width / 2;
                Theme.FillRound(g, dc, len >= 0 ? new RectangleF(mid, bar.Y, len, bar.Height) : new RectangleF(mid + len, bar.Y, -len, bar.Height), 3);
            }
            float x2 = 150;
            Theme.Draw(g, "ÚLTIMA", Theme.F(10, true), Theme.Muted, new RectangleF(x2, 7, 100, 12), ContentAlignment.TopLeft);
            Theme.Draw(g, Theme.LapTime(s.LastLap), Theme.Num(19, true), Theme.Text, new RectangleF(x2, 19, W - x2 - 10, 22), ContentAlignment.TopLeft);
            string fuel = e.FuelLapsLeft > 0 ? e.FuelLapsLeft.ToString("0.0") + " voltas" : s.Fuel.ToString("0.0") + " L";
            Color fc = e.FuelLapsLeft > 0 && e.FuelLapsLeft < 2 ? Theme.Red : e.FuelLapsLeft > 0 && e.FuelLapsLeft < 4 ? Theme.Yellow : Theme.Text;
            Theme.Draw(g, "COMB.", Theme.F(10, true), Theme.Muted, new RectangleF(x2, 47, 50, 14), ContentAlignment.TopLeft);
            Theme.Draw(g, fuel, Theme.Num(14, true), fc, new RectangleF(x2 + 44, 44, W - x2 - 54, 18), ContentAlignment.TopLeft);
        }
    }
}
