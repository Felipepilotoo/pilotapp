using System;
using System.Drawing;
using System.Windows.Forms;

namespace PilotApp
{
    /// <summary>Liga/desliga, tamanho e posição de cada overlay, separadamente.</summary>
    public class OverlaysPage : Page
    {
        Button unlockBtn;
        Label state;

        public OverlaysPage(MainForm m) : base(m)
        {
            var cfg = m.Cfg;
            Action save = () => cfg.Save();

            // ---------- geral + radar ----------
            var gen = Ui.CardPanel(this, "Geral", 14, 14, 430, 620);
            int x = 18, y = 40, w = 394;
            var scr = Screen.PrimaryScreen.Bounds;
            Ui.Label(gen, "Monitor principal: " + scr.Width + " × " + scr.Height + (scr.Width * 9 > scr.Height * 16 + 100 ? "  (ultrawide 21:9)" : ""),
                     x, y, w, 12, false, Theme.Muted); y += 28;
            // interruptor geral
            Ui.Button(gen, "Desativar todos", x, y, 192, () => m.SetOverlaysOff(true));
            Ui.Button(gen, "Ativar todos", x + 202, y, 192, () => m.SetOverlaysOff(false), true);
            y += 38;
            state = Ui.Label(gen, "", x, y, w, 12, true);
            state.Height = 40; y += 46;

            unlockBtn = Ui.Button(gen, "Posicionar overlays", x, y, 200, () =>
            {
                if (cfg.OverlaysOff) m.SetOverlaysOff(false);
                m.OverlaysUnlocked = !m.OverlaysUnlocked;
            }, true);
            Ui.Button(gen, "Restaurar posições", x + 210, y, 184, () =>
            {
                if (MessageBox.Show("Voltar todos os overlays para a posição e o tamanho padrão?", "PilotApp", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                cfg.RadarX = cfg.RadarY = -1; cfg.RadarSize = 0;
                cfg.ResetHudPositions();
                m.ApplyOverlayLayout(); save();
            });
            y += 42;
            var how = Ui.Label(gen, "Clique em \"Posicionar overlays\": todos aparecem com borda laranja. Arraste cada um para onde quiser " +
                                    "e clique em \"Concluir posicionamento\". As posições ficam salvas.", x, y, w, 12, false, Theme.Muted);
            how.Height = 52; y += 58;
            Ui.Slider(gen, "Opacidade de todos os overlays", x, y, w, 30, 100, cfg.RadarOpacity, v => v + "%", v => { cfg.RadarOpacity = v; save(); }); y += 62;

            Ui.Label(gen, "RADAR DO SPOTTER", x, y, w, 12, true, Theme.Muted); y += 24;
            Ui.Check(gen, "Mostrar radar", x, y, w, cfg.RadarOverlay, v => { cfg.RadarOverlay = v; save(); }); y += 26;
            Ui.Check(gen, "Esconder quando não houver carros perto", x, y, w, cfg.RadarAutoHide, v => { cfg.RadarAutoHide = v; save(); }); y += 32;
            Ui.Slider(gen, "Tamanho do radar", x, y, w, 160, 520, cfg.RadarSize > 0 ? cfg.RadarSize : m.DefaultRadarSize(),
                      v => v + " px", v => { cfg.RadarSize = v; m.ApplyOverlayLayout(); save(); }); y += 54;
            Ui.Slider(gen, "Alcance do radar (até onde você vê os carros)", x, y, w, 10, 100, cfg.RadarRange, v => v + " m", v => { cfg.RadarRange = v; save(); }); y += 60;
            var tip = Ui.Label(gen, "Para os overlays aparecerem sobre o jogo, use no LMU o modo de exibição \"Sem bordas\" (Borderless). " +
                                    "Eles não recebem cliques, então não atrapalham o jogo.", x, y, w, 12, false, Theme.Muted);
            tip.Height = 54;

            // ---------- elementos do HUD ----------
            var list = Ui.CardPanel(this, "Elementos do HUD (cada um é um overlay separado)", 458, 14, 700, 620);
            y = 40;
            foreach (var def in Huds.All)
            {
                var c = cfg.Hud(def.Key);
                var d = def;
                Ui.Check(list, def.Name, 18, y + 4, 300, c.On, v => { cfg.Hud(d.Key).On = v; save(); });
                Ui.Label(list, def.Description, 38, y + 28, 300, 11, false, Theme.Muted);
                Ui.Slider(list, "Tamanho", 340, y, 340, 40, 200, c.Scale, v => v + "%",
                          v => { cfg.Hud(d.Key).Scale = v; m.ApplyOverlayLayout(); save(); });
                y += 76;
            }
            Resize += (s, e) =>
            {
                gen.Height = list.Height = Math.Max(300, Height - 28);
                list.Width = Math.Max(500, Width - list.Left - 14);
            };
        }

        public override void Tick()
        {
            bool off = Main.Cfg.OverlaysOff;
            string t = off ? "● Todos os overlays estão DESLIGADOS." : "● Overlays ligados (cada um conforme a lista ao lado).";
            t += "\nAtalho em qualquer aplicativo: Ctrl+Shift+O" + (Main.HotkeyOk ? "" : " (indisponível: outro programa já usa)");
            if (state.Text != t) { state.Text = t; state.ForeColor = off ? Theme.Muted : Theme.Green; }
            string u = Main.OverlaysUnlocked ? "Concluir posicionamento" : "Posicionar overlays";
            if (unlockBtn.Text != u) unlockBtn.Text = u;
        }
    }
}
