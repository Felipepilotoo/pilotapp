using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace PilotApp
{
    /// <summary>Gravar a sua própria voz (ou a de quem você quiser) para cada frase do spotter.</summary>
    public class VoicesPage : Page
    {
        class Row
        {
            public Phrase Phrase;
            public Label Status;
            public Button Rec, Play, Import, Delete;
        }

        readonly Panel top, list;
        readonly Label counter;
        readonly List<Row> rows = new List<Row>();
        readonly Timer autoStop = new Timer { Interval = 8000 };
        Row recording;

        public VoicesPage(MainForm m) : base(m)
        {
            var cfg = m.Cfg;

            top = Ui.CardPanel(this, "Vozes gravadas", 14, 14, 900, 132);
            Ui.Check(top, "Usar as minhas gravações (frases sem gravação continuam na voz do Windows)", 18, 38, 640,
                     cfg.UseRecordings, v => { cfg.UseRecordings = v; cfg.Save(); });
            var tip = Ui.Label(top, "Clique em Gravar, fale a frase e clique em Parar. O silêncio do começo e do fim é cortado e o volume " +
                                    "é ajustado sozinho, então o aviso sai na hora. Usa o microfone padrão do Windows. Fale curto e direto, " +
                                    "como um spotter. Tempos de volta e diferenças (ex.: \"mais 0,4\") têm números e continuam na voz do Windows.",
                               18, 66, 860, 12, false, Theme.Muted);
            tip.Height = 54;
            counter = Ui.Label(top, "", 660, 40, 220, 12, true, Theme.Accent);
            counter.TextAlign = ContentAlignment.TopRight;

            list = new Panel { Left = 14, Top = 160, AutoScroll = true, BackColor = Theme.Bg };
            Controls.Add(list);

            var openDir = Ui.Button(this, "Abrir pasta de vozes", 0, 14, 190, () =>
            {
                try { Process.Start("explorer.exe", Voice.VoicesDir); } catch (Exception) { }
            });

            int y = 0;
            string group = null;
            foreach (var p in Phrases.All)
            {
                if (p.Group != group)
                {
                    group = p.Group;
                    Ui.Label(list, group.ToUpperInvariant(), 4, y + (y == 0 ? 0 : 10), 400, 12, true, Theme.Muted);
                    y += y == 0 ? 26 : 36;
                }
                rows.Add(MakeRow(p, y));
                y += 46;
            }

            autoStop.Tick += (s, e) => { if (recording != null) StopRecording(); };

            Resize += (s, e) =>
            {
                top.Width = Width - 28 - 204;
                tip.Width = top.Width - 36;
                counter.Left = top.Width - 18 - counter.Width;
                openDir.Left = Width - 14 - openDir.Width;
                list.Width = Width - 28;
                list.Height = Height - list.Top - 14;
            };
            UpdateAll();
        }

        Row MakeRow(Phrase p, int y)
        {
            var r = new Row { Phrase = p };
            var panel = new CardBox(null) { Left = 0, Top = y, Width = 1080, Height = 40 };
            list.Controls.Add(panel);
            var text = Ui.Label(panel, "“" + p.Text + "”", 14, 9, 400, 14);
            r.Status = Ui.Label(panel, "", 420, 11, 170, 12, true);
            r.Rec = Ui.Button(panel, "● Gravar", 600, 4, 110, () => ToggleRecord(r), true);
            r.Play = Ui.Button(panel, "▶ Ouvir", 718, 4, 100, () => Main.VoiceRef.Preview(r.Phrase));
            r.Import = Ui.Button(panel, "Importar…", 826, 4, 110, () => ImportFile(r));
            r.Delete = Ui.Button(panel, "Apagar", 944, 4, 100, () => DeleteClip(r));
            text.Height = 24;
            return r;
        }

        void UpdateAll()
        {
            int n = 0;
            foreach (var r in rows) { if (UpdateRow(r)) n++; }
            counter.Text = n + " de " + rows.Count + " frases gravadas";
        }

        bool UpdateRow(Row r)
        {
            bool has = Voice.ClipPath(r.Phrase.Key) != null;
            bool isRec = recording == r;
            r.Status.Text = isRec ? "● GRAVANDO…" : has ? "✓ sua gravação" : "voz do Windows";
            r.Status.ForeColor = isRec ? Theme.Red : has ? Theme.Green : Theme.Muted;
            r.Rec.Text = isRec ? "■ Parar" : "● Gravar";
            r.Rec.BackColor = isRec ? Theme.Red : Theme.Accent;
            r.Rec.FlatAppearance.BorderColor = r.Rec.BackColor;
            r.Delete.Enabled = has && !isRec;
            r.Rec.Enabled = recording == null || isRec;
            r.Import.Enabled = recording == null;
            return has;
        }

        string TempPath { get { return Path.Combine(Voice.VoicesDir, "_gravando.wav"); } }

        void ToggleRecord(Row r)
        {
            if (recording == r) { StopRecording(); return; }
            if (recording != null) return;
            Main.VoiceRef.StopAll();
            string err = Recorder.Start();
            if (err != null)
            {
                MessageBox.Show("Não foi possível gravar: " + err + "\n\nConfira se há um microfone ligado e se o Windows permite " +
                                "que aplicativos da área de trabalho usem o microfone (Configurações > Privacidade > Microfone).", "PilotApp");
                return;
            }
            recording = r;
            autoStop.Start();
            foreach (var x in rows) UpdateRow(x);
        }

        void StopRecording()
        {
            autoStop.Stop();
            var r = recording;
            recording = null;
            string err = Recorder.Stop(TempPath);
            if (err == null)
            {
                RemoveClips(r.Phrase.Key);
                File.Move(TempPath, Path.Combine(Voice.VoicesDir, r.Phrase.Key + ".wav"));
                Main.VoiceRef.Preview(r.Phrase); // toca o resultado
            }
            else
            {
                try { if (File.Exists(TempPath)) File.Delete(TempPath); } catch (Exception) { }
                MessageBox.Show(err, "PilotApp");
            }
            UpdateAll();
        }

        void ImportFile(Row r)
        {
            using (var dlg = new OpenFileDialog { Filter = "Áudio (*.wav;*.mp3)|*.wav;*.mp3", Title = "Áudio para: " + r.Phrase.Text })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    string ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
                    RemoveClips(r.Phrase.Key);
                    string dest = Path.Combine(Voice.VoicesDir, r.Phrase.Key + ext);
                    File.Copy(dlg.FileName, dest, true);
                    if (ext == ".wav") { try { Wav.TrimAndNormalize(dest); } catch (Exception) { } }
                    Main.VoiceRef.Preview(r.Phrase);
                }
                catch (Exception ex) { MessageBox.Show("Não foi possível importar: " + ex.Message, "PilotApp"); }
            }
            UpdateAll();
        }

        void DeleteClip(Row r)
        {
            if (MessageBox.Show("Apagar a gravação de \"" + r.Phrase.Text + "\"?\nA frase volta a usar a voz do Windows.", "PilotApp",
                                MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            RemoveClips(r.Phrase.Key);
            UpdateAll();
        }

        void RemoveClips(string key)
        {
            ClipPlayer.Stop(); // libera o arquivo se estiver tocando
            foreach (var ext in Voice.Extensions)
            {
                string p = Path.Combine(Voice.VoicesDir, key + ext);
                if (File.Exists(p)) File.Delete(p);
            }
        }

        public override void Tick() { } // nada animado; não precisa redesenhar a cada quadro
    }
}
