using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace PilotApp
{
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
        public bool RadarOverlay = true;
        public bool RadarAutoHide = true;
        public int RadarX = -1, RadarY = -1, RadarSize = 0;
        public int RadarOpacity = 90;
        public int RadarRange = 20;
        public bool DeltaOverlay = true;
        public int DeltaX = -1, DeltaY = -1;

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
                File.WriteAllText(FilePath, sb.ToString(), Encoding.UTF8);
            }
            catch (Exception) { }
        }
    }
}
