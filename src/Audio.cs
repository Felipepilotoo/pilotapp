using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace PilotApp
{
    /// <summary>Acesso ao MCI do Windows (winmm): toca e grava áudio sem bibliotecas extras.</summary>
    static class Mci
    {
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        static extern int mciSendString(string command, StringBuilder ret, int retLen, IntPtr callback);
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        static extern bool mciGetErrorString(int error, StringBuilder buffer, int len);

        public static int Send(string cmd) { return mciSendString(cmd, null, 0, IntPtr.Zero); }

        public static string Query(string cmd)
        {
            var sb = new StringBuilder(256);
            return mciSendString(cmd, sb, sb.Capacity, IntPtr.Zero) == 0 ? sb.ToString() : null;
        }

        public static string Error(int code)
        {
            var sb = new StringBuilder(256);
            mciGetErrorString(code, sb, sb.Capacity);
            return sb.Length > 0 ? sb.ToString() : "erro MCI " + code;
        }
    }

    /// <summary>Toca um arquivo .wav ou .mp3 (um por vez).</summary>
    public static class ClipPlayer
    {
        const string Alias = "pilotclip";

        /// <summary>Retorna a duração em ms, ou -1 se não conseguiu tocar.</summary>
        public static int Play(string path, int volume)
        {
            Mci.Send("close " + Alias);
            if (Mci.Send("open \"" + path + "\" type mpegvideo alias " + Alias) != 0) return -1;
            Mci.Send("setaudio " + Alias + " volume to " + Math.Max(0, Math.Min(1000, volume * 10)));
            string len = Mci.Query("status " + Alias + " length");
            if (Mci.Send("play " + Alias) != 0) { Mci.Send("close " + Alias); return -1; }
            int ms;
            return int.TryParse(len, out ms) && ms > 0 ? ms : 1500;
        }

        public static void Stop()
        {
            Mci.Send("stop " + Alias);
            Mci.Send("close " + Alias);
        }
    }

    /// <summary>Grava do microfone padrão do Windows em WAV 16 bits mono.</summary>
    public static class Recorder
    {
        const string Alias = "pilotrec";
        public static bool Recording { get; private set; }

        /// <summary>Retorna null se começou, ou a mensagem de erro.</summary>
        public static string Start()
        {
            Mci.Send("close " + Alias);
            int r = Mci.Send("open new type waveaudio alias " + Alias);
            if (r != 0) return Mci.Error(r);
            Mci.Send("set " + Alias + " bitspersample 16 channels 1 samplespersec 44100 bytespersec 88200 alignment 2");
            r = Mci.Send("record " + Alias);
            if (r != 0) { Mci.Send("close " + Alias); return Mci.Error(r); }
            Recording = true;
            return null;
        }

        /// <summary>Para e salva em <paramref name="path"/>, cortando o silêncio. Retorna null se deu certo.</summary>
        public static string Stop(string path)
        {
            if (!Recording) return "Não estava gravando.";
            Recording = false;
            Mci.Send("stop " + Alias);
            if (File.Exists(path)) File.Delete(path);
            int r = Mci.Send("save " + Alias + " \"" + path + "\"");
            Mci.Send("close " + Alias);
            if (r != 0) return Mci.Error(r);
            try { return Wav.TrimAndNormalize(path) ? null : "Não deu para ouvir nada na gravação. Confira o microfone padrão do Windows."; }
            catch (Exception ex) { return "Falha ao processar o áudio: " + ex.Message; }
        }

        public static void Cancel()
        {
            if (!Recording) return;
            Recording = false;
            Mci.Send("stop " + Alias);
            Mci.Send("close " + Alias);
        }
    }

    /// <summary>Tratamento simples de WAV PCM 16 bits.</summary>
    public static class Wav
    {
        /// <summary>
        /// Corta o silêncio do começo e do fim (para o aviso sair na hora) e ajusta o volume.
        /// Retorna false se a gravação estiver vazia ou muda.
        /// </summary>
        public static bool TrimAndNormalize(string path)
        {
            byte[] b = File.ReadAllBytes(path);
            if (b.Length < 44 || Encoding.ASCII.GetString(b, 0, 4) != "RIFF" || Encoding.ASCII.GetString(b, 8, 4) != "WAVE") return true;
            int pos = 12, channels = 0, rate = 0, bits = 0, dataOff = -1, dataLen = 0, format = 0;
            while (pos + 8 <= b.Length)
            {
                string id = Encoding.ASCII.GetString(b, pos, 4);
                int size = BitConverter.ToInt32(b, pos + 4);
                if (id == "fmt ")
                {
                    format = BitConverter.ToInt16(b, pos + 8);
                    channels = BitConverter.ToInt16(b, pos + 10);
                    rate = BitConverter.ToInt32(b, pos + 12);
                    bits = BitConverter.ToInt16(b, pos + 22);
                }
                else if (id == "data")
                {
                    dataOff = pos + 8;
                    dataLen = Math.Min(size, b.Length - dataOff);
                    break;
                }
                pos += 8 + size + (size & 1);
            }
            if (format != 1 || bits != 16 || dataOff < 0 || channels < 1) return true; // formato desconhecido: deixa como está

            int frame = 2 * channels;
            int frames = dataLen / frame;
            if (frames == 0) return false;

            int peak = 0;
            for (int i = 0; i < frames * channels; i++)
            {
                int v = Math.Abs((int)BitConverter.ToInt16(b, dataOff + i * 2));
                if (v > peak) peak = v;
            }
            if (peak < 400) return false; // praticamente silêncio

            int threshold = Math.Max(300, peak / 12);
            int first = -1, last = -1;
            for (int f = 0; f < frames; f++)
            {
                for (int c = 0; c < channels; c++)
                {
                    int v = Math.Abs((int)BitConverter.ToInt16(b, dataOff + f * frame + c * 2));
                    if (v >= threshold) { if (first < 0) first = f; last = f; }
                }
            }
            if (first < 0) return false;
            int start = Math.Max(0, first - rate * 40 / 1000);
            int end = Math.Min(frames, last + rate * 150 / 1000);
            int count = end - start;

            double gain = Math.Min(4.0, 29000.0 / peak);
            var outData = new byte[count * frame];
            int fade = Math.Min(count / 4, rate * 8 / 1000);
            for (int f = 0; f < count; f++)
            {
                double env = 1;
                if (f < fade) env = (double)f / fade;
                else if (f > count - fade) env = (double)(count - f) / fade;
                for (int c = 0; c < channels; c++)
                {
                    int src = dataOff + (start + f) * frame + c * 2;
                    double v = BitConverter.ToInt16(b, src) * gain * env;
                    short s = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, v));
                    outData[f * frame + c * 2] = (byte)(s & 0xff);
                    outData[f * frame + c * 2 + 1] = (byte)((s >> 8) & 0xff);
                }
            }
            Write(path, outData, channels, rate);
            return true;
        }

        static void Write(string path, byte[] data, int channels, int rate)
        {
            using (var w = new BinaryWriter(File.Create(path)))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + data.Length);
                w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16);
                w.Write((short)1);
                w.Write((short)channels);
                w.Write(rate);
                w.Write(rate * channels * 2);
                w.Write((short)(channels * 2));
                w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write(data.Length);
                w.Write(data);
            }
        }
    }
}
