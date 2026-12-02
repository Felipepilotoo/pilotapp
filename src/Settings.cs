using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace PilotApp
{
    /// <summary>Configuração de um elemento do HUD.</summary>
    public class HudCfg
    {
        public bool On = true;
        public int X = -1, Y = -1;   // -1 = posição padrão
        public int Scale = 100;      // %
    }

    /// <summary>Configurações persistidas em Documentos\PilotApp\config.ini</summary>
    public class Settings
    {
        // Voz / spotter
        public bool VoiceEnabled = true;
        public int VoiceVolume = 100;
        public int VoiceRate = 2;
        public string VoiceName = "";
        public bool UseRecordings = true;   // usar as gravações do usuário quando existirem
        public bool SpotterEnabled = true;
        public bool InvertSides = false;
        public double CarLength = 4.8;
        public double CarWidth = 2.0;
        public double MaxLateral = 7.5;
        public double ClearDelay = 0.45;
        public bool StillThere = true;
        public bool AlertFasterCars = true;
        public bool AlertFlags = true;
        public bool AlertFuel = true;
        public bool AlertPitLimiter = true;
        public bool AnnounceLapTimes = true;

        // Overlays (posições em pixels; -1 = padrão calculado pelo tamanho da tela)
        public bool OverlaysOff = false;   // interruptor geral: esconde todos sem mudar as escolhas individuais
        public bool RadarOverlay = true;
        public bool RadarAutoHide = true;
        public int RadarX = -1, RadarY = -1, RadarSize = 0;
        public int RadarOpacity = 90;
        public int RadarRange = 20;

        // Cada elemento do HUD (troca, volante, marcha, pedais, gráfico, combustível, delta) tem
        // a sua própria configuração; gravada no ini como "hud.<chave>=ligado;x;y;escala".
        readonly Dictionary<string, HudCfg> huds = new Dictionary<string, HudCfg>();

        public HudCfg Hud(string key)
        {
            HudCfg c;
            if (!huds.TryGetValue(key, out c)) { c = new HudCfg(); huds[key] = c; }
            return c;
        }

        public void ResetHudPositions()
        {
            foreach (var c in huds.Values) { c.X = -1; c.Y = -1; c.Scale = 100; }
        }

        // Equipamento (PXN VD4 + aro GT One)
        public double WheelMaxTorqueNm = 4.0;
        public int WheelRotationDeg = 900;

        public static string DataDir
        {
            get
            {
                string d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PilotApp");
                Directory.CreateDirectory(d);
                return d;
            }
        }

        static string FilePath { get { return Path.Combine(DataDir, "config.ini"); } }

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                foreach (string line in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i <= 0 || line.StartsWith("#")) continue;
                    if (line.StartsWith("hud."))
                    {
                        var p = line.Substring(i + 1).Split(';');
                        if (p.Length < 4) continue;
                        try
                        {
                            var c = s.Hud(line.Substring(4, i - 4).Trim());
                            c.On = p[0].Trim() == "1";
                            c.X = int.Parse(p[1], CultureInfo.InvariantCulture);
                            c.Y = int.Parse(p[2], CultureInfo.InvariantCulture);
                            c.Scale = int.Parse(p[3], CultureInfo.InvariantCulture);
                        }
                        catch (Exception) { }
                        continue;
                    }
                    FieldInfo f = typeof(Settings).GetField(line.Substring(0, i).Trim());
                    if (f == null) continue;
                    string v = line.Substring(i + 1).Trim();
                    try
                    {
                        if (f.FieldType == typeof(bool)) f.SetValue(s, v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
                        else if (f.FieldType == typeof(int)) f.SetValue(s, int.Parse(v, CultureInfo.InvariantCulture));
                        else if (f.FieldType == typeof(double)) f.SetValue(s, double.Parse(v, CultureInfo.InvariantCulture));
                        else if (f.FieldType == typeof(string)) f.SetValue(s, v);
                    }
                    catch (Exception) { }
                }
            }
            catch (Exception) { }
            return s;
        }

        public void Save()
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("# PilotApp - configuracoes (pode editar com o app fechado)");
                foreach (FieldInfo f in typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    object v = f.GetValue(this);
                    string sv = v is double ? ((double)v).ToString(CultureInfo.InvariantCulture) :
                                v is bool ? (((bool)v) ? "1" : "0") : Convert.ToString(v, CultureInfo.InvariantCulture);
                    sb.Append(f.Name).Append('=').AppendLine(sv);
                }
                foreach (var kv in huds)
                    sb.Append("hud.").Append(kv.Key).Append('=').Append(kv.Value.On ? "1" : "0").Append(';')
                      .Append(kv.Value.X).Append(';').Append(kv.Value.Y).Append(';').Append(kv.Value.Scale).AppendLine();
                File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
            }
            catch (Exception) { }
        }
    }
}
