using System;
using System.Collections.Generic;
using System.Globalization;

namespace PilotApp
{
    public class RadarCar
    {
        public double Fwd, Right, Heading; // metros à frente / à direita; ângulo relativo (rad)
        public bool Overlap, OtherClass, Closing;
    }

    /// <summary>
    /// Spotter por voz no estilo dos spotters de simulador: avisa carro à esquerda/direita,
    /// três lado a lado, "livre", carros mais rápidos chegando, bandeiras, limitador,
    /// combustível e o tempo da SUA volta. Usa só posição/velocidade dos vizinhos.
    /// </summary>
    public class Spotter
    {
        readonly Settings cfg;
        readonly Voice voice;
        public readonly List<RadarCar> Radar = new List<RadarCar>();
        public bool Left, Right;
        public double NearestDist = 999;
        public string LastMessage = "";

        double leftClearStart = -1, rightClearStart = -1, stateSince, lastStill;
        double lastFaster = -100, lastBlue = -100, lastLimiter = -100;
        readonly Dictionary<int, double> fasterCooldown = new Dictionary<int, double>();
        int lastFcy = 0;
        bool lastCurYellow, lastNextYellow;
        static readonly CultureInfo PtBr = new CultureInfo("pt-BR");

        public Spotter(Settings cfg, Voice voice) { this.cfg = cfg; this.voice = voice; }

        void Say(Phrase p, bool urgent)
        {
            LastMessage = p.Text;
            voice.Say(p, urgent);
        }

        void ResetSides() { Left = Right = false; leftClearStart = rightClearStart = -1; }

        public void Update(Snapshot s, bool live, double now)
        {
            Radar.Clear();
            NearestDist = 999;
            if (!s.Valid || !live || !s.InRealtime) { ResetSides(); return; }

            double[] o = s.Ori;
            double sideSign = cfg.InvertSides ? 1 : -1; // rF2/LMU: +x local aponta para a esquerda
            // velocidade do jogador no mundo
            double pwx = o[0] * s.VelX + o[1] * s.VelY + o[2] * s.VelZ;
            double pwy = o[3] * s.VelX + o[4] * s.VelY + o[5] * s.VelZ;
            double pwz = o[6] * s.VelX + o[7] * s.VelY + o[8] * s.VelZ;

            bool anyLeft = false, anyRight = false;
            OtherCar faster = null; double fasterRight = 0; bool fasterOtherClass = false;
            double bestTtc = 999;

            foreach (var c in s.Others)
            {
                if (c.InGarage) continue;
                if (c.InPits != s.InPits) continue; // pit lane x pista
                double dx = c.X - s.PosX, dy = c.Y - s.PosY, dz = c.Z - s.PosZ;
                if (Math.Abs(dy) > 5) continue; // pontes/viadutos
                double lx = o[0] * dx + o[3] * dy + o[6] * dz;
                double lz = o[2] * dx + o[5] * dy + o[8] * dz;
                double fwd = -lz, right = sideSign * lx;
                double reach = Math.Max(80, cfg.RadarRange * 1.2); // o radar enxerga até o alcance escolhido
                if (Math.Abs(fwd) > reach || Math.Abs(right) > Math.Max(30, cfg.RadarRange)) continue;

                double dist = Math.Sqrt(fwd * fwd + right * right);
                if (dist < NearestDist) NearestDist = dist;

                // direção do outro carro no referencial do jogador
                double ofx = -c.Ori[2], ofy = -c.Ori[5], ofz = -c.Ori[8];
                double hx = o[0] * ofx + o[3] * ofy + o[6] * ofz;
                double hz = o[2] * ofx + o[5] * ofy + o[8] * ofz;
                double heading = Math.Atan2(sideSign * hx, -hz);

                // velocidade relativa ao longo da direção do jogador (>0 = ele está vindo mais rápido)
                double rvx = c.VX - pwx, rvy = c.VY - pwy, rvz = c.VZ - pwz;
                double relFwd = -(o[2] * rvx + o[5] * rvy + o[8] * rvz);

                bool overlap = Math.Abs(fwd) < cfg.CarLength && Math.Abs(right) < cfg.MaxLateral;
                bool otherClass = !string.IsNullOrEmpty(c.VehicleClass) && !string.IsNullOrEmpty(s.VehicleClass) &&
                                  !c.VehicleClass.Equals(s.VehicleClass, StringComparison.OrdinalIgnoreCase);
                bool closing = false;

                if (overlap)
                {
                    if (right < 0) anyLeft = true; else anyRight = true;
                }
                else if (fwd < -cfg.CarLength && fwd > -70 && Math.Abs(right) < 12 && relFwd > 4)
                {
                    double ttc = (-fwd - cfg.CarLength) / relFwd;
                    if (ttc < 3.5)
                    {
                        closing = true;
                        if (ttc < bestTtc) { bestTtc = ttc; faster = c; fasterRight = right; fasterOtherClass = otherClass; }
                    }
                }

                Radar.Add(new RadarCar { Fwd = fwd, Right = right, Heading = heading, Overlap = overlap, OtherClass = otherClass, Closing = closing });
            }

            bool spotting = cfg.SpotterEnabled && !s.InPits && !s.InGarage && s.Speed > 4;
            if (!spotting) { ResetSides(); }
            else SideLogic(anyLeft, anyRight, now);

            if (spotting && cfg.AlertFasterCars && faster != null && !Left && !Right && now - lastFaster > 6)
            {
                double last;
                if (!fasterCooldown.TryGetValue(faster.Id, out last) || now - last > 25)
                {
                    fasterCooldown[faster.Id] = now; lastFaster = now;
                    Phrase p = Math.Abs(fasterRight) <= 1.5 ? Phrases.Faster : fasterRight < 0 ? Phrases.FasterLeft : Phrases.FasterRight;
                    // sem gravação, a voz do Windows fala a classe (ex.: "Hypercar chegando pela esquerda")
                    if (fasterOtherClass && faster.VehicleClass.Length > 0)
                        p = new Phrase(p.Group, p.Key, faster.VehicleClass + p.Text.Substring("Carro mais rápido".Length));
                    Say(p, false);
                }
            }

            Alerts(s, now);
        }

        void SideLogic(bool anyLeft, bool anyRight, double now)
        {
            bool pL = Left, pR = Right;
            if (anyLeft) { Left = true; leftClearStart = -1; }
            else if (Left)
            {
                if (leftClearStart < 0) leftClearStart = now;
                if (now - leftClearStart >= cfg.ClearDelay) { Left = false; leftClearStart = -1; }
            }
            if (anyRight) { Right = true; rightClearStart = -1; }
            else if (Right)
            {
                if (rightClearStart < 0) rightClearStart = now;
                if (now - rightClearStart >= cfg.ClearDelay) { Right = false; rightClearStart = -1; }
            }

            if (pL == Left && pR == Right)
            {
                if ((Left || Right) && cfg.StillThere && now - stateSince > 6 && now - lastStill > 6)
                {
                    lastStill = now;
                    Say(Left && Right ? Phrases.StillMiddle : Phrases.StillThere, true);
                }
                return;
            }

            stateSince = now; lastStill = now;
            Phrase msg;
            if (Left && Right) msg = Phrases.ThreeWide;
            else if (Left) msg = (pL && pR) ? Phrases.ClearRight : Phrases.CarLeft;
            else if (Right) msg = (pL && pR) ? Phrases.ClearLeft : Phrases.CarRight;
            else msg = Phrases.Clear;
            Say(msg, true);
        }

        void Alerts(Snapshot s, double now)
        {
            if (cfg.AlertPitLimiter && s.InPits && !s.InGarage && s.LimiterAvailable && !s.Limiter && s.Speed > 8 && now - lastLimiter > 8)
            {
                lastLimiter = now;
                Say(Phrases.Limiter, true);
            }

            if (!cfg.AlertFlags) return;

            if (s.Flag == 6 && s.IsRace && now - lastBlue > 25)
            {
                lastBlue = now;
                Say(Phrases.Blue, false);
            }

            int fcy = s.YellowFlagState;
            if (fcy != lastFcy)
            {
                if (fcy == 1) Say(Phrases.FullYellow, true);
                else if (fcy == 6) Say(Phrases.Resume, false);
                else if (fcy == 0 && lastFcy > 0) Say(Phrases.Green, false);
                lastFcy = fcy;
            }

            if (fcy <= 0 && s.Sector >= 0 && s.Sector <= 2)
            {
                bool cur = s.SectorFlags[s.Sector] == 1;
                bool next = s.SectorFlags[(s.Sector + 1) % 3] == 1;
                if (cur && !lastCurYellow) Say(Phrases.YellowHere, false);
                else if (next && !lastNextYellow) Say(Phrases.YellowNext, false);
                lastCurYellow = cur; lastNextYellow = next;
            }
        }

        /// <summary>Chamado pelo Engine ao final de cada volta sua.</summary>
        public void OnLap(LapRecord r, Engine e)
        {
            // chave = frase gravável; null = texto com números (sempre voz do Windows)
            var parts = new List<KeyValuePair<string, string>>();
            Action<Phrase> add = p => parts.Add(new KeyValuePair<string, string>(p.Key, p.Text));
            Action<string> addText = t => parts.Add(new KeyValuePair<string, string>(null, t));
            if (cfg.AnnounceLapTimes && r.Valid && !r.Pit)
            {
                if (r.PersonalBest) add(Phrases.PersonalBest);
                else if (r.SessionBest) add(Phrases.SessionBest);
                addText(SpeakTime(r.Time));
                if (!r.PersonalBest && !r.SessionBest && e.PersonalBest > 0)
                {
                    double d = r.Time - e.PersonalBest;
                    addText((d >= 0 ? "mais " : "menos ") + Math.Abs(d).ToString("0.0", PtBr));
                }
            }
            else if (cfg.AnnounceLapTimes && !r.Valid && !r.Pit) add(Phrases.InvalidLap);

            if (cfg.AlertFuel && e.FuelLapsLeft > 0)
            {
                if (e.FuelLapsLeft < 1.3) add(Phrases.FuelCritical);
                else if (e.FuelLapsLeft < 4) add(Phrases.Fuel((int)Math.Floor(e.FuelLapsLeft)));
            }
            if (parts.Count > 0)
            {
                LastMessage = parts[parts.Count - 1].Value;
                voice.SaySequence(parts);
            }
        }

        static string SpeakTime(double t)
        {
            int m = (int)(t / 60);
            double sec = t - m * 60;
            string ss = sec.ToString("0.0", PtBr);
            if (m == 0) return ss;
            return m + (m == 1 ? " minuto e " : " minutos e ") + ss;
        }
    }
}
