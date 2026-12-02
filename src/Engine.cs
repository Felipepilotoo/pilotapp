using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace PilotApp
{
    public class LapRecord
    {
        public int Number;
        public double Time, S1, S2, S3, FuelUsed;
        public double TcSec, AbsSec; // tempo com TC / ABS atuando na volta
        public bool Valid, Pit, PersonalBest, SessionBest;
        public string Session = "";
        public DateTime When = DateTime.Now;
    }

    public class TracePoint
    {
        public float Dist, Time, Speed, Throttle, Brake, Steer;
        public int Gear;
    }

    /// <summary>Processa a telemetria do SEU carro: voltas, setores, delta, combustível, históricos.</summary>
    public class Engine
    {
        public const int HistLen = 1200; // ~20 s a 60 Hz

        public string ComboKey = "";
        public readonly List<LapRecord> Laps = new List<LapRecord>();
        public List<TracePoint> CurrentTrace = new List<TracePoint>();
        public List<TracePoint> LastTrace, BestTrace;
        public double PersonalBest = -1, SessionBest = -1;
        public double BestS1 = -1, BestS2 = -1, BestS3 = -1;
        public double DistEst, TimeIntoLap, Delta = double.NaN;
        public readonly List<double> FuelPerLap = new List<double>();
        public double FuelThisLap, FuelLastLap;
        public double FuelAvg, FuelLapsLeft = -1, FuelToEnd = double.NaN, LapsToEnd = -1, AvgLap = -1, TimeLeft = -1;
        public int StintLaps;
        public double TorquePeakLap, TorquePeakSession;

        public readonly float[] HThr = new float[HistLen], HBrk = new float[HistLen], HSteer = new float[HistLen],
                                HSpeed = new float[HistLen], HTorque = new float[HistLen];
        public int HPos, HCount;

        // ---- auxílios: controle de tração (TC) e ABS ----
        public const byte AidTc = 1, AidAbs = 2;
        public readonly byte[] HAid = new byte[HistLen]; // por amostra: bit 1 = TC, bit 2 = ABS
        public bool TcActive, AbsActive;
        public double TcLap, AbsLap;                     // segundos de atuação nesta volta
        double clock, tcHold, absHold, lastGearChange = -10, prevBrake;
        int lastGear = int.MinValue;
        readonly double[] prevPress = new double[4];

        public event Action<LapRecord> LapCompleted;
        /// <summary>false no modo demonstração: nada é gravado em disco.</summary>
        public bool Persist = true;

        int lastTotalLaps = -1, lastTelLap = int.MinValue, lastSession = -1;
        double fuelAtLapStart = -1, lastScoringDist = -1;
        bool lapHadPit;

        static string Sanitize(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s) sb.Append(char.IsLetterOrDigit(c) ? c : '_');
            return sb.ToString();
        }

        public void Update(Snapshot s, double dt)
        {
            if (!s.Valid) return;

            string key = Sanitize(s.TrackName) + "__" + Sanitize(s.VehicleClass + "_" + s.VehicleName);
            if (key != ComboKey)
            {
                ComboKey = key;
                Laps.Clear(); FuelPerLap.Clear();
                SessionBest = -1; BestS1 = BestS2 = BestS3 = -1;
                LastTrace = null; CurrentTrace = new List<TracePoint>();
                lastTotalLaps = -1; lastTelLap = int.MinValue;
                TorquePeakSession = 0;
                LoadBest();
            }
            if (s.Session != lastSession)
            {
                lastSession = s.Session;
                lastTotalLaps = -1;
                SessionBest = -1;
                StintLaps = 0;
            }

            // ---- distância na volta (pontuação chega a ~5 Hz; integramos a velocidade entre atualizações) ----
            if (s.LapDist != lastScoringDist) { DistEst = s.LapDist; lastScoringDist = s.LapDist; }
            else DistEst += s.Speed * dt;
            TimeIntoLap = s.ElapsedTime - s.LapStartET;
            if (s.LapNumber != lastTelLap)
            {
                if (lastTelLap != int.MinValue) DistEst = s.Speed * Math.Max(0, TimeIntoLap);
                lastTelLap = s.LapNumber;
            }
            if (s.TrackLength > 0)
            {
                if (TimeIntoLap < 2 && DistEst > s.TrackLength * 0.5) DistEst = s.Speed * Math.Max(0, TimeIntoLap);
                if (DistEst > s.TrackLength) DistEst = s.TrackLength;
            }
            if (DistEst < 0) DistEst = 0;

            if (s.InPits) lapHadPit = true;

            // ---- voltas ----
            if (lastTotalLaps < 0) { lastTotalLaps = s.TotalLaps; StartLap(s, false); }
            else if (s.TotalLaps > lastTotalLaps) { FinishLap(s); lastTotalLaps = s.TotalLaps; StartLap(s, true); }
            else if (s.TotalLaps < lastTotalLaps) { lastTotalLaps = s.TotalLaps; StartLap(s, false); }

            // ---- traçado da volta atual ----
            if (s.InRealtime && !s.InGarage)
            {
                var last = CurrentTrace.Count > 0 ? CurrentTrace[CurrentTrace.Count - 1] : null;
                if (last == null || DistEst >= last.Dist + 2)
                {
                    CurrentTrace.Add(new TracePoint
                    {
                        Dist = (float)DistEst, Time = (float)TimeIntoLap, Speed = (float)s.SpeedKmh,
                        Throttle = (float)s.Throttle, Brake = (float)s.Brake, Steer = (float)s.Steering, Gear = s.Gear
                    });
                }
            }

            // ---- delta para o seu recorde pessoal ----
            if (BestTrace != null && BestTrace.Count > 20 && DistEst > 30 && !s.InPits)
            {
                double tb = TimeAt(BestTrace, DistEst);
                if (!double.IsNaN(tb))
                {
                    double raw = TimeIntoLap - tb;
                    Delta = double.IsNaN(Delta) || Math.Abs(raw - Delta) > 3 ? raw : Delta + (raw - Delta) * 0.25;
                }
            }
            else Delta = double.NaN;

            // ---- combustível / fim de sessão ----
            var valid = Laps.Where(l => l.Valid && !l.Pit).Select(l => l.Time).ToList();
            if (valid.Count > 0) AvgLap = valid.Skip(Math.Max(0, valid.Count - 5)).Average();
            else AvgLap = s.EstLapTime > 0 ? s.EstLapTime : -1;
            FuelThisLap = fuelAtLapStart >= 0 ? Math.Max(0, fuelAtLapStart - s.Fuel) : 0;
            FuelLastLap = FuelPerLap.Count > 0 ? FuelPerLap[FuelPerLap.Count - 1] : 0;
            FuelAvg = FuelPerLap.Count > 0 ? FuelPerLap.Skip(Math.Max(0, FuelPerLap.Count - 5)).Average() : 0;
            FuelLapsLeft = FuelAvg > 0.01 ? s.Fuel / FuelAvg : -1;
            double frac = s.TrackLength > 0 ? Math.Min(1, DistEst / s.TrackLength) : 0;
            LapsToEnd = -1; TimeLeft = -1;
            if (s.EndET > 0 && s.MaxLaps > 9999)
            {
                TimeLeft = Math.Max(0, s.EndET - s.CurrentET);
                if (AvgLap > 0)
                {
                    double rest = TimeLeft - (1 - frac) * AvgLap;
                    LapsToEnd = (1 - frac) + (rest > 0 ? Math.Ceiling(rest / AvgLap) : 0);
                }
            }
            else if (s.MaxLaps > 0 && s.MaxLaps < 9999)
                LapsToEnd = Math.Max(0, s.MaxLaps - s.TotalLaps - frac);
            FuelToEnd = (LapsToEnd >= 0 && FuelAvg > 0) ? LapsToEnd * FuelAvg - s.Fuel : double.NaN;

            DetectAids(s, dt);

            // ---- histórico (gráficos) ----
            HAid[HPos] = (byte)((TcActive ? AidTc : 0) | (AbsActive ? AidAbs : 0));
            HThr[HPos] = (float)s.Throttle; HBrk[HPos] = (float)s.Brake; HSteer[HPos] = (float)s.Steering;
            HSpeed[HPos] = (float)s.SpeedKmh; HTorque[HPos] = (float)s.SteeringTorque;
            HPos = (HPos + 1) % HistLen;
            if (HCount < HistLen) HCount++;
            double tq = Math.Abs(s.SteeringTorque);
            if (tq > TorquePeakLap) TorquePeakLap = tq;
            if (tq > TorquePeakSession) TorquePeakSession = tq;
        }

        /// <summary>
        /// Detecta quando o TC e o ABS estão atuando.
        /// TC: o acelerador que chega no carro (filtrado) fica abaixo do que você está pisando.
        /// ABS: o freio filtrado cai abaixo do pedal, ou a pressão de alguma roda oscila/cai
        /// enquanto o pedal está parado (modulação típica do ABS).
        /// Cada detecção fica "acesa" por 0,15 s para ser visível no gráfico.
        /// </summary>
        void DetectAids(Snapshot s, double dt)
        {
            clock += dt;
            if (s.Gear != lastGear) { lastGear = s.Gear; lastGearChange = clock; }
            bool moving = s.Speed > 3 && !s.InPits;
            bool shifting = clock - lastGearChange < 0.3; // corte de ignição na troca não é TC

            bool tc = moving && !shifting && !s.Limiter && s.Throttle > 0.1 && s.FilteredThrottle < s.Throttle - 0.05;

            bool abs = moving && s.Brake > 0.1 && s.FilteredBrake < s.Brake - 0.05;
            if (moving && s.Brake > 0.15)
            {
                bool pedalSteady = Math.Abs(s.Brake - prevBrake) < 0.015;
                double maxP = 0;
                for (int w = 0; w < 4; w++) maxP = Math.Max(maxP, s.Wheels[w].BrakePressure);
                if (maxP > 0.02)
                {
                    for (int w = 0; w < 4; w++)
                    {
                        double p = s.Wheels[w].BrakePressure;
                        // pressão mudou bastante com o pé parado
                        if (pedalSteady && prevPress[w] > 0 && Math.Abs(p - prevPress[w]) > 0.04 * s.Brake) abs = true;
                    }
                    // uma roda do eixo bem abaixo da outra, em reta
                    if (Math.Abs(s.Steering) < 0.08)
                    {
                        double f = Math.Max(s.Wheels[0].BrakePressure, s.Wheels[1].BrakePressure);
                        double r = Math.Max(s.Wheels[2].BrakePressure, s.Wheels[3].BrakePressure);
                        if (f > 0.02 && Math.Abs(s.Wheels[0].BrakePressure - s.Wheels[1].BrakePressure) > 0.25 * f) abs = true;
                        if (r > 0.02 && Math.Abs(s.Wheels[2].BrakePressure - s.Wheels[3].BrakePressure) > 0.25 * r) abs = true;
                    }
                }
            }
            prevBrake = s.Brake;
            for (int w = 0; w < 4; w++) prevPress[w] = s.Wheels[w].BrakePressure;

            if (tc) tcHold = clock + 0.15;
            if (abs) absHold = clock + 0.15;
            TcActive = clock < tcHold;
            AbsActive = clock < absHold;
            if (TcActive) TcLap += dt;
            if (AbsActive) AbsLap += dt;
        }

        void StartLap(Snapshot s, bool afterLap)
        {
            TcLap = 0; AbsLap = 0;
            fuelAtLapStart = s.Fuel;
            lapHadPit = s.InPits;
            CurrentTrace = new List<TracePoint>();
            TorquePeakLap = 0;
        }

        void FinishLap(Snapshot s)
        {
            var r = new LapRecord();
            r.Number = s.TotalLaps;
            r.Session = s.SessionName;
            r.Time = s.LastLap;
            r.Valid = s.LastLap > 0;
            r.S1 = s.LastS1 > 0 ? s.LastS1 : -1;
            r.S2 = (s.LastS2 > 0 && s.LastS1 > 0) ? s.LastS2 - s.LastS1 : -1;
            r.S3 = (s.LastLap > 0 && s.LastS2 > 0) ? s.LastLap - s.LastS2 : -1;
            r.Pit = lapHadPit || s.InPits;
            r.TcSec = TcLap;
            r.AbsSec = AbsLap;
            double used = fuelAtLapStart - s.Fuel;
            if (fuelAtLapStart >= 0 && used > 0.01 && !r.Pit)
            {
                r.FuelUsed = used;
                FuelPerLap.Add(used);
            }
            StintLaps = r.Pit ? 0 : StintLaps + 1;

            bool complete = s.TrackLength > 0 && CurrentTrace.Count > 0 &&
                            CurrentTrace[CurrentTrace.Count - 1].Dist > s.TrackLength * 0.9 && CurrentTrace[0].Dist < s.TrackLength * 0.1;
            if (complete) LastTrace = CurrentTrace;

            if (r.Valid && !r.Pit)
            {
                if (SessionBest <= 0 || r.Time < SessionBest) { SessionBest = r.Time; r.SessionBest = true; }
                if (PersonalBest <= 0 || r.Time < PersonalBest)
                {
                    PersonalBest = r.Time; r.PersonalBest = true;
                    if (complete) { BestTrace = CurrentTrace; SaveBest(); }
                }
                if (r.S1 > 0 && (BestS1 < 0 || r.S1 < BestS1)) BestS1 = r.S1;
                if (r.S2 > 0 && (BestS2 < 0 || r.S2 < BestS2)) BestS2 = r.S2;
                if (r.S3 > 0 && (BestS3 < 0 || r.S3 < BestS3)) BestS3 = r.S3;
            }
            Laps.Add(r);
            AppendLapLog(s, r);
            if (LapCompleted != null) LapCompleted(r);
        }

        public static double TimeAt(List<TracePoint> tr, double dist)
        {
            if (tr == null || tr.Count < 2) return double.NaN;
            if (dist <= tr[0].Dist) return tr[0].Time;
            if (dist >= tr[tr.Count - 1].Dist) return double.NaN;
            int lo = 0, hi = tr.Count - 1;
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (tr[m].Dist <= dist) lo = m; else hi = m; }
            var a = tr[lo]; var b = tr[hi];
            double f = (dist - a.Dist) / Math.Max(0.001, b.Dist - a.Dist);
            return a.Time + (b.Time - a.Time) * f;
        }

        // ---------- persistência (somente os SEUS dados) ----------
        string BestFile { get { string d = Path.Combine(Settings.DataDir, "melhores"); Directory.CreateDirectory(d); return Path.Combine(d, ComboKey + ".csv"); } }

        void SaveBest()
        {
            if (!Persist) return;
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("#" + PersonalBest.ToString(CultureInfo.InvariantCulture));
                foreach (var p in BestTrace)
                    sb.AppendLine(string.Join(";", new[] { p.Dist, p.Time, p.Speed, p.Throttle, p.Brake, p.Steer }
                        .Select(v => v.ToString("0.###", CultureInfo.InvariantCulture))) + ";" + p.Gear);
                File.WriteAllText(BestFile, sb.ToString());
            }
            catch (Exception) { }
        }

        void LoadBest()
        {
            PersonalBest = -1; BestTrace = null;
            if (!Persist) return;
            try
            {
                if (!File.Exists(BestFile)) return;
                var lines = File.ReadAllLines(BestFile);
                if (lines.Length < 2 || !lines[0].StartsWith("#")) return;
                PersonalBest = double.Parse(lines[0].Substring(1), CultureInfo.InvariantCulture);
                var tr = new List<TracePoint>();
                for (int i = 1; i < lines.Length; i++)
                {
                    var p = lines[i].Split(';');
                    if (p.Length < 7) continue;
                    Func<int, float> f = k => float.Parse(p[k], CultureInfo.InvariantCulture);
                    tr.Add(new TracePoint { Dist = f(0), Time = f(1), Speed = f(2), Throttle = f(3), Brake = f(4), Steer = f(5), Gear = int.Parse(p[6]) });
                }
                BestTrace = tr;
            }
            catch (Exception) { PersonalBest = -1; BestTrace = null; }
        }

        void AppendLapLog(Snapshot s, LapRecord r)
        {
            if (!Persist) return;
            try
            {
                string f = Path.Combine(Settings.DataDir, "voltas.csv");
                bool header = !File.Exists(f);
                var ci = CultureInfo.InvariantCulture;
                using (var w = new StreamWriter(f, true, Encoding.UTF8))
                {
                    if (header) w.WriteLine("data;pista;carro;classe;sessao;volta;tempo;s1;s2;s3;combustivel;valida;box;tc_s;abs_s");
                    w.WriteLine(string.Join(";", new[] {
                        r.When.ToString("yyyy-MM-dd HH:mm:ss"), s.TrackName, s.VehicleName, s.VehicleClass, r.Session,
                        r.Number.ToString(), r.Time.ToString("0.000", ci), r.S1.ToString("0.000", ci), r.S2.ToString("0.000", ci),
                        r.S3.ToString("0.000", ci), r.FuelUsed.ToString("0.00", ci), r.Valid ? "1" : "0", r.Pit ? "1" : "0",
                        r.TcSec.ToString("0.0", ci), r.AbsSec.ToString("0.0", ci) }));
                }
            }
            catch (Exception) { }
        }
    }
}
