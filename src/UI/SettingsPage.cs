using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace PilotApp
{
    /// <summary>Equipamento (PXN VD4 / GT One), overlays (Acer Agon 34") e conexão com o LMU.</summary>
    public class SettingsPage : Page
    {
        Label pluginMsg, sharedMsg, rangeTip;
        Button enableBtn, unlockBtn;

        public SettingsPage(MainForm m) : base(m)
        {
            var cfg = m.Cfg;
            Action save = () => cfg.Save();

            // ---------- conexão ----------
            var con = Ui.CardPanel(this, "Conexão com o Le Mans Ultimate", 14, 14, 560, 250);
            pluginMsg = Ui.Label(con, "", 18, 40, 524, 13);
            pluginMsg.Height = 64;
            sharedMsg = Ui.Label(con, "", 18, 110, 524, 12, false, Theme.Muted);
            sharedMsg.Height = 60;
            Ui.Button(con, "Verificar de novo", 18, 196, 160, CheckPlugin);
            enableBtn = Ui.Button(con, "Ativar plugin", 188, 196, 140, () =>
            {
                if (Process.GetProcessesByName("Le Mans Ultimate").Length > 0)
                {
                    MessageBox.Show("Feche o Le Mans Ultimate antes de ativar o plugin.", "PilotApp");
                    return;
                }
                string r;
                try { r = LmuInstall.Enable(); } catch (Exception ex) { r = "Erro: " + ex.Message; }
                MessageBox.Show(r, "PilotApp");
                CheckPlugin();
            }, true);
            Ui.Button(con, "Abrir LEIA-ME", 338, 196, 140, () =>
            {
                string f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "LEIA-ME.md");
                try { Process.Start("notepad.exe", "\"" + f + "\""); } catch (Exception) { }
            });

            // ---------- volante ----------
            var wheel = Ui.CardPanel(this, "Volante — PXN VD4 + aro GT One", 14, 278, 560, 270);
            int x = 18, y = 40, w = 524;
            Ui.Slider(wheel, "Torque máximo da base (VD4 = 4,0 Nm)", x, y, w, 20, 120, (int)Math.Round(cfg.WheelMaxTorqueNm * 10),
                      v => (v / 10.0).ToString("0.0") + " Nm", v => { cfg.WheelMaxTorqueNm = v / 10.0; save(); }); y += 56;
            Ui.Slider(wheel, "Rotação configurada no software da PXN", x, y, w, 180, 1440, cfg.WheelRotationDeg,
                      v => v + "°", v => { cfg.WheelRotationDeg = v; save(); }); y += 56;
            rangeTip = Ui.Label(wheel, "", x, y, w, 12, false, Theme.Muted);
            rangeTip.Height = 110;

            // ---------- overlays ----------
            var ov = Ui.CardPanel(this, "Overlays na tela do jogo", 588, 14, 520, 420);
            x = 18; y = 40; w = 484;
            var scr = Screen.PrimaryScreen.Bounds;
            Ui.Label(ov, "Monitor principal: " + scr.Width + " × " + scr.Height + (scr.Width * 9 > scr.Height * 16 + 100 ? "  (ultrawide 21:9)" : ""), x, y, w, 12, false, Theme.Muted); y += 26;
            Ui.Check(ov, "Radar do spotter", x, y, w, cfg.RadarOverlay, v => { cfg.RadarOverlay = v; save(); }); y += 26;
            Ui.Check(ov, "Esconder o radar quando não houver carros perto", x, y, w, cfg.RadarAutoHide, v => { cfg.RadarAutoHide = v; save(); }); y += 26;
            Ui.Check(ov, "HUD de delta / combustível", x, y, w, cfg.DeltaOverlay, v => { cfg.DeltaOverlay = v; save(); }); y += 34;
            Ui.Slider(ov, "Tamanho do radar", x, y, w, 160, 520, cfg.RadarSize > 0 ? cfg.RadarSize : m.DefaultRadarSize(),
                      v => v + " px", v => { cfg.RadarSize = v; m.ApplyOverlayLayout(); save(); }); y += 54;
            Ui.Slider(ov, "Alcance do radar", x, y, w, 10, 40, cfg.RadarRange, v => v + " m", v => { cfg.RadarRange = v; save(); }); y += 54;
            Ui.Slider(ov, "Opacidade", x, y, w, 30, 100, cfg.RadarOpacity, v => v + "%", v => { cfg.RadarOpacity = v; save(); }); y += 58;
            unlockBtn = Ui.Button(ov, "Posicionar overlays", x, y, 190, () =>
            {
                m.OverlaysUnlocked = !m.OverlaysUnlocked;
                unlockBtn.Text = m.OverlaysUnlocked ? "Concluir posicionamento" : "Posicionar overlays";
            }, true);
            Ui.Button(ov, "Restaurar posições", x + 200, y, 170, () =>
            {
                cfg.RadarX = cfg.RadarY = cfg.DeltaX = cfg.DeltaY = -1; cfg.RadarSize = 0;
                m.ApplyOverlayLayout(); save();
            });
            y += 42;
            var tip = Ui.Label(ov, "Para os overlays aparecerem sobre o jogo, use no LMU o modo de exibição \"Sem bordas\" (Borderless). " +
                                   "Os overlays não recebem cliques, então não atrapalham o jogo.", x, y, w, 12, false, Theme.Muted);
            tip.Height = 54;

            var fold = Ui.CardPanel(this, "Dados", 588, 448, 520, 100);
            Ui.Label(fold, Settings.DataDir, 18, 38, 484, 12, false, Theme.Muted);
            Ui.Button(fold, "Abrir pasta", 18, 60, 140, () => { try { Process.Start("explorer.exe", Settings.DataDir); } catch (Exception) { } });

            CheckPlugin();
        }

        void CheckPlugin()
        {
            bool ok, canEnable;
            string msg;
            try { msg = LmuInstall.Check(out ok, out canEnable); }
            catch (Exception ex) { msg = "Não foi possível verificar: " + ex.Message; ok = false; canEnable = false; }
            pluginMsg.Text = msg;
            pluginMsg.ForeColor = ok ? Theme.Green : Theme.Yellow;
            enableBtn.Visible = canEnable;
        }

        public override void Tick()
        {
            var s = Main.Snap;
            var sms = Main.SharedSource;
            string warn = sms != null && sms.LayoutWarning != null ? "\n⚠ " + sms.LayoutWarning : "";
            Set(sharedMsg, "Status: " + Main.Source.Status + warn);
            double game = s.SteeringRangeDeg;
            var cfg = Main.Cfg;
            string tip;
            if (s.Valid && game > 1)
            {
                double diff = Math.Abs(game - cfg.WheelRotationDeg);
                tip = "Rotação do volante no carro atual (jogo): " + game.ToString("0") + "°.\n" +
                    (diff < 10 ? "Está igual à rotação da sua VD4 — ótimo." :
                     "Na PXN deixe " + cfg.WheelRotationDeg + "° e no LMU use a rotação automática por carro (\"steering lock\" do carro) " +
                     "para o volante físico girar igual ao do carro.") +
                    "\nPico de torque na coluna nesta sessão: " + Main.EngineRef.TorquePeakSession.ToString("0.0") + " Nm.";
            }
            else
                tip = "Entre na pista para ver a rotação do volante do carro atual.\n" +
                      "Dica VD4: rotação 900° na PXN e rotação automática por carro no LMU; ajuste a força do FFB no jogo " +
                      "para o indicador de torque raramente ficar vermelho (evita clipping).";
            Set(rangeTip, tip);
        }

        static void Set(Label l, string text) { if (l.Text != text) l.Text = text; }
    }
}
