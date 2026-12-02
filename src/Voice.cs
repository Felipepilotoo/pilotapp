using System;
using System.Collections.Generic;
using System.IO;
using System.Speech.Synthesis;

namespace PilotApp
{
    /// <summary>
    /// Fala do spotter. Para cada frase, toca a gravação do usuário (se existir em
    /// Documentos\PilotApp\vozes) ou usa a voz do Windows (de preferência a pt-BR "Maria").
    /// Mensagens urgentes interrompem o que estiver tocando; as outras entram numa fila.
    /// </summary>
    public class Voice : IDisposable
    {
        class Item { public string Key, Text; public int Queued; }

        readonly Settings cfg;
        SpeechSynthesizer synth;
        readonly Queue<Item> queue = new Queue<Item>();
        int clipEnd;           // Environment.TickCount em que a gravação atual termina
        bool ttsBusy;
        public bool Available { get; private set; }
        public string CurrentVoice = "";
        public readonly List<string> Log = new List<string>();
        public static readonly string[] Extensions = { ".wav", ".mp3" };

        public Voice(Settings cfg)
        {
            this.cfg = cfg;
            try
            {
                synth = new SpeechSynthesizer();
                synth.SetOutputToDefaultAudioDevice();
                synth.SpeakCompleted += (s, e) => ttsBusy = false;
                ApplyVoice();
                Available = true;
            }
            catch (Exception)
            {
                Available = false;
            }
        }

        public static string VoicesDir
        {
            get { string d = Path.Combine(Settings.DataDir, "vozes"); Directory.CreateDirectory(d); return d; }
        }

        /// <summary>Caminho da gravação da frase, ou null se não houver.</summary>
        public static string ClipPath(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            foreach (var ext in Extensions)
            {
                string p = Path.Combine(VoicesDir, key + ext);
                if (File.Exists(p)) return p;
            }
            return null;
        }

        public List<string> InstalledVoices()
        {
            var list = new List<string>();
            if (synth == null) return list;
            try
            {
                foreach (InstalledVoice v in synth.GetInstalledVoices())
                    if (v.Enabled) list.Add(v.VoiceInfo.Name);
            }
            catch (Exception) { }
            return list;
        }

        public void ApplyVoice()
        {
            if (synth == null) return;
            try
            {
                string chosen = null;
                var voices = synth.GetInstalledVoices();
                if (!string.IsNullOrEmpty(cfg.VoiceName))
                    foreach (var v in voices) if (v.Enabled && v.VoiceInfo.Name == cfg.VoiceName) chosen = v.VoiceInfo.Name;
                if (chosen == null)
                    foreach (var v in voices) if (v.Enabled && v.VoiceInfo.Culture.Name.Equals("pt-BR", StringComparison.OrdinalIgnoreCase)) { chosen = v.VoiceInfo.Name; break; }
                if (chosen == null)
                    foreach (var v in voices) if (v.Enabled && v.VoiceInfo.Culture.Name.StartsWith("pt", StringComparison.OrdinalIgnoreCase)) { chosen = v.VoiceInfo.Name; break; }
                if (chosen != null) synth.SelectVoice(chosen);
                CurrentVoice = synth.Voice.Name;
            }
            catch (Exception) { }
        }

        public void Say(Phrase p, bool urgent) { Say(p.Key, p.Text, urgent); }

        /// <summary>Texto livre (números, tempos de volta): sempre na voz do Windows.</summary>
        public void SayText(string text, bool urgent) { Say(null, text, urgent); }

        /// <summary>Várias partes em sequência (ex.: "Recorde pessoal!" + tempo da volta).</summary>
        public void SaySequence(IList<KeyValuePair<string, string>> parts)
        {
            if (parts.Count == 0) return;
            var texts = new List<string>();
            foreach (var p in parts) texts.Add(p.Value);
            AddLog(string.Join(". ", texts));
            if (!cfg.VoiceEnabled) return;
            foreach (var p in parts) queue.Enqueue(new Item { Key = p.Key, Text = p.Value, Queued = Environment.TickCount });
            Pump();
        }

        void Say(string key, string text, bool urgent)
        {
            AddLog(text);
            if (!cfg.VoiceEnabled) return;
            if (urgent) StopAll();
            queue.Enqueue(new Item { Key = key, Text = text, Queued = Environment.TickCount });
            Pump();
        }

        /// <summary>Toca uma frase agora (botão "Ouvir"), ignorando se a voz está desligada.</summary>
        public void Preview(Phrase p)
        {
            StopAll();
            Play(new Item { Key = p.Key, Text = p.Text }, true);
        }

        void AddLog(string text)
        {
            Log.Insert(0, DateTime.Now.ToString("HH:mm:ss") + "  " + text);
            if (Log.Count > 40) Log.RemoveAt(Log.Count - 1);
        }

        bool Busy { get { return ttsBusy || Environment.TickCount - clipEnd < 0; } }

        /// <summary>Chamado pelo laço principal: toca o próximo da fila quando o anterior termina.</summary>
        public void Pump()
        {
            while (!Busy && queue.Count > 0)
            {
                var it = queue.Dequeue();
                if (Environment.TickCount - it.Queued > 6000) continue; // aviso velho perdeu o sentido
                Play(it, false);
            }
        }

        void Play(Item it, bool forceRecording)
        {
            string clip = (cfg.UseRecordings || forceRecording) ? ClipPath(it.Key) : null;
            if (clip != null)
            {
                int ms = ClipPlayer.Play(clip, cfg.VoiceVolume);
                if (ms > 0) { clipEnd = Environment.TickCount + ms + 60; return; }
            }
            if (!Available) return;
            try
            {
                synth.Volume = Math.Max(0, Math.Min(100, cfg.VoiceVolume));
                synth.Rate = Math.Max(-10, Math.Min(10, cfg.VoiceRate));
                ttsBusy = true;
                synth.SpeakAsync(it.Text);
            }
            catch (Exception) { ttsBusy = false; }
        }

        public void StopAll()
        {
            queue.Clear();
            ClipPlayer.Stop();
            clipEnd = Environment.TickCount;
            if (synth != null) { try { synth.SpeakAsyncCancelAll(); } catch (Exception) { } }
            ttsBusy = false;
        }

        public void Dispose()
        {
            ClipPlayer.Stop();
            if (synth != null) { try { synth.SpeakAsyncCancelAll(); synth.Dispose(); } catch (Exception) { } synth = null; }
        }
    }
}
