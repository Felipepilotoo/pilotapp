using System;
using System.Collections.Generic;

namespace PilotApp
{
    /// <summary>
    /// Fonte de dados simulada para testar o app sem o jogo aberto:
    /// um circuito fictício, o seu carro (GT3) e alguns vizinhos que passam
    /// ao lado (inclusive protótipos mais rápidos) para exercitar o spotter.
    /// </summary>
    public class DemoSource : ITelemetrySource
    {
        const int N = 2000;
        readonly double[] px = new double[N], pz = new double[N], cum = new double[N + 1], vProf = new double[N], curv = new double[N];
        double length;
        readonly Random rnd = new Random(7);
        readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
        double t, lastClock;

        // jogador
        double pDist = 50, pSpeed = 40, lapStart, fuel = 62, lastLap = -1, lastS1 = -1, lastS2 = -1, bestLap = -1, curS1 = -1, curS2 = -1, prevSpeed = 40, torquePeak;
        int laps, sector = 1, gear = 3;
        double steerSmooth;
        double[] tyreHeat = { 70, 70, 70, 70 };
        double wear = 1.0;

        class Bot { public int Id; public double Dist, Lat, TargetLat, Factor; public string Cls; public int Mode; }
        readonly List<Bot> bots = new List<Bot>();

        public string Status { get { return "Modo demonstração (dados simulados)"; } }
        public bool Live { get { return true; } }
        public void Close() { }

        public DemoSource()
        {
            BuildTrack();
            bots.Add(new Bot { Id = 2, Cls = "GT3", Mode = 1, Factor = 1.0 });     // disputa lado a lado
            bots.Add(new Bot { Id = 3, Cls = "GT3", Mode = 2, Factor = 1.0 });     // aparece do outro lado (3 lado a lado)
            bots.Add(new Bot { Id = 4, Cls = "Hypercar", Mode = 0, Factor = 1.13, Dist = 2200 }); // mais rápido, te alcança
            bots.Add(new Bot { Id = 5, Cls = "LMP2", Mode = 0, Factor = 1.06, Dist = 900 });
            bots.Add(new Bot { Id = 6, Cls = "GT3", Mode = 0, Factor = 0.93, Dist = 1600, Lat = 2.5, TargetLat = 2.5 }); // mais lento, você alcança
        }

        void BuildTrack()
        {
            for (int i = 0; i < N; i++)
            {
                double a = 2 * Math.PI * i / N;
                double r = 600 + 140 * Math.Sin(3 * a) + 70 * Math.Cos(5 * a + 0.4);
                px[i] = r * Math.Cos(a) * 1.25;
                pz[i] = r * Math.Sin(a) * 0.85;
            }
            cum[0] = 0;
            for (int i = 0; i < N; i++)
            {
                int j = (i + 1) % N;
                cum[i + 1] = cum[i] + Math.Sqrt(Sq(px[j] - px[i]) + Sq(pz[j] - pz[i]));
            }
            length = cum[N];
            for (int i = 0; i < N; i++)
            {
                int a = (i - 6 + N) % N, b = (i + 6) % N;
                double h1 = Math.Atan2(pz[i] - pz[a], px[i] - px[a]);
                double h2 = Math.Atan2(pz[b] - pz[i], px[b] - px[i]);
                double dh = h2 - h1;
                while (dh > Math.PI) dh -= 2 * Math.PI;
                while (dh < -Math.PI) dh += 2 * Math.PI;
                double ds = (cum[Math.Min(i + 6, N)] - cum[Math.Max(i - 6, 0)]);
                curv[i] = dh / Math.Max(ds, 1);
                double radius = 1.0 / Math.Max(Math.Abs(curv[i]), 1e-4);
                vProf[i] = Math.Min(72, Math.Sqrt(16 * radius)); // ~1.6 g lateral
            }
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = N - 1; i >= 0; i--) // frenagem
                {
                    int j = (i + 1) % N;
                    double ds = cum[i + 1] - cum[i];
                    vProf[i] = Math.Min(vProf[i], Math.Sqrt(vProf[j] * vProf[j] + 2 * 14 * ds));
                }
                for (int i = 0; i < N; i++) // aceleração
                {
                    int j = (i - 1 + N) % N;
                    double ds = cum[i + 1] - cum[i];
                    vProf[i] = Math.Min(vProf[i], Math.Sqrt(vProf[j] * vProf[j] + 2 * 5.5 * ds));
                }
            }
        }

        static double Sq(double x) { return x * x; }

        int IndexAt(double d)
        {
            d = Wrap(d);
            int lo = 0, hi = N;
            while (hi - lo > 1) { int m = (lo + hi) / 2; if (cum[m] <= d) lo = m; else hi = m; }
            return lo;
        }

        double Wrap(double d) { d %= length; if (d < 0) d += length; return d; }

        void PoseAt(double d, double lat, out double x, out double z, out double fx, out double fz)
        {
            int i = IndexAt(d), j = (i + 1) % N;
            double seg = cum[i + 1] - cum[i];
            double f = seg > 0 ? (Wrap(d) - cum[i]) / seg : 0;
            double cx = px[i] + (px[j] - px[i]) * f, cz = pz[i] + (pz[j] - pz[i]) * f;
            fx = px[j] - px[i]; fz = pz[j] - pz[i];
            double n = Math.Sqrt(fx * fx + fz * fz); fx /= n; fz /= n;
            // vetor "esquerda" coerente com a convenção usada no spotter
            double lx = -fz, lz = fx;
            x = cx + lx * lat; z = cz + lz * lat;
        }

        static void FillOri(double[] ori, double fx, double fz)
        {
            double lx = -fz, lz = fx;
            // colunas: +x local = esquerda, +y = cima, +z = para trás
            ori[0] = lx; ori[1] = 0; ori[2] = -fx;
            ori[3] = 0; ori[4] = 1; ori[5] = 0;
            ori[6] = lz; ori[7] = 0; ori[8] = -fz;
        }

        public bool Read(Snapshot s)
        {
            double now = clock.Elapsed.TotalSeconds;
            double dt = Math.Min(0.05, now - lastClock);
            lastClock = now;
            if (dt <= 0) dt = 0.016;
            t += dt;
            Step(dt);
            Fill(s);
            return true;
        }

        void Step(double dt)
        {
            int i = IndexAt(pDist);
            double target = vProf[i] * 0.985 + Math.Sin(t * 0.7) * 0.4;
            prevSpeed = pSpeed;
            if (pSpeed < target) pSpeed = Math.Min(target, pSpeed + 6 * dt);
            else pSpeed = Math.Max(target, pSpeed - 14 * dt);
            pDist += pSpeed * dt;

            if (pDist >= length)
            {
                pDist -= length;
                double lt = t - lapStart;
                lastLap = lt;
                lastS1 = curS1; lastS2 = curS2;
                if (bestLap < 0 || lt < bestLap) bestLap = lt;
                laps++;
                lapStart = t - pDist / Math.Max(pSpeed, 1);
                curS1 = -1; curS2 = -1;
                wear = Math.Max(0.4, wear - 0.012);
            }
            double frac = pDist / length;
            int newSector = frac < 1.0 / 3 ? 1 : (frac < 2.0 / 3 ? 2 : 0);
            if (newSector != sector)
            {
                if (newSector == 2) curS1 = t - lapStart;
                if (newSector == 0) curS2 = t - lapStart;
                sector = newSector;
            }

            double acc = (pSpeed - prevSpeed) / dt;
            fuel = Math.Max(0, fuel - (acc > 0 ? 0.0016 : 0.0005) * pSpeed * dt * 0.55);
            steerSmooth += (curv[i] * 55 - steerSmooth) * Math.Min(1, dt * 8);

            double kmh = pSpeed * 3.6;
            int g = 1;
            double[] up = { 0, 75, 115, 150, 185, 220, 255 };
            for (int k = 1; k < up.Length; k++) if (kmh > up[k]) g = k + 1;
            gear = g;

            for (int w = 0; w < 4; w++)
            {
                double load = Math.Abs(steerSmooth) * 30 + Math.Abs(acc) * 2.5;
                tyreHeat[w] += ((70 + load + (w < 2 ? 6 : 0)) - tyreHeat[w]) * dt * 0.15;
            }

            foreach (var b in bots)
            {
                if (b.Mode == 1)
                {
                    b.Dist = pDist + 24 * Math.Sin(t * 0.11);
                    b.TargetLat = Math.Sin(t * 0.055) > 0 ? 3.4 : -3.4;
                }
                else if (b.Mode == 2)
                {
                    b.Dist = pDist + 26 * Math.Sin(t * 0.11 + 0.5);
                    b.TargetLat = Math.Sin(t * 0.055) > 0 ? -3.4 : 9999; // só aparece metade do tempo
                }
                else
                {
                    b.Dist = Wrap(b.Dist + vProf[IndexAt(b.Dist)] * b.Factor * dt);
                    double gap = Wrap(b.Dist - pDist);
                    if (gap > length / 2) gap -= length;
                    // ao chegar perto do jogador, muda de linha para ultrapassar
                    if (Math.Abs(gap) < 40) b.TargetLat = b.Factor > 1 ? -3.3 : 3.0;
                    else b.TargetLat = 0.5;
                }
                if (b.TargetLat > 1000) b.Lat = 9999;
                else if (b.Lat > 1000) b.Lat = b.TargetLat;
                else b.Lat += (b.TargetLat - b.Lat) * Math.Min(1, dt * 1.5);
            }
        }

        void Fill(Snapshot s)
        {
            s.Valid = true;
            s.TrackName = "Circuito Demo";
            s.VehicleName = "GT3 Demo #77";
            s.VehicleClass = "GT3";
            s.Session = 10;
            s.GamePhase = 5;
            s.InRealtime = true;
            s.CurrentET = t;
            s.EndET = 3600;
            s.MaxLaps = int.MaxValue;
            s.TrackLength = length;
            bool fcy = (t % 400) > 330;
            s.YellowFlagState = fcy ? 1 : 0;
            bool localYellow = (t % 180) > 150 && !fcy;
            s.SectorFlags[0] = 0; s.SectorFlags[1] = 0; s.SectorFlags[2] = localYellow ? 1 : 0;
            s.AirTemp = 24; s.TrackTemp = 33; s.Raining = 0; s.Wetness = 0;

            s.PlayerId = 1;
            s.ElapsedTime = t;
            s.LapStartET = lapStart;
            s.LapNumber = laps;
            double x, z, fx, fz;
            PoseAt(pDist, 0, out x, out z, out fx, out fz);
            s.PosX = x; s.PosY = 0; s.PosZ = z;
            FillOri(s.Ori, fx, fz);
            s.VelX = 0; s.VelY = 0; s.VelZ = -pSpeed;
            double acc = (pSpeed - prevSpeed) / 0.016;
            s.AccZ = -acc; s.AccX = -steerSmooth * pSpeed * 0.02;
            s.Gear = gear; s.MaxGears = 7;
            double[] lo = { 0, 0, 75, 115, 150, 185, 220, 255 };
            double[] hi = { 0, 75, 115, 150, 185, 220, 255, 300 };
            double kmh = pSpeed * 3.6;
            s.MaxRpm = 8500;
            s.Rpm = Math.Min(8450, 5000 + (kmh - lo[gear]) / (hi[gear] - lo[gear]) * 3500);
            s.WaterTemp = 86 + Math.Sin(t * 0.05) * 2; s.OilTemp = 98 + Math.Sin(t * 0.03) * 3;
            bool braking = pSpeed < prevSpeed - 0.05;
            s.Throttle = braking ? 0 : (pSpeed >= vProf[IndexAt(pDist)] * 0.98 ? 0.55 + 0.2 * Math.Sin(t * 3) : 1.0);
            s.Brake = braking ? Math.Min(1, (prevSpeed - pSpeed) / 0.016 / 14) : 0;
            s.Clutch = 0;
            // simulação de auxílios: TC na saída das curvas lentas, ABS nas frenagens fortes
            bool tc = !braking && s.Throttle >= 0.99 && pSpeed > 8 && pSpeed < 52 && pSpeed > prevSpeed + 0.01;
            bool abs = s.Brake > 0.6;
            s.FilteredThrottle = tc ? s.Throttle * (0.62 + 0.18 * Math.Sin(t * 31)) : s.Throttle;
            s.FilteredBrake = abs ? s.Brake * (0.78 + 0.14 * Math.Sin(t * 43)) : s.Brake;
            s.Steering = Math.Max(-1, Math.Min(1, steerSmooth / 6.0));
            s.SteeringTorque = s.Steering * 9 + Math.Sin(t * 13) * 0.6;
            torquePeak = Math.Max(torquePeak, Math.Abs(s.SteeringTorque));
            s.SteeringRangeDeg = 540;
            s.Fuel = fuel; s.FuelCapacity = 100;
            s.Limiter = false; s.LimiterAvailable = true;
            s.Overheating = false; s.Headlights = false;
            s.RearBrakeBias = 0.455; s.Battery = 0;
            s.FrontCompound = "Medium"; s.RearCompound = "Medium";
            for (int w = 0; w < 4; w++)
            {
                var wd = s.Wheels[w];
                double h = tyreHeat[w];
                bool leftSide = (w % 2) == 0;
                wd.TempL = h + (leftSide ? -3 : 4); wd.TempC = h + 1; wd.TempR = h + (leftSide ? 4 : -3);
                wd.Carcass = h - 2;
                wd.Pressure = 172 + (h - 70) * 0.35;
                wd.Wear = wear - (w < 2 ? 0.01 : 0);
                wd.BrakeTemp = 300 + s.Brake * 450 + Math.Sin(t * 0.5 + w) * 20;
                wd.BrakePressure = s.FilteredBrake * (w < 2 ? 0.55 : 0.45) * (s.Brake > 0.6 ? 0.85 + 0.15 * Math.Sin(t * 37 + w * 1.7) : 1);
                wd.Load = 4000;
            }

            s.LapDist = pDist;
            s.TotalLaps = laps;
            s.Sector = sector;
            s.LastLap = lastLap; s.LastS1 = lastS1; s.LastS2 = lastS2;
            s.BestLap = bestLap;
            s.CurS1 = curS1; s.CurS2 = curS2;
            s.InPits = false; s.InGarage = false;
            s.TimeIntoLap = t - lapStart; s.EstLapTime = 95;
            s.Flag = 0;

            s.Others.Clear();
            foreach (var b in bots)
            {
                if (b.Lat > 1000) continue;
                double bx, bz, bfx, bfz;
                PoseAt(b.Dist, b.Lat, out bx, out bz, out bfx, out bfz);
                var c = new OtherCar { Id = b.Id, X = bx, Y = 0, Z = bz, VehicleClass = b.Cls };
                FillOri(c.Ori, bfx, bfz);
                double v = b.Mode == 0 ? vProf[IndexAt(b.Dist)] * b.Factor : pSpeed;
                c.VX = bfx * v; c.VZ = bfz * v;
                s.Others.Add(c);

                double gap = Wrap(pDist - b.Dist);
                if (b.Factor > 1.0 && gap < 120 && gap > 5) s.Flag = 6; // bandeira azul
            }
        }
    }
}
