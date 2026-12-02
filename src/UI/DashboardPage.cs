using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace PilotApp
{
    /// <summary>Painel principal ao vivo (somente o seu carro).</summary>
    public class DashboardPage : Page
    {
        public DashboardPage(MainForm m) : base(m) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Setup(g);
            g.Clear(Theme.Bg);
            var s = Main.Snap;
            var en = Main.EngineRef;

            float m = 14, W = Width - m * 2, H = Height - m * 2;
            float c1 = W * 0.33f, c2 = W * 0.36f, c3 = W - c1 - c2 - m * 2;
            float r1 = H * 0.46f, r2 = H - r1 - m;
            float x1 = m, x2 = m + c1 + m, x3 = x2 + c2 + m, y1 = m, y2 = m + r1 + m;

            DrawCar(g, new RectangleF(x1, y1, c1, r1), s);
            DrawLap(g, new RectangleF(x2, y1, c2, r1), s, en);
            DrawFuel(g, new RectangleF(x3, y1, c3, r1), s, en);
            DrawInputs(g, new RectangleF(x1, y2, c1, r2), s, en);
            DrawTyres(g, new RectangleF(x2, y2, c2, r2), s);
            DrawStatus(g, new RectangleF(x3, y2, c3, r2), s);
        }

        void DrawCar(Graphics g, RectangleF r, Snapshot s)
        {
            var a = Theme.Card(g, r, "Motor");
            // luzes de troca
            int leds = 15;
            float lw = (a.Width - (leds - 1) * 4) / leds;
            double frac = s.MaxRpm > 0 ? s.Rpm / s.MaxRpm : 0;
            bool flash = frac > 0.97 && (Environment.TickCount / 90) % 2 == 0;
            for (int i = 0; i < leds; i++)
            {
                double th = 0.70 + 0.27 * i / (leds - 1);
                Color c = i < 5 ? Theme.Green : i < 10 ? Theme.Yellow : Theme.Red;
                if (frac > 0.97) c = flash ? Theme.Blue : Theme.Panel2;
                else if (frac < th) c = Theme.Panel2;
                Theme.FillRound(g, c, new RectangleF(a.X + i * (lw + 4), a.Y, lw, 12), 3);
            }
            string gear = s.Gear < 0 ? "R" : s.Gear == 0 ? "N" : s.Gear.ToString();
            float gh = a.Height - 40;
            float gearSize = Math.Min(gh * 0.8f, a.Width * 0.4f);
            float speedSize = Math.Min(gh * 0.4f, a.Width * 0.2f);
            Theme.Draw(g, gear, Theme.Num(gearSize, true), Theme.Text, new RectangleF(a.X, a.Y + 16, a.Width * 0.42f, gh), ContentAlignment.MiddleCenter);
            Theme.Draw(g, s.SpeedKmh.ToString("0"), Theme.Num(speedSize, true), Theme.Text,
                       new RectangleF(a.X + a.Width * 0.42f, a.Y + 16, a.Width * 0.58f, gh * 0.62f), ContentAlignment.BottomCenter);
            Theme.Draw(g, "km/h", Theme.F(14), Theme.Muted, new RectangleF(a.X + a.Width * 0.42f, a.Y + 16 + gh * 0.62f, a.Width * 0.58f, 22), ContentAlignment.TopCenter);
            Theme.Draw(g, s.Rpm.ToString("0") + " rpm", Theme.Num(16), Theme.Muted, new RectangleF(a.X, a.Bottom - 22, a.Width, 22), ContentAlignment.MiddleLeft);
            string lim = s.Limiter ? "LIMITADOR" : "";
            Theme.Draw(g, lim, Theme.F(14, true), Theme.Yellow, new RectangleF(a.X, a.Bottom - 22, a.Width, 22), ContentAlignment.MiddleRight);
        }

        void DrawLap(Graphics g, RectangleF r, Snapshot s, Engine en)
        {
            var a = Theme.Card(g, r, "Volta " + (s.TotalLaps + 1));
            float big = Math.Min(a.Height * 0.24f, a.Width * 0.13f);
            Theme.Draw(g, Theme.LapTime(en.TimeIntoLap > 0 ? en.TimeIntoLap : -1), Theme.Num(big, true), Theme.Text,
                       new RectangleF(a.X, a.Y, a.Width * 0.6f, big * 1.25f), ContentAlignment.MiddleLeft);
            double d = en.Delta;
            Color dc = double.IsNaN(d) ? Theme.Muted : d <= 0 ? Theme.Green : Theme.Red;
            Theme.Draw(g, Theme.Delta(d), Theme.Num(big * 0.9f, true), dc, new RectangleF(a.X + a.Width * 0.6f, a.Y, a.Width * 0.4f, big * 1.25f), ContentAlignment.MiddleRight);

            float by = a.Y + big * 1.3f;
            var bar = new RectangleF(a.X, by, a.Width, 8);
            Theme.FillRound(g, Theme.Panel2, bar, 4);
            if (!double.IsNaN(d))
            {
                float mid = bar.X + bar.Width / 2, len = (float)Math.Max(-1, Math.Min(1, d)) * bar.Width / 2;
                Theme.FillRound(g, dc, len >= 0 ? new RectangleF(mid, bar.Y, len, 8) : new RectangleF(mid + len, bar.Y, -len, 8), 4);
            }
            using (var p = new Pen(Theme.Muted)) g.DrawLine(p, bar.X + bar.Width / 2, bar.Y - 3, bar.X + bar.Width / 2, bar.Bottom + 3);
            Theme.Draw(g, "delta para o seu recorde pessoal", Theme.F(11), Theme.Muted, new RectangleF(a.X, by + 10, a.Width, 16), ContentAlignment.TopCenter);

            float sy = by + 32, cw = a.Width / 3;
            Theme.Stat(g, new RectangleF(a.X, sy, cw, 46), "Última", Theme.LapTime(s.LastLap), Theme.Text, 22);
            Theme.Stat(g, new RectangleF(a.X + cw, sy, cw, 46), "Melhor (sessão)", Theme.LapTime(en.SessionBest), Theme.Green, 22);
            Theme.Stat(g, new RectangleF(a.X + cw * 2, sy, cw, 46), "Recorde pessoal", Theme.LapTime(en.PersonalBest), Theme.Purple, 22);

            // setores da volta atual
            float ty = sy + 54;
            if (ty + 40 > a.Bottom) return;
            double s1 = s.CurS1 > 0 ? s.CurS1 : -1;
            double s2 = s.CurS2 > 0 && s.CurS1 > 0 ? s.CurS2 - s.CurS1 : -1;
            double[] cur = { s1, s2, -1 };
            double[] best = { en.BestS1, en.BestS2, en.BestS3 };
            int curSector = s.Sector == 0 ? 2 : s.Sector - 1;
            for (int i = 0; i < 3; i++)
            {
                var sr = new RectangleF(a.X + i * cw + (i > 0 ? 4 : 0), ty, cw - 4, Math.Min(46, a.Bottom - ty));
                Color bg = i == curSector ? Theme.Lerp(Theme.Panel2, Theme.Accent, 0.18) : Theme.Panel2;
                Theme.FillRound(g, bg, sr, 6);
                Color vc = Theme.Text;
                if (cur[i] > 0 && best[i] > 0) vc = cur[i] <= best[i] + 0.0005 ? Theme.Purple : cur[i] - best[i] < 0.3 ? Theme.Yellow : Theme.Text;
                Theme.Draw(g, "S" + (i + 1), Theme.F(11, true), Theme.Muted, new RectangleF(sr.X + 8, sr.Y + 4, 30, 14), ContentAlignment.TopLeft);
                string txt = cur[i] > 0 ? Theme.Sec(cur[i]) : (best[i] > 0 ? Theme.Sec(best[i]) : "--.---");
                if (cur[i] <= 0 && best[i] > 0) vc = Theme.Muted;
                Theme.Draw(g, txt, Theme.Num(18, true), vc, new RectangleF(sr.X + 8, sr.Y + 16, sr.Width - 12, sr.Height - 18), ContentAlignment.MiddleLeft);
            }
        }

        void DrawFuel(Graphics g, RectangleF r, Snapshot s, Engine en)
        {
            var a = Theme.Card(g, r, "Combustível & Estratégia");
            double cap = s.FuelCapacity > 0 ? s.FuelCapacity : 100;
            Theme.Draw(g, s.Fuel.ToString("0.0"), Theme.Num(Math.Min(a.Height * 0.22f, 52), true), Theme.Text, new RectangleF(a.X, a.Y, a.Width * 0.6f, 56), ContentAlignment.MiddleLeft);
            Theme.Draw(g, "litros", Theme.F(13), Theme.Muted, new RectangleF(a.X + a.Width * 0.55f, a.Y + 18, a.Width * 0.45f, 30), ContentAlignment.MiddleLeft);
            double lf = en.FuelLapsLeft;
            Color fc = lf > 0 && lf < 2 ? Theme.Red : lf > 0 && lf < 4 ? Theme.Yellow : Theme.Green;
            Theme.Bar(g, new RectangleF(a.X, a.Y + 60, a.Width, 10), s.Fuel / cap, fc, false);

            float y = a.Y + 82, hw = a.Width / 2;
            Theme.Stat(g, new RectangleF(a.X, y, hw, 44), "Consumo médio/volta", en.FuelAvg > 0 ? en.FuelAvg.ToString("0.00") + " L" : "medindo...", Theme.Text, 20);
            Theme.Stat(g, new RectangleF(a.X + hw, y, hw, 44), "Dá para", lf > 0 ? lf.ToString("0.0") + " voltas" : "--", fc, 20);
            y += 50;
            string need = "--";
            Color nc = Theme.Text;
            if (!double.IsNaN(en.FuelToEnd))
            {
                if (en.FuelToEnd > 0) { need = "+" + en.FuelToEnd.ToString("0.0") + " L"; nc = Theme.Yellow; }
                else { need = "sobra " + (-en.FuelToEnd).ToString("0.0") + " L"; nc = Theme.Green; }
            }
            Theme.Stat(g, new RectangleF(a.X, y, hw, 44), "Para terminar", need, nc, 20);
            Theme.Stat(g, new RectangleF(a.X + hw, y, hw, 44), "Voltas até o fim", en.LapsToEnd >= 0 ? en.LapsToEnd.ToString("0.0") : "--", Theme.Text, 20);
            y += 50;
            if (y + 44 > a.Bottom + 6) return;
            Theme.Stat(g, new RectangleF(a.X, y, hw, 44), "Tempo restante", Theme.Clock(en.TimeLeft), Theme.Text, 20);
            string extra = s.Battery > 0.001 ? (s.Battery * 100).ToString("0") + "%" : en.StintLaps.ToString();
            Theme.Stat(g, new RectangleF(a.X + hw, y, hw, 44), s.Battery > 0.001 ? "Bateria (híbrido)" : "Voltas no stint", extra, Theme.Text, 20);
        }

        void DrawInputs(Graphics g, RectangleF r, Snapshot s, Engine en)
        {
            var a = Theme.Card(g, r, "Pedais, volante e FFB");
            var cfg = Main.Cfg;
            float bw = 30, gap = 14, bh = a.Height - 26;
            string[] names = { "EMB", "FREIO", "ACEL" };
            double[] vals = { s.Clutch, s.Brake, s.Throttle };
            Color[] cols = { Theme.Blue, Theme.Red, Theme.Green };
            for (int i = 0; i < 3; i++)
            {
                var br = new RectangleF(a.X + i * (bw + gap), a.Y, bw, bh - 4);
                Theme.Bar(g, br, vals[i], cols[i], true);
                Theme.Draw(g, names[i], Theme.F(10, true), Theme.Muted, new RectangleF(br.X - 8, br.Bottom + 2, bw + 16, 14), ContentAlignment.TopCenter);
                Theme.Draw(g, (vals[i] * 100).ToString("0"), Theme.Num(12, true), Theme.Text, new RectangleF(br.X - 6, br.Y + 2, bw + 12, 16), ContentAlignment.TopCenter);
            }

            // volante
            float vx = a.X + 3 * (bw + gap) + 10;
            float vw = a.Right - vx;
            float wheelD = Math.Min(vw * 0.55f, bh * 0.62f);
            float wcx = vx + vw / 2, wcy = a.Y + wheelD / 2 + 4;
            double range = s.SteeringRangeDeg > 1 ? s.SteeringRangeDeg : cfg.WheelRotationDeg;
            double ang = s.Steering * range / 2;
            var st = g.Save();
            g.TranslateTransform(wcx, wcy);
            g.RotateTransform((float)ang);
            float rad = wheelD / 2;
            using (var pen = new Pen(Theme.Muted, Math.Max(4, wheelD * 0.07f)) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
            {
                g.DrawLine(pen, -rad * 0.92f, 0, -rad * 0.25f, rad * 0.08f);
                g.DrawLine(pen, rad * 0.92f, 0, rad * 0.25f, rad * 0.08f);
                g.DrawLine(pen, 0, rad * 0.3f, 0, rad * 0.92f);
            }
            using (var pen = new Pen(Theme.Text, Math.Max(5, wheelD * 0.09f)))
                g.DrawEllipse(pen, -rad, -rad, wheelD, wheelD);
            Theme.FillRound(g, Theme.Panel2, new RectangleF(-rad * 0.32f, -rad * 0.18f, rad * 0.64f, rad * 0.5f), rad * 0.12f);
            Theme.FillRound(g, Theme.Accent, new RectangleF(-4, -rad - 7, 8, 14), 2);
            g.Restore(st);
            Theme.Draw(g, ang.ToString("0") + "°", Theme.Num(16, true), Theme.Text, new RectangleF(vx, wcy + wheelD / 2 + 4, vw, 20), ContentAlignment.TopCenter);
            Theme.Draw(g, "rotação no jogo: " + range.ToString("0") + "°", Theme.F(11), Theme.Muted, new RectangleF(vx, wcy + wheelD / 2 + 24, vw, 16), ContentAlignment.TopCenter);

            // FFB / torque
            float fy = a.Bottom - 34;
            double tq = Math.Abs(s.SteeringTorque);
            double scaleMax = Math.Max(5, en.TorquePeakSession * 1.1);
            Theme.Draw(g, "Torque " + tq.ToString("0.0") + " Nm · pico " + en.TorquePeakLap.ToString("0.0"),
                       Theme.F(11), Theme.Muted, new RectangleF(vx, fy, vw, 14), ContentAlignment.TopLeft);
            Color tc = tq / scaleMax > 0.92 ? Theme.Red : Theme.Cyan;
            Theme.Bar(g, new RectangleF(vx, fy + 18, vw, 10), tq / scaleMax, tc, false);
        }

        void DrawTyres(Graphics g, RectangleF r, Snapshot s)
        {
            var a = Theme.Card(g, r, "Pneus & freios  ·  " + (s.FrontCompound.Length > 0 ? s.FrontCompound : "--"));
            float gx = 16, gy = 12;
            float tw = (a.Width - gx) / 2, th = (a.Height - gy) / 2;
            string[] names = { "DE", "DD", "TE", "TD" };
            for (int i = 0; i < 4; i++)
            {
                var w = s.Wheels[i];
                var tr = new RectangleF(a.X + (i % 2) * (tw + gx), a.Y + (i / 2) * (th + gy), tw, th);
                Theme.FillRound(g, Theme.Panel2, tr, 8);
                // três faixas de temperatura (esq/centro/dir da banda)
                float bandW = Math.Min(tr.Width * 0.42f, 110), bx = (i % 2 == 0) ? tr.Right - bandW - 10 : tr.X + 10;
                float bandH = tr.Height - 20;
                double[] t = { w.TempL, w.TempC, w.TempR };
                for (int k = 0; k < 3; k++)
                {
                    var rr = new RectangleF(bx + k * bandW / 3, tr.Y + 10, bandW / 3 - 2, bandH);
                    Theme.FillRound(g, Theme.TempColor(t[k], 50, 85, 115), rr, 4);
                    Theme.Draw(g, t[k].ToString("0"), Theme.Num(13, true), Color.Black, rr, ContentAlignment.MiddleCenter);
                }
                float ix = (i % 2 == 0) ? tr.X + 10 : bx + bandW + 10;
                float iw = tr.Width - bandW - 30;
                Theme.Draw(g, names[i] + (w.Flat ? "  FURADO" : ""), Theme.F(12, true), w.Flat ? Theme.Red : Theme.Muted, new RectangleF(ix, tr.Y + 8, iw, 16), ContentAlignment.TopLeft);
                Theme.Draw(g, w.Pressure.ToString("0") + " kPa", Theme.Num(16, true), Theme.Text, new RectangleF(ix, tr.Y + 26, iw, 20), ContentAlignment.TopLeft);
                Theme.Draw(g, (w.Pressure * 0.145038).ToString("0.0") + " psi", Theme.F(11), Theme.Muted, new RectangleF(ix, tr.Y + 46, iw, 14), ContentAlignment.TopLeft);
                float wy = tr.Y + 64;
                if (wy + 40 < tr.Bottom)
                {
                    Theme.Draw(g, "Vida " + (w.Wear * 100).ToString("0") + "%", Theme.F(11), Theme.Muted, new RectangleF(ix, wy, iw, 14), ContentAlignment.TopLeft);
                    Theme.Bar(g, new RectangleF(ix, wy + 16, iw, 6), w.Wear, w.Wear > 0.6 ? Theme.Green : w.Wear > 0.35 ? Theme.Yellow : Theme.Red, false);
                    Theme.Draw(g, "Freio " + w.BrakeTemp.ToString("0") + "°", Theme.F(12, true), Theme.TempColor(w.BrakeTemp, 150, 450, 850),
                               new RectangleF(ix, wy + 26, iw, 16), ContentAlignment.TopLeft);
                }
            }
        }

        void DrawStatus(Graphics g, RectangleF r, Snapshot s)
        {
            var a = Theme.Card(g, r, "Carro, pista e bandeiras");
            float hw = a.Width / 2, y = a.Y;
            Theme.Stat(g, new RectangleF(a.X, y, hw, 44), "Água", s.WaterTemp.ToString("0") + "°C", Theme.TempColor(s.WaterTemp, 60, 90, 110), 20);
            Theme.Stat(g, new RectangleF(a.X + hw, y, hw, 44), "Óleo", s.OilTemp.ToString("0") + "°C", Theme.TempColor(s.OilTemp, 70, 100, 125), 20);
            y += 50;
            double front = s.RearBrakeBias > 0 ? (1 - s.RearBrakeBias) * 100 : 0;
            Theme.Stat(g, new RectangleF(a.X, y, hw, 44), "Balanço de freio (diant.)", front > 0 ? front.ToString("0.0") + "%" : "--", Theme.Text, 20);
            int dmg = 0; foreach (byte b in s.Dents) dmg += b;
            Theme.Stat(g, new RectangleF(a.X + hw, y, hw, 44), "Dano", dmg == 0 ? "nenhum" : (dmg * 100 / 16).ToString("0") + "%", dmg == 0 ? Theme.Green : dmg < 5 ? Theme.Yellow : Theme.Red, 20);
            y += 50;
            Theme.Stat(g, new RectangleF(a.X, y, hw, 44), "Ar / Pista", s.AirTemp.ToString("0") + "° / " + s.TrackTemp.ToString("0") + "°", Theme.Text, 20);
            Theme.Stat(g, new RectangleF(a.X + hw, y, hw, 44), "Chuva / Pista molhada", (s.Raining * 100).ToString("0") + "% / " + (s.Wetness * 100).ToString("0") + "%", s.Raining > 0.05 ? Theme.Cyan : Theme.Text, 20);
            y += 54;

            // bandeira atual
            string flag = "Pista livre"; Color fc = Theme.Green;
            if (s.YellowFlagState == 1) { flag = "AMARELA GERAL"; fc = Theme.Yellow; }
            else if (s.YellowFlagState > 1 && s.YellowFlagState < 7) { flag = "Safety / FCY"; fc = Theme.Yellow; }
            else if (s.Sector >= 0 && s.Sector < 3 && s.SectorFlags[s.Sector] == 1) { flag = "Amarela no setor"; fc = Theme.Yellow; }
            else if (s.Flag == 6) { flag = "Bandeira azul"; fc = Theme.Blue; }
            if (s.InPits) { flag = s.InGarage ? "Na garagem" : "Pit lane"; fc = Theme.Muted; }
            if (y + 30 > a.Bottom + 8) return;
            var fr = new RectangleF(a.X, y, a.Width, Math.Min(34, a.Bottom - y + 6));
            Theme.FillRound(g, Color.FromArgb(40, fc), fr, 6);
            Theme.FillRound(g, fc, new RectangleF(fr.X, fr.Y, 6, fr.Height), 3);
            Theme.Draw(g, flag, Theme.F(14, true), fc, new RectangleF(fr.X + 14, fr.Y, fr.Width - 20, fr.Height), ContentAlignment.MiddleLeft);
            string pen = s.Penalties > 0 ? "Penalidades: " + s.Penalties : "";
            Theme.Draw(g, pen, Theme.F(12, true), Theme.Red, new RectangleF(fr.X, fr.Y, fr.Width - 10, fr.Height), ContentAlignment.MiddleRight);
        }
    }
}
