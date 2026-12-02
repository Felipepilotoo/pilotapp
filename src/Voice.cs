using System;
using System.Collections.Generic;
using System.Speech.Synthesis;

namespace PilotApp
{
    /// <summary>Voz do spotter (Windows SAPI, de preferência a voz pt-BR "Maria").</summary>
    public class Voice : IDisposable
    {
        readonly Settings cfg;
        SpeechSynthesizer synth;
        public bool Available { get; private set; }
        public string CurrentVoice = "";
        public readonly List<string> Log = new List<string>();

        public Voice(Settings cfg)
        {
            this.cfg = cfg;
            try
            {
                synth = new SpeechSynthesizer();
                synth.SetOutputToDefaultAudioDevice();
                ApplyVoice();
                Available = true;
            }
            catch (Exception)
            {
                Available = false;
            }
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

        /// <param name="urgent">Mensagens do spotter interrompem o que estiver sendo falado.</param>
        public void Say(string text, bool urgent)
        {
            Log.Insert(0, DateTime.Now.ToString("HH:mm:ss") + "  " + text);
            if (Log.Count > 40) Log.RemoveAt(Log.Count - 1);
            if (!Available || !cfg.VoiceEnabled) return;
            try
            {
                synth.Volume = Math.Max(0, Math.Min(100, cfg.VoiceVolume));
                synth.Rate = Math.Max(-10, Math.Min(10, cfg.VoiceRate));
                if (urgent) synth.SpeakAsyncCancelAll();
                synth.SpeakAsync(text);
            }
            catch (Exception) { }
        }

        public void Dispose()
        {
            if (synth != null) { try { synth.SpeakAsyncCancelAll(); synth.Dispose(); } catch (Exception) { } synth = null; }
        }
    }
}
