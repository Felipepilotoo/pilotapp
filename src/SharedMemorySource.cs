using System;
using System.Collections.Generic;
using System.IO.MemoryMappedFiles;
using System.Text;

namespace PilotApp
{
    public interface ITelemetrySource
    {
        string Status { get; }
        /// <summary>true se há dados (mesmo que parados).</summary>
        bool Read(Snapshot s);
        /// <summary>true se os dados mudaram há pouco (jogo rodando, não pausado).</summary>
        bool Live { get; }
        void Close();
    }

    /// <summary>
    /// Leitor SOMENTE-LEITURA da memória compartilhada do plugin
    /// "rFactor2SharedMemoryMapPlugin64.dll" que acompanha o Le Mans Ultimate.
    /// Não escreve nada no jogo, não envia comandos e não injeta entradas.
    /// Offsets baseados no layout rF2 (pack 4): veículo de telemetria = 1888 bytes,
    /// veículo de pontuação = 584 bytes, ScoringInfo = 548 bytes.
    /// </summary>
    public class SharedMemorySource : ITelemetrySource
    {
        const string TelemetryMap = "$rFactor2SMMP_Telemetry$";
        const string ScoringMap = "$rFactor2SMMP_Scoring$";

        public const int MaxVehicles = 128;
        const int TelHeader = 16;          // versão(4) + versão(4) + hint(4) + mNumVehicles(4)
        const int TelVehSize = 1888;
        const int WheelBase = 848;
        const int WheelSize = 260;
        const int ScoInfo = 12;            // após o cabeçalho
        const int ScoVehBase = 560;        // 12 + 548
        const int ScoVehSize = 584;
        const double K = 273.15;

        MemoryMappedFile telMmf, scoMmf;
        MemoryMappedViewAccessor telView, scoView;
        readonly byte[] tel = new byte[TelHeader + MaxVehicles * TelVehSize];
        readonly byte[] sco = new byte[ScoVehBase + MaxVehicles * ScoVehSize];
        uint lastTelVer = 0, lastScoVer = 0;
        DateTime lastChange = DateTime.MinValue, lastOpenTry = DateTime.MinValue, openedAt;
        string status = "Aguardando o Le Mans Ultimate...";
        public string LayoutWarning;
        static readonly Encoding Enc = Encoding.Default;
        readonly Dictionary<int, int> scoIndex = new Dictionary<int, int>();

        public string Status { get { return status; } }
        public bool Live { get; private set; }

        bool TryOpen()
        {
            try
            {
                telMmf = MemoryMappedFile.OpenExisting(TelemetryMap, MemoryMappedFileRights.Read);
                scoMmf = MemoryMappedFile.OpenExisting(ScoringMap, MemoryMappedFileRights.Read);
                telView = telMmf.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
                scoView = scoMmf.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
                LayoutWarning = null;
                CheckSize(telView.Capacity, tel.Length, "telemetria");
                CheckSize(scoView.Capacity, sco.Length, "pontuação");
                openedAt = DateTime.Now;
                return true;
            }
            catch (Exception)
            {
                Close();
                return false;
            }
        }

        void CheckSize(long capacity, int expected, string what)
        {
            // A view é arredondada para a página (4 KB); fora disso o layout do plugin é outro.
            if (capacity < expected || capacity - expected >= 4096)
                LayoutWarning = "Tamanho inesperado do buffer de " + what + " (" + capacity + " bytes, esperado " + expected +
                                "). A versão do plugin pode ser diferente — alguns valores podem aparecer errados.";
        }

        public void Close()
        {
            if (telView != null) { telView.Dispose(); telView = null; }
            if (scoView != null) { scoView.Dispose(); scoView = null; }
            if (telMmf != null) { telMmf.Dispose(); telMmf = null; }
            if (scoMmf != null) { scoMmf.Dispose(); scoMmf = null; }
            Live = false;
        }

        static bool Copy(MemoryMappedViewAccessor view, byte[] buf, int header, int vehSize, int numOffset)
        {
            for (int attempt = 0; attempt < 4; attempt++)
            {
                int n = view.ReadInt32(numOffset);
                if (n < 0 || n > MaxVehicles) return false;
                int len = header + n * vehSize;
                if (len > view.Capacity) return false;
                view.ReadArray<byte>(0, buf, 0, len);
                uint b = BitConverter.ToUInt32(buf, 0), e = BitConverter.ToUInt32(buf, 4);
                // mesma versão no início e no fim = cópia consistente
                if (b == e && view.ReadUInt32(0) == b) return true;
            }
            return true; // usa a última cópia mesmo que parcialmente atualizada
        }

        public bool Read(Snapshot s)
        {
            DateTime now = DateTime.Now;
            if (telView == null)
            {
                Live = false;
                if ((now - lastOpenTry).TotalSeconds < 2) return false;
                lastOpenTry = now;
                if (!TryOpen())
                {
                    status = "Aguardando o LMU (plugin de memória compartilhada não encontrado)";
                    return false;
                }
                lastChange = now;
            }

            try
            {
                if (!Copy(scoView, sco, ScoVehBase, ScoVehSize, ScoInfo + 104)) { s.Valid = false; return false; }
                if (!Copy(telView, tel, TelHeader, TelVehSize, 12)) { s.Valid = false; return false; }
            }
            catch (Exception)
            {
                Close();
                status = "Conexão com o LMU perdida";
                return false;
            }

            uint tv = BitConverter.ToUInt32(tel, 0), sv = BitConverter.ToUInt32(sco, 0);
            if (tv != lastTelVer || sv != lastScoVer)
            {
                lastTelVer = tv; lastScoVer = sv; lastChange = now;
            }
            double idle = (now - lastChange).TotalSeconds;
            Live = idle < 0.6;
            if (idle > 6 && (now - openedAt).TotalSeconds > 6)
            {
                // Soltamos o handle para descobrir se o jogo foi fechado (o mapeamento some).
                Close();
                lastOpenTry = DateTime.MinValue;
                status = "LMU conectado · no menu / pausado";
                return false;
            }

            Parse(s);
            status = s.Valid ? (Live ? "LMU conectado" : "LMU conectado · pausado") : "LMU conectado · aguardando entrar na pista";
            return s.Valid;
        }

        // ---------- helpers ----------
        static double D(byte[] b, int o) { return BitConverter.ToDouble(b, o); }
        static int I(byte[] b, int o) { return BitConverter.ToInt32(b, o); }
        static short S16(byte[] b, int o) { return BitConverter.ToInt16(b, o); }
        static float F(byte[] b, int o) { return BitConverter.ToSingle(b, o); }
        static string Str(byte[] b, int o, int len)
        {
            int n = 0;
            while (n < len && b[o + n] != 0) n++;
            return Enc.GetString(b, o, n).Trim();
        }

        void Parse(Snapshot s)
        {
            int si = ScoInfo;
            s.TrackName = Str(sco, si + 0, 64);
            s.Session = I(sco, si + 64);
            s.CurrentET = D(sco, si + 68);
            s.EndET = D(sco, si + 76);
            s.MaxLaps = I(sco, si + 84);
            s.TrackLength = D(sco, si + 88);
            int nSco = I(sco, si + 104);
            s.GamePhase = sco[si + 108];
            s.YellowFlagState = (sbyte)sco[si + 109];
            for (int i = 0; i < 3; i++) s.SectorFlags[i] = (sbyte)sco[si + 110 + i];
            s.InRealtime = sco[si + 115] != 0;
            s.Raining = D(sco, si + 220);
            s.AirTemp = D(sco, si + 228);
            s.TrackTemp = D(sco, si + 236);
            s.Wetness = D(sco, si + 332);

            // ---- localizar o jogador na pontuação ----
            int player = -1;
            scoIndex.Clear();
            for (int i = 0; i < nSco && i < MaxVehicles; i++)
            {
                int o = ScoVehBase + i * ScoVehSize;
                scoIndex[I(sco, o)] = o;
                if (sco[o + 196] != 0 && player < 0) player = o;
            }
            if (player < 0) { s.Valid = false; s.Others.Clear(); return; }

            int p = player;
            s.PlayerId = I(sco, p);
            s.TotalLaps = S16(sco, p + 100);
            s.Sector = (sbyte)sco[p + 102];
            s.LapDist = D(sco, p + 104);
            s.BestS1 = D(sco, p + 128);
            s.BestS2 = D(sco, p + 136);
            s.BestLap = D(sco, p + 144);
            s.LastS1 = D(sco, p + 152);
            s.LastS2 = D(sco, p + 160);
            s.LastLap = D(sco, p + 168);
            s.CurS1 = D(sco, p + 176);
            s.CurS2 = D(sco, p + 184);
            s.Penalties = S16(sco, p + 194);
            s.InPits = sco[p + 198] != 0;
            s.VehicleClass = Str(sco, p + 200, 32);
            s.PitState = sco[p + 457];
            s.TimeIntoLap = D(sco, p + 464);
            s.EstLapTime = D(sco, p + 472);
            s.Flag = sco[p + 504];
            s.UnderYellow = sco[p + 505] != 0;
            s.CountLapFlag = sco[p + 506];
            s.InGarage = sco[p + 507] != 0;

            // ---- telemetria ----
            int nTel = I(tel, 12);
            bool found = false;
            s.Others.Clear();
            for (int i = 0; i < nTel && i < MaxVehicles; i++)
            {
                int o = TelHeader + i * TelVehSize;
                int id = I(tel, o);
                if (id == s.PlayerId) { ParsePlayer(s, o); found = true; continue; }

                int so;
                if (!scoIndex.TryGetValue(id, out so)) continue;
                var c = new OtherCar();
                c.Id = id;
                c.X = D(tel, o + 160); c.Y = D(tel, o + 168); c.Z = D(tel, o + 176);
                for (int k = 0; k < 9; k++) c.Ori[k] = D(tel, o + 232 + k * 8);
                double lx = D(tel, o + 184), ly = D(tel, o + 192), lz = D(tel, o + 200);
                // local -> mundo: produto escalar com as linhas da matriz
                c.VX = c.Ori[0] * lx + c.Ori[1] * ly + c.Ori[2] * lz;
                c.VY = c.Ori[3] * lx + c.Ori[4] * ly + c.Ori[5] * lz;
                c.VZ = c.Ori[6] * lx + c.Ori[7] * ly + c.Ori[8] * lz;
                c.InPits = sco[so + 198] != 0;
                c.InGarage = sco[so + 507] != 0;
                c.VehicleClass = Str(sco, so + 200, 32);
                s.Others.Add(c);
            }
            s.Valid = found;
        }

        void ParsePlayer(Snapshot s, int o)
        {
            s.ElapsedTime = D(tel, o + 12);
            s.LapNumber = I(tel, o + 20);
            s.LapStartET = D(tel, o + 24);
            s.VehicleName = Str(tel, o + 32, 64);
            s.PosX = D(tel, o + 160); s.PosY = D(tel, o + 168); s.PosZ = D(tel, o + 176);
            s.VelX = D(tel, o + 184); s.VelY = D(tel, o + 192); s.VelZ = D(tel, o + 200);
            s.AccX = D(tel, o + 208); s.AccY = D(tel, o + 216); s.AccZ = D(tel, o + 224);
            for (int k = 0; k < 9; k++) s.Ori[k] = D(tel, o + 232 + k * 8);
            s.Gear = I(tel, o + 352);
            s.Rpm = D(tel, o + 356);
            s.WaterTemp = D(tel, o + 364);
            s.OilTemp = D(tel, o + 372);
            s.Throttle = D(tel, o + 388);
            s.Brake = D(tel, o + 396);
            s.Steering = D(tel, o + 404);
            s.Clutch = D(tel, o + 412);
            s.FilteredThrottle = D(tel, o + 420);
            s.FilteredBrake = D(tel, o + 428);
            s.SteeringTorque = D(tel, o + 452);
            s.Fuel = D(tel, o + 524);
            s.MaxRpm = D(tel, o + 532);
            s.Overheating = tel[o + 541] != 0;
            s.Headlights = tel[o + 543] != 0;
            for (int k = 0; k < 8; k++) s.Dents[k] = tel[o + 544 + k];
            s.LastImpactET = D(tel, o + 552);
            s.LastImpactMag = D(tel, o + 560);
            s.Limiter = tel[o + 604] != 0;
            s.MaxGears = tel[o + 605];
            s.FuelCapacity = D(tel, o + 608);
            s.FrontCompound = Str(tel, o + 620, 18);
            s.RearCompound = Str(tel, o + 638, 18);
            s.LimiterAvailable = tel[o + 656] != 0;
            float visual = F(tel, o + 660);
            s.RearBrakeBias = D(tel, o + 664);
            float physical = F(tel, o + 692);
            s.SteeringRangeDeg = physical > 1 ? physical : visual;
            s.Battery = D(tel, o + 696);

            for (int w = 0; w < 4; w++)
            {
                int b = o + WheelBase + w * WheelSize;
                var wd = s.Wheels[w];
                wd.BrakeTemp = D(tel, b + 24) - K;
                wd.BrakePressure = D(tel, b + 32);
                wd.Load = D(tel, b + 104);
                wd.Pressure = D(tel, b + 120);
                wd.TempL = D(tel, b + 128) - K;
                wd.TempC = D(tel, b + 136) - K;
                wd.TempR = D(tel, b + 144) - K;
                wd.Wear = D(tel, b + 152);
                wd.Flat = tel[b + 177] != 0;
                wd.Detached = tel[b + 178] != 0;
                wd.Carcass = D(tel, b + 204) - K;
            }
        }
    }
}
