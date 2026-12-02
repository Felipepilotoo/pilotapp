using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace PilotApp
{
    /// <summary>Prévia do radar, histórico de mensagens e ajustes do spotter.</summary>
    public class SpotterPage : Page
    {
        readonly Panel side;

        public SpotterPage(MainForm m) : base(m)
        {
            var cfg = m.Cfg;
            side = Ui.CardPanel(this, "Ajustes do spotter", 0, 14, 430, 600);
            int x = 18, y = 40, w = 394;
            Action save = () => cfg.Save();

            Ui.Check(side, "Spotter ativado", x, y, w, cfg.SpotterEnabled, v => { cfg.SpotterEnabled = v; save(); }); y += 28;
            Ui.Check(side, "Voz ativada", x, y, w, cfg.VoiceEnabled, v => { cfg.VoiceEnabled = v; save(); }); y += 34;

            Ui.Label(side, "Voz", x, y, w, 12, false, Theme.Muted); y += 20;
            var voices = m.VoiceRef.InstalledVoices();
            Ui.Combo(side, x, y, w, voices, m.VoiceRef.CurrentVoice, v => { cfg.VoiceName = v; m.VoiceRef.ApplyVoice(); save(); }); y += 36;
            Ui.Slider(side, "Volume", x, y, w, 0, 100, cfg.VoiceVolume, v => v + "%", v => { cfg.VoiceVolume = v; save(); }); y += 52;
            Ui.Slider(side, "Velocidade da fala", x, y, w, -3, 8, cfg.VoiceRate, v => (v >= 0 ? "+" : "") + v, v => { cfg.VoiceRate = v; save(); }); y += 52;
            Ui.Slider(side, "Atraso do \"livre\"", x, y, w, 2, 15, (int)Math.Round(cfg.ClearDelay * 10), v => (v / 10.0).ToString("0.0") + " s",
                      v => { cfg.ClearDelay = v / 10.0; save(); }); y += 52;
            Ui.Slider(side, "Comprimento do carro (sobreposição)", x, y, w, 40, 56, (int)Math.Round(cfg.CarLength * 10), v => (v / 10.0).ToString("0.0") + " m",
                      v => { cfg.CarLength = v / 10.0; save(); }); y += 56;

            Ui.Check(side, "Repetir \"ainda aí\" quando continuar lado a lado", x, y, w, cfg.StillThere, v => { cfg.StillThere = v; save(); }); y += 26;
            Ui.Check(side, "Avisar carro mais rápido chegando (multiclasse)", x, y, w, cfg.AlertFasterCars, v => { cfg.AlertFasterCars = v; save(); }); y += 26;
            Ui.Check(side, "Avisar bandeiras (amarela, azul, verde)", x, y, w, cfg.AlertFlags, v => { cfg.AlertFlags = v; save(); }); y += 26;
            Ui.Check(side, "Avisar combustível baixo", x, y, w, cfg.AlertFuel, v => { cfg.AlertFuel = v; save(); }); y += 26;
            Ui.Check(side, "Avisar limitador no pit lane", x, y, w, cfg.AlertPitLimiter, v => { cfg.AlertPitLimiter = v; save(); }); y += 26;
            Ui.Check(side, "Falar o tempo de cada volta", x, y, w, cfg.AnnounceLapTimes, v => { cfg.AnnounceLapTimes = v; save(); }); y += 26;
            Ui.Check(side, "Inverter esquerda/direita (se o radar estiver espelhado)", x, y, w, cfg.InvertSides, v => { cfg.InvertSides = v; save(); }); y += 36;

            Ui.Button(side, "Testar voz", x, y, 120, () =>
            {
                m.VoiceRef.Say(Phrases.CarLeft, true);
                var t = new Timer { Interval = 1600 };
                t.Tick += (s, e) => { t.Stop(); t.Dispose(); m.VoiceRef.Say(Phrases.Clear, true); };
                t.Start();
            }, true);
            side.Height = y + 50;

            Resize += (s, e) => { side.Left = Width - side.Width - 14; side.Height = Math.Min(y + 50, Height - 28); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Setup(g);
            g.Clear(Theme.Bg);
            float m = 14, W = Width - side.Width - 3 * m, H = Height - 2 * m;
            float rh = H * 0.62f;
            var a = Theme.Card(g, new RectangleF(m, m, W, rh), "Radar (prévia do overlay)");
            float size = Math.Min(a.Width * 0.6f, a.Height);
            var rr = new RectangleF(a.X + (a.Width * 0.6f - size) / 2, a.Y + (a.Height - size) / 2, size, size);
            RadarRenderer.Draw(g, rr, Main.SpotterRef, Main.Cfg, false);

            var sp = Main.SpotterRef;
            float ix = a.X + a.Width * 0.62f, iw = a.Width * 0.38f;
            Indicator(g, new RectangleF(ix, a.Y + 4, iw, 52), "ESQUERDA", sp.Left);
            Indicator(g, new RectangleF(ix, a.Y + 64, iw, 52), "DIREITA", sp.Right);
            Theme.Stat(g, new RectangleF(ix, a.Y + 128, iw, 46), "Carro mais próximo", sp.NearestDist < 900 ? sp.NearestDist.ToString("0") + " m" : "--", Theme.Text, 20);
            Theme.DrawWrap(g, "Cores no radar:\nvermelho = lado a lado\namarelo = chegando mais rápido\nciano = outra classe\nlaranja = você",
                       Theme.F(12), Theme.Muted, new RectangleF(ix, a.Y + 180, iw, a.Bottom - a.Y - 180));

            var la = Theme.Card(g, new RectangleF(m, m + rh + m, W, H - rh - m), "Últimas mensagens");
            var log = Main.VoiceRef.Log;
            float y = la.Y;
            for (int i = 0; i < log.Count && y + 20 <= la.Bottom; i++)
            {
                Theme.Draw(g, log[i], Theme.F(14), i == 0 ? Theme.Text : Theme.Muted, new RectangleF(la.X, y, la.Width, 22), ContentAlignment.MiddleLeft);
                y += 22;
            }
            if (log.Count == 0) Theme.Draw(g, "Nada falado ainda.", Theme.F(13), Theme.Muted, la, ContentAlignment.TopLeft);
        }

        static void Indicator(Graphics g, RectangleF r, string label, bool on)
        {
            Theme.FillRound(g, on ? Theme.Red : Theme.Panel2, r, 8);
            Theme.Draw(g, label + (on ? " — CARRO AO LADO" : " — livre"), Theme.F(15, true), on ? Color.White : Theme.Muted, r, ContentAlignment.MiddleCenter);
        }
    }
}
