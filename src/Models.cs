using System;
using System.Collections.Generic;

namespace PilotApp
{
    /// <summary>Dados de um pneu/roda do carro do jogador.</summary>
    public class WheelData
    {
        public double TempL, TempC, TempR;   // °C (esquerda/centro/direita da banda)
        public double Carcass;               // °C
        public double Pressure;              // kPa
        public double Wear;                  // 0..1 (1 = novo)
        public double BrakeTemp;             // °C
        public double BrakePressure;         // 0..1 (pressão na roda, já com o ABS)
        public double Load;                  // N
        public bool Flat, Detached;
        public double AvgTemp { get { return (TempL + TempC + TempR) / 3.0; } }
    }

    /// <summary>
    /// Outro carro na pista. Guarda SOMENTE o necessário para o spotter
    /// (posição, velocidade, orientação, classe). Nenhum nome, posição de
    /// corrida, tempo de volta ou diferença é lido — o app não mostra rankings.
    /// </summary>
    public class OtherCar
    {
        public int Id;
        public double X, Y, Z;
        public double VX, VY, VZ;            // velocidade no mundo (m/s)
        public double[] Ori = new double[9]; // linhas da matriz de orientação
        public bool InPits, InGarage;
        public string VehicleClass = "";
    }

    /// <summary>Fotografia de um instante da telemetria (somente o carro do jogador + vizinhos anônimos).</summary>
    public class Snapshot
    {
        public bool Valid;

        // Sessão / pista
        public string TrackName = "", VehicleName = "", VehicleClass = "";
        public int Session, GamePhase, MaxLaps;
        public bool InRealtime;
        public double CurrentET, EndET, TrackLength;
        public int YellowFlagState;
        public int[] SectorFlags = new int[3];
        public double AirTemp, TrackTemp, Raining, Wetness;

        // Telemetria do jogador
        public int PlayerId;
        public double ElapsedTime, LapStartET;
        public int LapNumber;
        public double PosX, PosY, PosZ;
        public double VelX, VelY, VelZ;       // local
        public double AccX, AccY, AccZ;       // local
        public double[] Ori = new double[9];
        public int Gear, MaxGears;
        public double Rpm, MaxRpm, WaterTemp, OilTemp;
        public double Throttle, Brake, Clutch, Steering; // entradas do piloto (sem filtro)
        public double FilteredThrottle, FilteredBrake;   // o que chega no carro (depois do TC / ABS)
        public double SteeringTorque;                    // Nm na coluna de direção
        public double SteeringRangeDeg;
        public double Fuel, FuelCapacity;
        public bool Limiter, LimiterAvailable, Overheating, Headlights;
        public double RearBrakeBias, Battery;
        public byte[] Dents = new byte[8];
        public double LastImpactET, LastImpactMag;
        public string FrontCompound = "", RearCompound = "";
        public WheelData[] Wheels = { new WheelData(), new WheelData(), new WheelData(), new WheelData() };

        // Pontuação do jogador (apenas o próprio)
        public double LapDist;
        public int TotalLaps, Sector, Penalties, PitState, Flag, CountLapFlag;
        public double BestLap, LastLap, LastS1, LastS2, CurS1, CurS2, BestS1, BestS2;
        public bool InPits, InGarage, UnderYellow;
        public double TimeIntoLap, EstLapTime;

        // Vizinhos (para o spotter)
        public List<OtherCar> Others = new List<OtherCar>();

        public double Speed { get { return Math.Sqrt(VelX * VelX + VelY * VelY + VelZ * VelZ); } }
        public double SpeedKmh { get { return Speed * 3.6; } }

        public string SessionName
        {
            get
            {
                if (Session == 0) return "Test Day";
                if (Session >= 1 && Session <= 4) return "Treino";
                if (Session >= 5 && Session <= 8) return "Classificação";
                if (Session == 9) return "Warm-up";
                if (Session >= 10 && Session <= 13) return "Corrida";
                return "Sessão";
            }
        }

        public bool IsRace { get { return Session >= 10 && Session <= 13; } }
    }
}
