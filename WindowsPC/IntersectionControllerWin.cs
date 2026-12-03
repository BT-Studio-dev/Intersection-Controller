// Intersection Controller — Original Clean-Room Windows PC Edition (Win 7 / 10 / 11)
// 100% original code & procedural vector graphics. Zero ads, zero network, offline.
// Compiles with built-in .NET Framework csc.exe into a single standalone .exe.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Media;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("Intersection Controller")]
[assembly: AssemblyDescription("Intersection Controller — Original Ad-Free Windows PC Edition")]
[assembly: AssemblyProduct("Intersection Controller PC")]
[assembly: AssemblyVersion("2.1.0.0")]
[assembly: AssemblyFileVersion("2.1.0.0")]

namespace IntersectionControllerPC
{
    internal static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main()
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    public enum ScreenState { Menu, LevelSelect, Playing, Editor }
    public enum GameMode { Target = 0, HighScore = 1, Simulation = 2 }
    public enum VehicleKind { Car, Taxi, Bus, Truck, Emergency, Train }
    public enum SignalColor { Red, Yellow, Green }

    public sealed class RoadNode
    {
        public int Id;
        public float X;
        public float Y;
        public bool IsSpawn;
        public bool IsSink;
        public bool IsRail;
    }

    public sealed class RoadEdge
    {
        public int Id;
        public int From;
        public int To;
        public float CtrlX;
        public float CtrlY;
        public bool HasCurve;
        public bool IsRail;
        public bool HasSignal;
        public SignalColor Signal = SignalColor.Green;
        public SignalColor NextSignal = SignalColor.Green;
        public float SignalTimer;
        public List<PointF> Samples = new List<PointF>();
        public float[] Cum;
        public float Length;
        public PointF SignalPos;

        public void RebuildGeometry(Dictionary<int, RoadNode> nodes)
        {
            Samples.Clear();
            RoadNode a = nodes[From];
            RoadNode b = nodes[To];
            if (!HasCurve)
            {
                Samples.Add(new PointF(a.X, a.Y));
                Samples.Add(new PointF(b.X, b.Y));
            }
            else
            {
                int steps = 16;
                for (int i = 0; i <= steps; i++)
                {
                    float t = i / (float)steps;
                    float u = 1f - t;
                    Samples.Add(new PointF(
                        u * u * a.X + 2f * u * t * CtrlX + t * t * b.X,
                        u * u * a.Y + 2f * u * t * CtrlY + t * t * b.Y));
                }
            }
            Cum = new float[Samples.Count];
            for (int i = 1; i < Samples.Count; i++)
            {
                float dx = Samples[i].X - Samples[i - 1].X;
                float dy = Samples[i].Y - Samples[i - 1].Y;
                Cum[i] = Cum[i - 1] + (float)Math.Sqrt(dx * dx + dy * dy);
            }
            Length = Cum[Samples.Count - 1];
            if (Length < 1f) Length = 1f;

            // Place clickable traffic signal slightly before the end of the edge, offset to the right side
            float sigS = Math.Max(0f, Length - 24f);
            float ang;
            PointF basePt = Eval(sigS, out ang);
            float nx = -(float)Math.Sin(ang);
            float ny = (float)Math.Cos(ang);
            SignalPos = new PointF(basePt.X + nx * 18f, basePt.Y + ny * 18f);
        }

        public PointF Eval(float s, out float angle)
        {
            if (s <= 0f)
            {
                angle = (float)Math.Atan2(Samples[1].Y - Samples[0].Y, Samples[1].X - Samples[0].X);
                return Samples[0];
            }
            if (s >= Length)
            {
                int n = Samples.Count;
                angle = (float)Math.Atan2(Samples[n - 1].Y - Samples[n - 2].Y, Samples[n - 1].X - Samples[n - 2].X);
                return Samples[n - 1];
            }
            int idx = 1;
            while (idx < Cum.Length - 1 && Cum[idx] < s) idx++;
            float seg = Cum[idx] - Cum[idx - 1];
            if (seg <= 0.0001f) seg = 1f;
            float t = (s - Cum[idx - 1]) / seg;
            angle = (float)Math.Atan2(Samples[idx].Y - Samples[idx - 1].Y, Samples[idx].X - Samples[idx - 1].X);
            return new PointF(
                Samples[idx - 1].X + (Samples[idx].X - Samples[idx - 1].X) * t,
                Samples[idx - 1].Y + (Samples[idx].Y - Samples[idx - 1].Y) * t);
        }
    }

    public sealed class MapDef
    {
        public string Id;
        public string World;
        public string Name;
        public int TargetScore = 250;
        public float TimeLimit = 120f;
        public Dictionary<int, RoadNode> Nodes = new Dictionary<int, RoadNode>();
        public List<RoadEdge> Edges = new List<RoadEdge>();

        public RoadNode AddNode(int id, float x, float y, bool spawn, bool sink, bool rail)
        {
            RoadNode n = new RoadNode { Id = id, X = x, Y = y, IsSpawn = spawn, IsSink = sink, IsRail = rail };
            Nodes[id] = n;
            return n;
        }

        public RoadEdge AddEdge(int from, int to, bool hasSignal, SignalColor initial)
        {
            RoadEdge e = new RoadEdge
            {
                Id = Edges.Count + 1,
                From = from,
                To = to,
                HasSignal = hasSignal,
                Signal = initial,
                NextSignal = initial,
                IsRail = Nodes[from].IsRail && Nodes[to].IsRail
            };
            e.RebuildGeometry(Nodes);
            Edges.Add(e);
            return e;
        }

        public RoadEdge AddCurvedEdge(int from, int to, float cx, float cy, bool hasSignal, SignalColor initial)
        {
            RoadEdge e = new RoadEdge
            {
                Id = Edges.Count + 1,
                From = from,
                To = to,
                CtrlX = cx,
                CtrlY = cy,
                HasCurve = true,
                HasSignal = hasSignal,
                Signal = initial,
                NextSignal = initial,
                IsRail = Nodes[from].IsRail && Nodes[to].IsRail
            };
            e.RebuildGeometry(Nodes);
            Edges.Add(e);
            return e;
        }
    }

    public sealed class Vehicle
    {
        public int Id;
        public VehicleKind Kind;
        public List<RoadEdge> Route = new List<RoadEdge>();
        public int RouteIndex;
        public float S;
        public float Speed;
        public float MaxSpeed;
        public float Length;
        public float Width;
        public Color BodyColor;
        public PointF Pos;
        public float Angle;
        public bool Braking;
        public bool ManualStop;
        public float WaitTime;
        public float MaxPatience = 22f;
        public bool Honked;
        public bool Crashed;
        public float CrashTimer;
        public float StrobeTimer;
    }

    public static class SoundBank
    {
        public static bool Muted;
        private static SoundPlayer sClick;
        private static SoundPlayer sHorn;
        private static SoundPlayer sCrash;
        private static SoundPlayer sWin;
        private static bool initialized;

        public static void EnsureInit()
        {
            if (initialized) return;
            initialized = true;
            try
            {
                sClick = BuildPlayer(0.055, delegate(double t)
                {
                    return Math.Sin(2.0 * Math.PI * 880.0 * t) * Math.Exp(-t * 55.0) * 0.45;
                });
                sHorn = BuildPlayer(0.24, delegate(double t)
                {
                    double env = t < 0.02 ? t / 0.02 : (t > 0.20 ? (0.24 - t) / 0.04 : 1.0);
                    return (Math.Sin(2.0 * Math.PI * 415.0 * t) + Math.Sin(2.0 * Math.PI * 512.0 * t)) * 0.28 * env;
                });
                Random nr = new Random(42);
                sCrash = BuildPlayer(0.34, delegate(double t)
                {
                    double noise = nr.NextDouble() * 2.0 - 1.0;
                    double thud = Math.Sin(2.0 * Math.PI * (110.0 - 65.0 * t) * t);
                    return (noise * 0.55 + thud * 0.45) * Math.Exp(-t * 8.5) * 0.65;
                });
                sWin = BuildPlayer(0.42, delegate(double t)
                {
                    double f = t < 0.14 ? 523.25 : (t < 0.28 ? 659.25 : 783.99);
                    return Math.Sin(2.0 * Math.PI * f * t) * Math.Exp(-(t % 0.14) * 9.0) * 0.42;
                });
            }
            catch { }
        }

        private static SoundPlayer BuildPlayer(double durationSec, Func<double, double> sampleFn)
        {
            const int rate = 22050;
            int samples = Math.Max(1, (int)(rate * durationSec));
            int dataBytes = samples * 2;
            MemoryStream ms = new MemoryStream(44 + dataBytes);
            BinaryWriter bw = new BinaryWriter(ms);
            bw.Write(Encoding.ASCII.GetBytes("RIFF"));
            bw.Write(36 + dataBytes);
            bw.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            bw.Write(16);
            bw.Write((short)1);      // PCM
            bw.Write((short)1);      // Mono
            bw.Write(rate);
            bw.Write(rate * 2);      // ByteRate
            bw.Write((short)2);      // BlockAlign
            bw.Write((short)16);     // BitsPerSample
            bw.Write(Encoding.ASCII.GetBytes("data"));
            bw.Write(dataBytes);
            for (int i = 0; i < samples; i++)
            {
                double v = sampleFn(i / (double)rate);
                if (v > 1.0) v = 1.0;
                if (v < -1.0) v = -1.0;
                bw.Write((short)(v * 30000.0));
            }
            bw.Flush();
            ms.Position = 0;
            SoundPlayer sp = new SoundPlayer(ms);
            sp.Load();
            return sp;
        }

        private static void SafePlay(SoundPlayer sp)
        {
            if (Muted || sp == null) return;
            try { sp.Play(); } catch { }
        }

        public static void PlayClick() { SafePlay(sClick); }
        public static void PlayHorn() { SafePlay(sHorn); }
        public static void PlayCrash() { SafePlay(sCrash); }
        public static void PlayWin() { SafePlay(sWin); }
    }

    public sealed class Spark
    {
        public PointF P;
        public PointF V;
        public float Life;
        public Color C;
    }

    public sealed class RainDrop
    {
        public float X;
        public float Y;
        public float Speed;
    }

    public sealed class UiBtn
    {
        public RectangleF Rect;
        public string Text;
        public Color Fill;
        public Action Click;
    }

    public static class BuiltInMaps
    {
        private const float LANE = 18f;
        private const float BOX = 40f;

        // Helper that builds a complete 4-way signalized junction centered at (cx, cy)
        // and returns its 8 boundary port nodes:
        // [0]=W_in, [1]=W_out, [2]=N_in, [3]=N_out, [4]=E_in, [5]=E_out, [6]=S_in, [7]=S_out
        private static int[] AddFourWayJunction(MapDef m, ref int nextId, float cx, float cy, bool nsGreenFirst)
        {
            int wIn = nextId++, wOut = nextId++;
            int nIn = nextId++, nOut = nextId++;
            int eIn = nextId++, eOut = nextId++;
            int sIn = nextId++, sOut = nextId++;

            m.AddNode(wIn, cx - BOX, cy + LANE, false, false, false);
            m.AddNode(wOut, cx - BOX, cy - LANE, false, false, false);
            m.AddNode(nIn, cx - LANE, cy - BOX, false, false, false);
            m.AddNode(nOut, cx + LANE, cy - BOX, false, false, false);
            m.AddNode(eIn, cx + BOX, cy - LANE, false, false, false);
            m.AddNode(eOut, cx + BOX, cy + LANE, false, false, false);
            m.AddNode(sIn, cx + LANE, cy + BOX, false, false, false);
            m.AddNode(sOut, cx - LANE, cy + BOX, false, false, false);

            // Interior straight & turning movements (no signals inside the box; signals sit on approaches)
            // From West (wIn): straight -> eOut, right -> sOut, left -> nOut
            m.AddEdge(wIn, eOut, false, SignalColor.Green);
            m.AddCurvedEdge(wIn, sOut, cx - LANE, cy + LANE, false, SignalColor.Green);
            m.AddCurvedEdge(wIn, nOut, cx + 4f, cy + 4f, false, SignalColor.Green);

            // From North (nIn): straight -> sOut, right -> wOut, left -> eOut
            m.AddEdge(nIn, sOut, false, SignalColor.Green);
            m.AddCurvedEdge(nIn, wOut, cx - LANE, cy - LANE, false, SignalColor.Green);
            m.AddCurvedEdge(nIn, eOut, cx - 4f, cy + 4f, false, SignalColor.Green);

            // From East (eIn): straight -> wOut, right -> nOut, left -> sOut
            m.AddEdge(eIn, wOut, false, SignalColor.Green);
            m.AddCurvedEdge(eIn, nOut, cx + LANE, cy - LANE, false, SignalColor.Green);
            m.AddCurvedEdge(eIn, sOut, cx - 4f, cy - 4f, false, SignalColor.Green);

            // From South (sIn): straight -> nOut, right -> eOut, left -> wOut
            m.AddEdge(sIn, nOut, false, SignalColor.Green);
            m.AddCurvedEdge(sIn, eOut, cx + LANE, cy + LANE, false, SignalColor.Green);
            m.AddCurvedEdge(sIn, wOut, cx + 4f, cy - 4f, false, SignalColor.Green);

            return new int[] { wIn, wOut, nIn, nOut, eIn, eOut, sIn, sOut };
        }

        private static void CapWest(MapDef m, ref int id, int[] j, float len, SignalColor sig)
        {
            RoadNode pIn = m.Nodes[j[0]];
            RoadNode pOut = m.Nodes[j[1]];
            int sp = id++, sk = id++;
            m.AddNode(sp, pIn.X - len, pIn.Y, true, false, false);
            m.AddNode(sk, pOut.X - len, pOut.Y, false, true, false);
            m.AddEdge(sp, j[0], true, sig);
            m.AddEdge(j[1], sk, false, SignalColor.Green);
        }

        private static void CapNorth(MapDef m, ref int id, int[] j, float len, SignalColor sig)
        {
            RoadNode pIn = m.Nodes[j[2]];
            RoadNode pOut = m.Nodes[j[3]];
            int sp = id++, sk = id++;
            m.AddNode(sp, pIn.X, pIn.Y - len, true, false, false);
            m.AddNode(sk, pOut.X, pOut.Y - len, false, true, false);
            m.AddEdge(sp, j[2], true, sig);
            m.AddEdge(j[3], sk, false, SignalColor.Green);
        }

        private static void CapEast(MapDef m, ref int id, int[] j, float len, SignalColor sig)
        {
            RoadNode pIn = m.Nodes[j[4]];
            RoadNode pOut = m.Nodes[j[5]];
            int sp = id++, sk = id++;
            m.AddNode(sp, pIn.X + len, pIn.Y, true, false, false);
            m.AddNode(sk, pOut.X + len, pOut.Y, false, true, false);
            m.AddEdge(sp, j[4], true, sig);
            m.AddEdge(j[5], sk, false, SignalColor.Green);
        }

        private static void CapSouth(MapDef m, ref int id, int[] j, float len, SignalColor sig)
        {
            RoadNode pIn = m.Nodes[j[6]];
            RoadNode pOut = m.Nodes[j[7]];
            int sp = id++, sk = id++;
            m.AddNode(sp, pIn.X, pIn.Y + len, true, false, false);
            m.AddNode(sk, pOut.X, pOut.Y + len, false, true, false);
            m.AddEdge(sp, j[6], true, sig);
            m.AddEdge(j[7], sk, false, SignalColor.Green);
        }

        // Links East side of jLeft to West side of jRight with signalized approaches
        private static void LinkHorizontal(MapDef m, int[] jLeft, int[] jRight, SignalColor sigEast, SignalColor sigWest)
        {
            m.AddEdge(jLeft[5], jRight[0], true, sigEast);
            m.AddEdge(jRight[1], jLeft[4], true, sigWest);
        }

        // Links South side of jTop to North side of jBottom with signalized approaches
        private static void LinkVertical(MapDef m, int[] jTop, int[] jBottom, SignalColor sigSouth, SignalColor sigNorth)
        {
            m.AddEdge(jTop[7], jBottom[2], true, sigSouth);
            m.AddEdge(jBottom[3], jTop[6], true, sigNorth);
        }

        public static List<MapDef> CreateAll()
        {
            List<MapDef> list = new List<MapDef>();

            // 1. Suburb — Maple Cross (classic 4-way)
            {
                MapDef m = new MapDef { Id = "sub1", World = "Suburb", Name = "1. Maple Cross", TargetScore = 200, TimeLimit = 110f };
                int id = 1;
                int[] j = AddFourWayJunction(m, ref id, 0f, 0f, false);
                CapWest(m, ref id, j, 380f, SignalColor.Green);
                CapEast(m, ref id, j, 380f, SignalColor.Green);
                CapNorth(m, ref id, j, 260f, SignalColor.Red);
                CapSouth(m, ref id, j, 260f, SignalColor.Red);
                list.Add(m);
            }

            // 2. Suburb — Twin Elm Boulevard (2 coupled 4-way junctions)
            {
                MapDef m = new MapDef { Id = "sub2", World = "Suburb", Name = "2. Twin Elm Blvd", TargetScore = 280, TimeLimit = 130f };
                int id = 1;
                int[] jL = AddFourWayJunction(m, ref id, -190f, 0f, false);
                int[] jR = AddFourWayJunction(m, ref id, 190f, 0f, false);
                LinkHorizontal(m, jL, jR, SignalColor.Green, SignalColor.Green);
                CapWest(m, ref id, jL, 280f, SignalColor.Green);
                CapNorth(m, ref id, jL, 250f, SignalColor.Red);
                CapSouth(m, ref id, jL, 250f, SignalColor.Red);
                CapEast(m, ref id, jR, 280f, SignalColor.Green);
                CapNorth(m, ref id, jR, 250f, SignalColor.Red);
                CapSouth(m, ref id, jR, 250f, SignalColor.Red);
                list.Add(m);
            }

            // 3. Suburb — Oak T-Corridor (North-South spine with dual junctions)
            {
                MapDef m = new MapDef { Id = "sub3", World = "Suburb", Name = "3. Oak Avenue", TargetScore = 300, TimeLimit = 135f };
                int id = 1;
                int[] jT = AddFourWayJunction(m, ref id, 0f, -150f, true);
                int[] jB = AddFourWayJunction(m, ref id, 0f, 150f, true);
                LinkVertical(m, jT, jB, SignalColor.Green, SignalColor.Green);
                CapNorth(m, ref id, jT, 200f, SignalColor.Green);
                CapWest(m, ref id, jT, 340f, SignalColor.Red);
                CapEast(m, ref id, jT, 340f, SignalColor.Red);
                CapSouth(m, ref id, jB, 200f, SignalColor.Green);
                CapWest(m, ref id, jB, 340f, SignalColor.Red);
                CapEast(m, ref id, jB, 340f, SignalColor.Red);
                list.Add(m);
            }

            // 4. Downtown — Central 2x2 Grid (4 signalized intersections!)
            {
                MapDef m = new MapDef { Id = "dt1", World = "Downtown", Name = "4. Central Grid", TargetScore = 360, TimeLimit = 150f };
                int id = 1;
                int[] nw = AddFourWayJunction(m, ref id, -170f, -135f, false);
                int[] ne = AddFourWayJunction(m, ref id, 170f, -135f, false);
                int[] sw = AddFourWayJunction(m, ref id, -170f, 135f, false);
                int[] se = AddFourWayJunction(m, ref id, 170f, 135f, false);
                LinkHorizontal(m, nw, ne, SignalColor.Green, SignalColor.Green);
                LinkHorizontal(m, sw, se, SignalColor.Green, SignalColor.Green);
                LinkVertical(m, nw, sw, SignalColor.Red, SignalColor.Red);
                LinkVertical(m, ne, se, SignalColor.Red, SignalColor.Red);
                CapWest(m, ref id, nw, 240f, SignalColor.Green);
                CapNorth(m, ref id, nw, 180f, SignalColor.Red);
                CapNorth(m, ref id, ne, 180f, SignalColor.Red);
                CapEast(m, ref id, ne, 240f, SignalColor.Green);
                CapWest(m, ref id, sw, 240f, SignalColor.Green);
                CapSouth(m, ref id, sw, 180f, SignalColor.Red);
                CapSouth(m, ref id, se, 180f, SignalColor.Red);
                CapEast(m, ref id, se, 240f, SignalColor.Green);
                list.Add(m);
            }

            // 5. Downtown — Triple Arterial (3 intersections in a downtown corridor)
            {
                MapDef m = new MapDef { Id = "dt2", World = "Downtown", Name = "5. Broadway Triple", TargetScore = 380, TimeLimit = 150f };
                int id = 1;
                int[] j1 = AddFourWayJunction(m, ref id, -280f, 0f, false);
                int[] j2 = AddFourWayJunction(m, ref id, 0f, 0f, false);
                int[] j3 = AddFourWayJunction(m, ref id, 280f, 0f, false);
                LinkHorizontal(m, j1, j2, SignalColor.Green, SignalColor.Green);
                LinkHorizontal(m, j2, j3, SignalColor.Green, SignalColor.Green);
                CapWest(m, ref id, j1, 210f, SignalColor.Green);
                CapNorth(m, ref id, j1, 250f, SignalColor.Red);
                CapSouth(m, ref id, j1, 250f, SignalColor.Red);
                CapNorth(m, ref id, j2, 250f, SignalColor.Red);
                CapSouth(m, ref id, j2, 250f, SignalColor.Red);
                CapEast(m, ref id, j3, 210f, SignalColor.Green);
                CapNorth(m, ref id, j3, 250f, SignalColor.Red);
                CapSouth(m, ref id, j3, 250f, SignalColor.Red);
                list.Add(m);
            }

            // 6. Industrial — Harbor Rail Crossing (4-way + live train line!)
            {
                MapDef m = new MapDef { Id = "ind1", World = "Industrial", Name = "6. Harbor Rail Line", TargetScore = 320, TimeLimit = 140f };
                int id = 1;
                int[] jL = AddFourWayJunction(m, ref id, -180f, 0f, false);
                int[] jR = AddFourWayJunction(m, ref id, 180f, 0f, false);
                LinkHorizontal(m, jL, jR, SignalColor.Green, SignalColor.Green);
                CapWest(m, ref id, jL, 260f, SignalColor.Green);
                CapNorth(m, ref id, jL, 250f, SignalColor.Red);
                CapSouth(m, ref id, jL, 250f, SignalColor.Red);
                CapEast(m, ref id, jR, 260f, SignalColor.Green);
                CapNorth(m, ref id, jR, 250f, SignalColor.Red);
                CapSouth(m, ref id, jR, 250f, SignalColor.Red);

                // Dedicated North-South rail track right between the two junctions (x = 0)
                int rSp = id++, rMid1 = id++, rMid2 = id++, rSk = id++;
                m.AddNode(rSp, 0f, -340f, true, false, true);
                m.AddNode(rMid1, 0f, -65f, false, false, true);
                m.AddNode(rMid2, 0f, 65f, false, false, true);
                m.AddNode(rSk, 0f, 340f, false, true, true);
                m.AddEdge(rSp, rMid1, false, SignalColor.Green);
                m.AddEdge(rMid1, rMid2, false, SignalColor.Green);
                m.AddEdge(rMid2, rSk, false, SignalColor.Green);
                list.Add(m);
            }

            // 7. Industrial — Staggered Freight Yard
            {
                MapDef m = new MapDef { Id = "ind2", World = "Industrial", Name = "7. Freight Depot", TargetScore = 360, TimeLimit = 150f };
                int id = 1;
                int[] jA = AddFourWayJunction(m, ref id, -180f, -110f, false);
                int[] jB = AddFourWayJunction(m, ref id, 180f, 110f, false);
                // S-curve arterial connecting jA East to jB West
                m.AddCurvedEdge(jA[5], jB[0], 0f, -110f, true, SignalColor.Green);
                m.AddCurvedEdge(jB[1], jA[4], 0f, 110f, true, SignalColor.Green);
                CapWest(m, ref id, jA, 250f, SignalColor.Green);
                CapNorth(m, ref id, jA, 190f, SignalColor.Red);
                CapSouth(m, ref id, jA, 290f, SignalColor.Red);
                CapEast(m, ref id, jB, 250f, SignalColor.Green);
                CapNorth(m, ref id, jB, 290f, SignalColor.Red);
                CapSouth(m, ref id, jB, 190f, SignalColor.Red);
                list.Add(m);
            }

            // 8. Highway — Diamond Interchange + Dual Rail
            {
                MapDef m = new MapDef { Id = "hwy1", World = "Highway", Name = "8. Metro Interchange", TargetScore = 440, TimeLimit = 165f };
                int id = 1;
                int[] nw = AddFourWayJunction(m, ref id, -210f, -130f, false);
                int[] ne = AddFourWayJunction(m, ref id, 210f, -130f, false);
                int[] sw = AddFourWayJunction(m, ref id, -210f, 130f, false);
                int[] se = AddFourWayJunction(m, ref id, 210f, 130f, false);
                LinkHorizontal(m, nw, ne, SignalColor.Green, SignalColor.Green);
                LinkHorizontal(m, sw, se, SignalColor.Green, SignalColor.Green);
                LinkVertical(m, nw, sw, SignalColor.Red, SignalColor.Red);
                LinkVertical(m, ne, se, SignalColor.Red, SignalColor.Red);
                CapWest(m, ref id, nw, 230f, SignalColor.Green);
                CapNorth(m, ref id, nw, 180f, SignalColor.Red);
                CapNorth(m, ref id, ne, 180f, SignalColor.Red);
                CapEast(m, ref id, ne, 230f, SignalColor.Green);
                CapWest(m, ref id, sw, 230f, SignalColor.Green);
                CapSouth(m, ref id, sw, 180f, SignalColor.Red);
                CapSouth(m, ref id, se, 180f, SignalColor.Red);
                CapEast(m, ref id, se, 230f, SignalColor.Green);

                // Central rail line
                int r1 = id++, r2 = id++;
                m.AddNode(r1, 0f, -340f, true, false, true);
                m.AddNode(r2, 0f, 340f, false, true, true);
                m.AddEdge(r1, r2, false, SignalColor.Green);
                list.Add(m);
            }

            return list;
        }
    }

    public sealed class MainForm : Form
    {
        private const float VIEW_W = 1080f;
        private const float VIEW_H = 680f;

        private readonly List<MapDef> allMaps;
        private readonly List<MapDef> customMaps = new List<MapDef>();
        private readonly List<Vehicle> vehicles = new List<Vehicle>();
        private readonly List<Spark> sparks = new List<Spark>();
        private readonly List<RainDrop> rainDrops = new List<RainDrop>();
        private readonly List<UiBtn> uiButtons = new List<UiBtn>();
        private readonly Dictionary<int, List<RoadEdge>> outgoing = new Dictionary<int, List<RoadEdge>>();
        private readonly HashSet<int> swipedSignals = new HashSet<int>();
        private readonly Random rng = new Random();
        private readonly Stopwatch clock = new Stopwatch();
        private readonly Timer timer = new Timer();

        private ScreenState screen = ScreenState.Menu;
        private GameMode selectedMode = GameMode.HighScore;
        private MapDef activeMap;
        private Vehicle inspectedVehicle;

        // Camera pan & zoom in world coords (0,0 = map center)
        private float camX;
        private float camY;
        private float camZoom = 1f;
        private bool rightDragging;
        private Point lastMousePx;
        private bool leftSwiping;
        private PointF mouseUi;
        private PointF mouseWorld;

        // Simulation state
        private double lastSec;
        private int nextVehicleId = 1;
        private int score;
        private int crashes;
        private float elapsed;
        private float spawnTimer = 0.5f;
        private float trainTimer = 14f;
        private float trafficScale = 1.0f;
        private float night;
        private float nightTarget;
        private bool raining;
        private bool autoPhases;
        private int autoPhaseStep; // 0=EW green, 1=clearance->NS, 2=NS green, 3=clearance->EW
        private float autoPhaseTimer = 6.5f;
        private bool paused;
        private bool ended;
        private bool won;
        private string endReason = "";
        private float flash;
        private float shake;

        // Editor state
        private MapDef editorMap;
        private int editorSelectedNode = -1;
        private string editorStatus = "Left-click empty space: add Node  |  Click two nodes: connect Road  |  Right-click signal/edge: toggle Traffic Light";

        // Fonts
        private readonly Font fHero = new Font("Segoe UI", 26f, FontStyle.Bold);
        private readonly Font fSub = new Font("Segoe UI", 12f, FontStyle.Regular);
        private readonly Font fCardTitle = new Font("Segoe UI", 12f, FontStyle.Bold);
        private readonly Font fHud = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        private readonly Font fSmall = new Font("Segoe UI", 9f, FontStyle.Regular);
        private readonly Font fBtn = new Font("Segoe UI", 9.5f, FontStyle.Bold);

        private static readonly Color[] CarPalette = new Color[]
        {
            Color.FromArgb(231, 76, 60),
            Color.FromArgb(52, 152, 219),
            Color.FromArgb(46, 204, 113),
            Color.FromArgb(155, 89, 182),
            Color.FromArgb(230, 126, 34),
            Color.FromArgb(236, 240, 241),
            Color.FromArgb(26, 188, 156),
            Color.FromArgb(192, 57, 43)
        };

        public MainForm()
        {
            Text = "Intersection Controller — Windows PC Edition (Ad-Free)";
            ClientSize = new Size((int)VIEW_W, (int)VIEW_H);
            MinimumSize = new Size(820, 540);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(18, 24, 32);
            DoubleBuffered = true;
            KeyPreview = true;
            TryApplyProceduralIcon();
            SoundBank.EnsureInit();

            allMaps = BuiltInMaps.CreateAll();
            LoadCustomMaps();
            InitRain();
            RebuildUi();

            MouseDown += OnMouseDownHandler;
            MouseMove += OnMouseMoveHandler;
            MouseUp += OnMouseUpHandler;
            MouseWheel += OnMouseWheelHandler;
            KeyDown += OnKeyDownHandler;
            Resize += delegate { Invalidate(); };

            clock.Start();
            lastSec = clock.Elapsed.TotalSeconds;
            timer.Interval = 15;
            timer.Tick += OnTick;
            timer.Start();
        }

        private void TryApplyProceduralIcon()
        {
            try
            {
                using (Bitmap bmp = new Bitmap(32, 32))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (SolidBrush housing = new SolidBrush(Color.FromArgb(28, 34, 44)))
                        g.FillRectangle(housing, 6, 1, 20, 30);
                    using (Pen border = new Pen(Color.FromArgb(140, 165, 190), 1.5f))
                        g.DrawRectangle(border, 6, 1, 19, 29);
                    using (SolidBrush r = new SolidBrush(Color.FromArgb(255, 62, 58)))
                        g.FillEllipse(r, 12, 3, 8, 8);
                    using (SolidBrush y = new SolidBrush(Color.FromArgb(255, 212, 42)))
                        g.FillEllipse(y, 12, 12, 8, 8);
                    using (SolidBrush gr = new SolidBrush(Color.FromArgb(46, 255, 120)))
                        g.FillEllipse(gr, 12, 21, 8, 8);
                    Icon = Icon.FromHandle(bmp.GetHicon());
                }
            }
            catch { }
        }

        private void ApplyAutoPhaseAxis(bool ewGreen)
        {
            if (activeMap == null) return;
            foreach (RoadEdge e in activeMap.Edges)
            {
                if (!e.HasSignal) continue;
                float ang;
                e.Eval(e.Length, out ang);
                bool isEw = Math.Abs(Math.Cos(ang)) >= Math.Abs(Math.Sin(ang));
                if (isEw == ewGreen)
                {
                    e.Signal = SignalColor.Green;
                    e.NextSignal = SignalColor.Green;
                    e.SignalTimer = 0f;
                }
                else if (e.Signal == SignalColor.Green)
                {
                    e.Signal = SignalColor.Yellow;
                    e.NextSignal = SignalColor.Red;
                    e.SignalTimer = 1.0f;
                }
            }
        }

        private void InitRain()
        {
            for (int i = 0; i < 90; i++)
            {
                rainDrops.Add(new RainDrop
                {
                    X = (float)rng.NextDouble() * VIEW_W,
                    Y = (float)rng.NextDouble() * VIEW_H,
                    Speed = 380f + (float)rng.NextDouble() * 220f
                });
            }
        }

        private static string SaveDir()
        {
            string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(baseDir)) baseDir = Path.GetTempPath();
            string dir = Path.Combine(baseDir, "IntersectionControllerPC");
            try { if (!Directory.Exists(dir)) Directory.CreateDirectory(dir); } catch { }
            return dir;
        }

        private int GetHighScore(string mapId, GameMode mode)
        {
            try
            {
                string f = Path.Combine(SaveDir(), "hs_" + mapId + "_" + (int)mode + ".txt");
                if (File.Exists(f))
                {
                    int v;
                    if (int.TryParse(File.ReadAllText(f).Trim(), out v)) return v;
                }
            }
            catch { }
            return 0;
        }

        private void SaveHighScore(string mapId, GameMode mode, int val)
        {
            try
            {
                int prev = GetHighScore(mapId, mode);
                if (val > prev)
                    File.WriteAllText(Path.Combine(SaveDir(), "hs_" + mapId + "_" + (int)mode + ".txt"), val.ToString());
            }
            catch { }
        }

        private void SaveCustomMap(MapDef m)
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("NAME|" + m.Name);
                foreach (RoadNode n in m.Nodes.Values)
                {
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                        "NODE|{0}|{1:F1}|{2:F1}|{3}|{4}", n.Id, n.X, n.Y, n.IsSpawn ? 1 : 0, n.IsSink ? 1 : 0));
                }
                foreach (RoadEdge e in m.Edges)
                {
                    sb.AppendLine(string.Format(CultureInfo.InvariantCulture,
                        "EDGE|{0}|{1}|{2}|{3}", e.From, e.To, e.HasSignal ? 1 : 0, (int)e.Signal));
                }
                string file = Path.Combine(SaveDir(), m.Id + ".icmap");
                File.WriteAllText(file, sb.ToString());
            }
            catch { }
        }

        private void LoadCustomMaps()
        {
            customMaps.Clear();
            try
            {
                string[] files = Directory.GetFiles(SaveDir(), "*.icmap");
                foreach (string f in files)
                {
                    MapDef m = new MapDef
                    {
                        Id = Path.GetFileNameWithoutExtension(f),
                        World = "Custom",
                        Name = "Custom Map",
                        TargetScore = 200,
                        TimeLimit = 120f
                    };
                    string[] lines = File.ReadAllLines(f);
                    foreach (string raw in lines)
                    {
                        string[] p = raw.Split('|');
                        if (p.Length >= 2 && p[0] == "NAME") m.Name = p[1];
                        else if (p.Length >= 6 && p[0] == "NODE")
                        {
                            m.AddNode(
                                int.Parse(p[1], CultureInfo.InvariantCulture),
                                float.Parse(p[2], CultureInfo.InvariantCulture),
                                float.Parse(p[3], CultureInfo.InvariantCulture),
                                p[4] == "1", p[5] == "1", false);
                        }
                        else if (p.Length >= 5 && p[0] == "EDGE")
                        {
                            int from = int.Parse(p[1], CultureInfo.InvariantCulture);
                            int to = int.Parse(p[2], CultureInfo.InvariantCulture);
                            if (m.Nodes.ContainsKey(from) && m.Nodes.ContainsKey(to))
                                m.AddEdge(from, to, p[3] == "1", (SignalColor)int.Parse(p[4], CultureInfo.InvariantCulture));
                        }
                    }
                    if (m.Nodes.Count >= 2 && m.Edges.Count >= 1)
                        customMaps.Add(m);
                }
            }
            catch { }
        }

        private void ComputeUiViewport(out float scale, out float ox, out float oy)
        {
            float cw = Math.Max(1, ClientSize.Width);
            float ch = Math.Max(1, ClientSize.Height);
            scale = Math.Min(cw / VIEW_W, ch / VIEW_H);
            ox = (cw - VIEW_W * scale) * 0.5f;
            oy = (ch - VIEW_H * scale) * 0.5f;
        }

        private PointF ScreenToUi(Point p)
        {
            float s, ox, oy;
            ComputeUiViewport(out s, out ox, out oy);
            return new PointF((p.X - ox) / s, (p.Y - oy) / s);
        }

        private PointF UiToWorld(PointF u)
        {
            return new PointF(
                (u.X - VIEW_W * 0.5f) / camZoom + camX,
                (u.Y - VIEW_H * 0.5f - 22f) / camZoom + camY);
        }

        private void RebuildUi()
        {
            uiButtons.Clear();
            if (screen == ScreenState.Menu)
            {
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(VIEW_W * 0.5f - 140f, 290f, 280f, 50f),
                    Text = "Play Game Maps",
                    Fill = Color.FromArgb(39, 174, 96),
                    Click = delegate { screen = ScreenState.LevelSelect; RebuildUi(); }
                });
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(VIEW_W * 0.5f - 140f, 356f, 280f, 50f),
                    Text = "Create Maps (Map Editor)",
                    Fill = Color.FromArgb(41, 128, 185),
                    Click = delegate { StartEditor(); }
                });
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(VIEW_W * 0.5f - 140f, 422f, 280f, 46f),
                    Text = "Quick Play: Central Grid",
                    Fill = Color.FromArgb(142, 68, 173),
                    Click = delegate { StartMap(allMaps[3]); }
                });
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(VIEW_W * 0.5f - 140f, 484f, 280f, 42f),
                    Text = "Exit to Desktop",
                    Fill = Color.FromArgb(72, 84, 96),
                    Click = delegate { Close(); }
                });
            }
            else if (screen == ScreenState.LevelSelect)
            {
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(28f, 22f, 110f, 36f),
                    Text = "← Back",
                    Fill = Color.FromArgb(62, 74, 90),
                    Click = delegate { screen = ScreenState.Menu; RebuildUi(); }
                });

                string[] modeLabels = { "Mode: Target Score", "Mode: High Score", "Mode: Simulation" };
                for (int i = 0; i < 3; i++)
                {
                    GameMode gm = (GameMode)i;
                    uiButtons.Add(new UiBtn
                    {
                        Rect = new RectangleF(380f + i * 215f, 22f, 205f, 36f),
                        Text = modeLabels[i],
                        Fill = selectedMode == gm ? Color.FromArgb(39, 174, 96) : Color.FromArgb(48, 58, 74),
                        Click = delegate { selectedMode = gm; RebuildUi(); }
                    });
                }

                List<MapDef> combined = new List<MapDef>(allMaps);
                combined.AddRange(customMaps);

                for (int i = 0; i < combined.Count && i < 12; i++)
                {
                    MapDef map = combined[i];
                    int col = i % 4;
                    int row = i / 4;
                    float x = 36f + col * 254f;
                    float y = 104f + row * 182f;
                    uiButtons.Add(new UiBtn
                    {
                        Rect = new RectangleF(x, y + 118f, 234f, 36f),
                        Text = "Play " + map.Name,
                        Fill = Color.FromArgb(41, 128, 185),
                        Click = delegate { StartMap(map); }
                    });
                }
            }
            else if (screen == ScreenState.Playing)
            {
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(12f, 40f, 78f, 28f),
                    Text = "← Maps",
                    Fill = Color.FromArgb(58, 68, 84),
                    Click = delegate { screen = ScreenState.LevelSelect; RebuildUi(); }
                });
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(96f, 40f, 94f, 28f),
                    Text = "All Red (X)",
                    Fill = Color.FromArgb(192, 57, 43),
                    Click = delegate { SetAllSignalsRed(); SoundBank.PlayClick(); }
                });
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(196f, 40f, 118f, 28f),
                    Text = "Flip All (Space)",
                    Fill = Color.FromArgb(39, 174, 96),
                    Click = delegate { FlipAllSignals(); SoundBank.PlayClick(); }
                });
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(320f, 40f, 114f, 28f),
                    Text = "Auto (A): " + (autoPhases ? "ON" : "OFF"),
                    Fill = autoPhases ? Color.FromArgb(39, 174, 96) : Color.FromArgb(52, 73, 94),
                    Click = delegate
                    {
                        autoPhases = !autoPhases;
                        if (autoPhases) { autoPhaseStep = 0; autoPhaseTimer = 5.5f; ApplyAutoPhaseAxis(true); }
                        SoundBank.PlayClick();
                        RebuildUi();
                    }
                });
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(440f, 40f, 84f, 28f),
                    Text = "Night (N)",
                    Fill = Color.FromArgb(52, 73, 94),
                    Click = delegate { nightTarget = nightTarget > 0.5f ? 0f : 1f; }
                });
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(530f, 40f, 80f, 28f),
                    Text = "Rain (W)",
                    Fill = Color.FromArgb(52, 73, 94),
                    Click = delegate { raining = !raining; }
                });
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(616f, 40f, 114f, 28f),
                    Text = string.Format("Flow {0:F1}x (+/-)", trafficScale),
                    Fill = Color.FromArgb(52, 73, 94),
                    Click = delegate
                    {
                        trafficScale += 0.5f;
                        if (trafficScale > 2.5f) trafficScale = 0.5f;
                        RebuildUi();
                    }
                });
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(736f, 40f, 96f, 28f),
                    Text = "Sound (M): " + (SoundBank.Muted ? "OFF" : "ON"),
                    Fill = Color.FromArgb(52, 73, 94),
                    Click = delegate { SoundBank.Muted = !SoundBank.Muted; RebuildUi(); }
                });
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(838f, 40f, 82f, 28f),
                    Text = paused ? "Resume" : "Pause (P)",
                    Fill = Color.FromArgb(52, 73, 94),
                    Click = delegate { paused = !paused; RebuildUi(); }
                });
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(926f, 40f, 76f, 28f),
                    Text = "Reset (R)",
                    Fill = Color.FromArgb(52, 73, 94),
                    Click = delegate { StartMap(activeMap); }
                });
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(1008f, 40f, 60f, 28f),
                    Text = "Center",
                    Fill = Color.FromArgb(52, 73, 94),
                    Click = delegate { camX = 0f; camY = 0f; camZoom = 0.88f; }
                });
            }
            else if (screen == ScreenState.Editor)
            {
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(14f, 14f, 100f, 32f),
                    Text = "← Menu",
                    Fill = Color.FromArgb(62, 74, 90),
                    Click = delegate { LoadCustomMaps(); screen = ScreenState.Menu; RebuildUi(); }
                });
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(124f, 14f, 120f, 32f),
                    Text = "Clear Canvas",
                    Fill = Color.FromArgb(192, 57, 43),
                    Click = delegate { StartEditor(); }
                });
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(254f, 14f, 150f, 32f),
                    Text = "Save Custom Map",
                    Fill = Color.FromArgb(41, 128, 185),
                    Click = delegate
                    {
                        FinalizeEditorSpawnsSinks();
                        SaveCustomMap(editorMap);
                        LoadCustomMaps();
                        editorStatus = "Saved custom map (" + editorMap.Name + ")! Click Test Play to try it.";
                    }
                });
                uiButtons.Add(new UiBtn
                {
                    Rect = new RectangleF(414f, 14f, 140f, 32f),
                    Text = "Test Play Map ▶",
                    Fill = Color.FromArgb(39, 174, 96),
                    Click = delegate
                    {
                        FinalizeEditorSpawnsSinks();
                        if (editorMap.Edges.Count > 0)
                            StartMap(editorMap);
                    }
                });
            }
        }

        private void StartEditor()
        {
            editorMap = new MapDef
            {
                Id = "custom_" + DateTime.UtcNow.ToString("HHmmss"),
                World = "Custom",
                Name = "Custom Map " + (customMaps.Count + 1),
                TargetScore = 200,
                TimeLimit = 120f
            };
            editorSelectedNode = -1;
            camX = 0f;
            camY = 0f;
            camZoom = 1f;
            screen = ScreenState.Editor;
            RebuildUi();
        }

        private void FinalizeEditorSpawnsSinks()
        {
            if (editorMap == null) return;
            HashSet<int> hasIn = new HashSet<int>();
            HashSet<int> hasOut = new HashSet<int>();
            foreach (RoadEdge e in editorMap.Edges)
            {
                hasOut.Add(e.From);
                hasIn.Add(e.To);
                e.RebuildGeometry(editorMap.Nodes);
            }
            foreach (RoadNode n in editorMap.Nodes.Values)
            {
                n.IsSpawn = !hasIn.Contains(n.Id) && hasOut.Contains(n.Id);
                n.IsSink = hasIn.Contains(n.Id) && !hasOut.Contains(n.Id);
            }
        }

        private void StartMap(MapDef template)
        {
            activeMap = CloneMap(template);
            outgoing.Clear();
            foreach (int nid in activeMap.Nodes.Keys)
                outgoing[nid] = new List<RoadEdge>();
            foreach (RoadEdge e in activeMap.Edges)
                outgoing[e.From].Add(e);

            vehicles.Clear();
            sparks.Clear();
            inspectedVehicle = null;
            score = 0;
            crashes = 0;
            elapsed = 0f;
            spawnTimer = 0.35f;
            trainTimer = 9f;
            paused = false;
            ended = false;
            won = false;
            endReason = "";
            flash = 0f;
            shake = 0f;
            camX = 0f;
            camY = 0f;
            camZoom = 0.88f;
            screen = ScreenState.Playing;
            RebuildUi();
        }

        private static MapDef CloneMap(MapDef src)
        {
            MapDef m = new MapDef
            {
                Id = src.Id,
                World = src.World,
                Name = src.Name,
                TargetScore = src.TargetScore,
                TimeLimit = src.TimeLimit
            };
            foreach (RoadNode n in src.Nodes.Values)
                m.AddNode(n.Id, n.X, n.Y, n.IsSpawn, n.IsSink, n.IsRail);
            foreach (RoadEdge e in src.Edges)
            {
                if (e.HasCurve)
                    m.AddCurvedEdge(e.From, e.To, e.CtrlX, e.CtrlY, e.HasSignal, e.Signal);
                else
                    m.AddEdge(e.From, e.To, e.HasSignal, e.Signal);
            }
            return m;
        }

        private void ToggleEdgeSignal(RoadEdge e)
        {
            if (!e.HasSignal) return;
            if (e.Signal == SignalColor.Green)
            {
                e.Signal = SignalColor.Yellow;
                e.NextSignal = SignalColor.Red;
                e.SignalTimer = 1.1f;
                SoundBank.PlayClick();
            }
            else if (e.Signal == SignalColor.Red)
            {
                e.Signal = SignalColor.Green;
                e.NextSignal = SignalColor.Green;
                e.SignalTimer = 0f;
                SoundBank.PlayClick();
            }
        }

        private void SetAllSignalsRed()
        {
            if (activeMap == null) return;
            foreach (RoadEdge e in activeMap.Edges)
            {
                if (!e.HasSignal) continue;
                if (e.Signal == SignalColor.Green)
                {
                    e.Signal = SignalColor.Yellow;
                    e.NextSignal = SignalColor.Red;
                    e.SignalTimer = 1.0f;
                }
            }
        }

        private void FlipAllSignals()
        {
            if (activeMap == null) return;
            foreach (RoadEdge e in activeMap.Edges)
            {
                if (e.HasSignal) ToggleEdgeSignal(e);
            }
        }

        private List<RoadEdge> BuildRandomRoute(int startNodeId)
        {
            List<RoadEdge> route = new List<RoadEdge>();
            HashSet<int> visited = new HashSet<int>();
            int cur = startNodeId;
            visited.Add(cur);

            for (int step = 0; step < 32; step++)
            {
                RoadNode node = activeMap.Nodes[cur];
                if (step > 0 && node.IsSink) return route;
                List<RoadEdge> opts;
                if (!outgoing.TryGetValue(cur, out opts) || opts.Count == 0)
                    return step > 0 ? route : null;

                List<RoadEdge> valid = new List<RoadEdge>();
                foreach (RoadEdge e in opts)
                {
                    if (!visited.Contains(e.To)) valid.Add(e);
                }
                if (valid.Count == 0) valid = opts;
                RoadEdge pick = valid[rng.Next(valid.Count)];
                route.Add(pick);
                cur = pick.To;
                visited.Add(cur);
                if (activeMap.Nodes[cur].IsSink) return route;
            }
            return route.Count > 0 ? route : null;
        }

        private void TrySpawnRoadVehicle()
        {
            if (activeMap == null || vehicles.Count >= 60) return;
            List<RoadNode> spawns = new List<RoadNode>();
            foreach (RoadNode n in activeMap.Nodes.Values)
            {
                if (n.IsSpawn && !n.IsRail) spawns.Add(n);
            }
            if (spawns.Count == 0) return;

            RoadNode sp = spawns[rng.Next(spawns.Count)];
            foreach (Vehicle v in vehicles)
            {
                float dx = v.Pos.X - sp.X;
                float dy = v.Pos.Y - sp.Y;
                if (dx * dx + dy * dy < 56f * 56f) return;
            }

            List<RoadEdge> route = BuildRandomRoute(sp.Id);
            if (route == null || route.Count == 0) return;

            double roll = rng.NextDouble();
            VehicleKind kind = VehicleKind.Car;
            float len = 24f, wid = 12f, maxSpd = 142f, patience = 24f;
            Color col = CarPalette[rng.Next(CarPalette.Length)];

            if (roll < 0.14)
            {
                kind = VehicleKind.Taxi;
                col = Color.FromArgb(245, 200, 24);
                maxSpd = 148f;
            }
            else if (roll < 0.25)
            {
                kind = VehicleKind.Bus;
                len = 38f; wid = 14f; maxSpd = 114f; patience = 28f;
                col = Color.FromArgb(41, 128, 185);
            }
            else if (roll < 0.36)
            {
                kind = VehicleKind.Truck;
                len = 40f; wid = 14f; maxSpd = 108f; patience = 28f;
                col = Color.FromArgb(149, 165, 166);
            }
            else if (roll < 0.42)
            {
                kind = VehicleKind.Emergency;
                len = 27f; wid = 13f; maxSpd = 172f; patience = 18f;
                col = Color.FromArgb(245, 248, 252);
            }

            float ang;
            PointF startPos = route[0].Eval(0f, out ang);
            vehicles.Add(new Vehicle
            {
                Id = nextVehicleId++,
                Kind = kind,
                Route = route,
                RouteIndex = 0,
                S = 0f,
                Speed = maxSpd * 0.7f,
                MaxSpeed = maxSpd,
                Length = len,
                Width = wid,
                BodyColor = col,
                Pos = startPos,
                Angle = ang,
                MaxPatience = patience
            });
        }

        private void TrySpawnTrain()
        {
            if (activeMap == null) return;
            foreach (RoadNode n in activeMap.Nodes.Values)
            {
                if (!n.IsSpawn || !n.IsRail) continue;
                List<RoadEdge> route = BuildRandomRoute(n.Id);
                if (route == null || route.Count == 0) continue;
                float ang;
                PointF pos = route[0].Eval(0f, out ang);
                vehicles.Add(new Vehicle
                {
                    Id = nextVehicleId++,
                    Kind = VehicleKind.Train,
                    Route = route,
                    RouteIndex = 0,
                    S = 0f,
                    Speed = 195f,
                    MaxSpeed = 195f,
                    Length = 110f,
                    Width = 16f,
                    BodyColor = Color.FromArgb(211, 84, 0),
                    Pos = pos,
                    Angle = ang,
                    MaxPatience = 999f
                });
                break;
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            double now = clock.Elapsed.TotalSeconds;
            float dt = (float)(now - lastSec);
            lastSec = now;
            if (dt <= 0f) dt = 0.001f;
            if (dt > 0.05f) dt = 0.05f;

            if (Math.Abs(night - nightTarget) > 0.001f)
                night += (nightTarget - night) * Math.Min(1f, dt * 2.5f);
            else
                night = nightTarget;

            if (raining)
            {
                foreach (RainDrop r in rainDrops)
                {
                    r.Y += r.Speed * dt;
                    r.X -= r.Speed * 0.18f * dt;
                    if (r.Y > VIEW_H) { r.Y = -10f; r.X = (float)rng.NextDouble() * (VIEW_W + 120f); }
                }
            }

            if (screen == ScreenState.Playing && !paused && !ended)
                StepGame(dt);

            Invalidate();
        }

        private void StepGame(float dt)
        {
            elapsed += dt;

            // Check Target mode timer
            if (selectedMode == GameMode.Target && elapsed >= activeMap.TimeLimit)
            {
                ended = true;
                won = score >= activeMap.TargetScore;
                endReason = won
                    ? "Target reached in time!"
                    : string.Format("Time expired ({0}/{1} points).", score, activeMap.TargetScore);
                SaveHighScore(activeMap.Id, selectedMode, score);
                return;
            }

            // Step traffic signal yellow transitions
            foreach (RoadEdge edge in activeMap.Edges)
            {
                if (edge.Signal == SignalColor.Yellow)
                {
                    edge.SignalTimer -= dt;
                    if (edge.SignalTimer <= 0f)
                        edge.Signal = edge.NextSignal;
                }
            }

            // Optional automatic timed phase controller
            if (autoPhases)
            {
                autoPhaseTimer -= dt;
                if (autoPhaseTimer <= 0f)
                {
                    autoPhaseStep = (autoPhaseStep + 1) % 4;
                    if (autoPhaseStep == 0) { ApplyAutoPhaseAxis(true); autoPhaseTimer = 6.0f; }
                    else if (autoPhaseStep == 1) { SetAllSignalsRed(); autoPhaseTimer = 1.7f; }
                    else if (autoPhaseStep == 2) { ApplyAutoPhaseAxis(false); autoPhaseTimer = 6.0f; }
                    else { SetAllSignalsRed(); autoPhaseTimer = 1.7f; }
                }
            }

            // Escalating traffic spawn
            float ramp = selectedMode == GameMode.HighScore ? (1f + elapsed / 95f) : 1.1f;
            float interval = Math.Max(0.32f, 1.35f / (trafficScale * ramp));
            spawnTimer -= dt;
            if (spawnTimer <= 0f)
            {
                TrySpawnRoadVehicle();
                spawnTimer = interval * (0.65f + (float)rng.NextDouble() * 0.7f);
            }

            trainTimer -= dt;
            if (trainTimer <= 0f)
            {
                TrySpawnTrain();
                trainTimer = 16f + (float)rng.NextDouble() * 10f;
            }

            // Step vehicles
            for (int i = vehicles.Count - 1; i >= 0; i--)
            {
                Vehicle v = vehicles[i];
                v.StrobeTimer += dt * 9f;

                if (v.Crashed)
                {
                    v.CrashTimer -= dt;
                    if (v.CrashTimer <= 0f)
                    {
                        if (inspectedVehicle == v) inspectedVehicle = null;
                        vehicles.RemoveAt(i);
                    }
                    continue;
                }

                RoadEdge curEdge = v.Route[v.RouteIndex];
                float target = v.ManualStop ? 0f : v.MaxSpeed;

                if (v.Kind != VehicleKind.Train)
                {
                    // Obey signal near end of current edge
                    if (curEdge.HasSignal && curEdge.Signal != SignalColor.Green)
                    {
                        float stopS = Math.Max(0f, curEdge.Length - v.Length * 0.5f - 10f);
                        if (v.S <= stopS + 3f)
                            target = Math.Min(target, Math.Max(0f, (stopS - v.S) * 6f));
                    }
                    // Look ahead to next edge's signal if close
                    else if (v.RouteIndex + 1 < v.Route.Count)
                    {
                        RoadEdge nxt = v.Route[v.RouteIndex + 1];
                        if (nxt.HasSignal && nxt.Signal != SignalColor.Green)
                        {
                            float rem = (curEdge.Length - v.S) + Math.Max(0f, nxt.Length - v.Length * 0.5f - 10f);
                            if (rem < 55f)
                                target = Math.Min(target, Math.Max(0f, rem * 5.5f));
                        }
                    }

                    // Car-following: exact 1D path gap on current & next edge + 2D forward cone
                    float cosA = (float)Math.Cos(v.Angle);
                    float sinA = (float)Math.Sin(v.Angle);
                    RoadEdge nextEdge = (v.RouteIndex + 1 < v.Route.Count) ? v.Route[v.RouteIndex + 1] : null;
                    foreach (Vehicle o in vehicles)
                    {
                        if (o == v) continue;
                        float minGap = (v.Length + o.Length) * 0.5f + 10f;
                        RoadEdge oEdge = o.Route[o.RouteIndex];

                        if (oEdge == curEdge && o.S > v.S)
                        {
                            float ds = o.S - v.S - minGap;
                            if (ds < 34f)
                                target = Math.Min(target, Math.Max(0f, ds * 6f));
                            continue;
                        }
                        if (nextEdge != null && oEdge == nextEdge)
                        {
                            float ds = (curEdge.Length - v.S) + o.S - minGap;
                            if (ds < 34f)
                                target = Math.Min(target, Math.Max(0f, ds * 6f));
                            continue;
                        }

                        float rx = o.Pos.X - v.Pos.X;
                        float ry = o.Pos.Y - v.Pos.Y;
                        float dx = rx * cosA + ry * sinA;
                        float dy = -rx * sinA + ry * cosA;
                        if (dx > 0f && dx < minGap + 28f && Math.Abs(dy) < (v.Width + o.Width) * 0.55f)
                        {
                            float headingDot = (float)(Math.Cos(v.Angle) * Math.Cos(o.Angle) + Math.Sin(v.Angle) * Math.Sin(o.Angle));
                            if (headingDot > 0.30f || selectedMode == GameMode.Simulation)
                                target = Math.Min(target, Math.Max(0f, (dx - minGap) * 6f));
                        }
                    }
                }

                v.Braking = target < v.Speed - 8f || target < 4f;
                if (target > v.Speed)
                    v.Speed = Math.Min(target, v.Speed + 330f * dt);
                else
                    v.Speed = Math.Max(target, v.Speed - 560f * dt);

                // Driver patience when stuck waiting
                if (v.Speed < 8f && v.Kind != VehicleKind.Train)
                {
                    v.WaitTime += dt;
                    if (!v.Honked && v.WaitTime >= v.MaxPatience * 0.65f && selectedMode != GameMode.Simulation)
                    {
                        v.Honked = true;
                        SoundBank.PlayHorn();
                    }
                    if (selectedMode != GameMode.Simulation && v.WaitTime >= v.MaxPatience)
                    {
                        ended = true;
                        won = false;
                        endReason = "A waiting driver lost all patience at a red light!";
                        SaveHighScore(activeMap.Id, selectedMode, score);
                        SoundBank.PlayCrash();
                        return;
                    }
                }
                else
                {
                    v.WaitTime = Math.Max(0f, v.WaitTime - dt * 2.2f);
                    if (v.WaitTime < 2f) v.Honked = false;
                }

                // Advance along route edges
                float move = v.Speed * dt;
                while (move > 0f && v.RouteIndex < v.Route.Count)
                {
                    RoadEdge ce = v.Route[v.RouteIndex];
                    float left = ce.Length - v.S;
                    if (move < left)
                    {
                        v.S += move;
                        move = 0f;
                    }
                    else
                    {
                        move -= left;
                        v.RouteIndex++;
                        v.S = 0f;
                    }
                }

                if (v.RouteIndex >= v.Route.Count)
                {
                    int pts = v.Kind == VehicleKind.Emergency ? 25 : (v.Kind == VehicleKind.Bus || v.Kind == VehicleKind.Truck ? 15 : (v.Kind == VehicleKind.Train ? 30 : 10));
                    score += pts;
                    SaveHighScore(activeMap.Id, selectedMode, score);
                    if (inspectedVehicle == v) inspectedVehicle = null;
                    vehicles.RemoveAt(i);

                    if (selectedMode == GameMode.Target && score >= activeMap.TargetScore)
                    {
                        ended = true;
                        won = true;
                        endReason = "Level Passed! Target score achieved!";
                        SoundBank.PlayWin();
                        return;
                    }
                }
                else
                {
                    float ang;
                    v.Pos = v.Route[v.RouteIndex].Eval(v.S, out ang);
                    v.Angle = ang;
                }
            }

            // Collisions (disabled in Simulation mode per tutorial rules)
            if (selectedMode != GameMode.Simulation)
            {
                for (int a = 0; a < vehicles.Count; a++)
                {
                    Vehicle va = vehicles[a];
                    if (va.Crashed) continue;
                    RoadEdge ea = va.Route[va.RouteIndex];
                    float ca = (float)Math.Cos(va.Angle);
                    float sa = (float)Math.Sin(va.Angle);
                    for (int b = a + 1; b < vehicles.Count; b++)
                    {
                        Vehicle vb = vehicles[b];
                        if (vb.Crashed) continue;
                        if (va.Kind == VehicleKind.Train && vb.Kind == VehicleKind.Train) continue;

                        RoadEdge eb = vb.Route[vb.RouteIndex];
                        // Vehicles on the same edge, consecutive connected edges, or diverging from the same approach port follow in-lane rather than colliding
                        if (ea == eb || ea.To == eb.From || eb.To == ea.From || ea.From == eb.From) continue;

                        float rx = vb.Pos.X - va.Pos.X;
                        float ry = vb.Pos.Y - va.Pos.Y;
                        float dx = rx * ca + ry * sa;
                        float dy = -rx * sa + ry * ca;
                        float limX = (va.Length + vb.Length) * 0.42f;
                        float limY = (va.Width + vb.Width) * 0.42f;
                        if (Math.Abs(dx) < limX && Math.Abs(dy) < limY)
                        {
                            va.Crashed = true; va.CrashTimer = 2.4f;
                            vb.Crashed = true; vb.CrashTimer = 2.4f;
                            crashes++;
                            flash = 0.38f;
                            shake = 14f;
                            SoundBank.PlayCrash();
                            SpawnSparks((va.Pos.X + vb.Pos.X) * 0.5f, (va.Pos.Y + vb.Pos.Y) * 0.5f);

                            if (selectedMode == GameMode.HighScore || crashes >= 3)
                            {
                                ended = true;
                                won = false;
                                endReason = selectedMode == GameMode.HighScore
                                    ? "Collision in the intersection!"
                                    : "3 collisions occurred before reaching the target!";
                                SaveHighScore(activeMap.Id, selectedMode, score);
                                return;
                            }
                        }
                    }
                }
            }

            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                Spark sp = sparks[i];
                sp.P = new PointF(sp.P.X + sp.V.X * dt, sp.P.Y + sp.V.Y * dt);
                sp.V = new PointF(sp.V.X * 0.91f, sp.V.Y * 0.91f);
                sp.Life -= dt;
                if (sp.Life <= 0f) sparks.RemoveAt(i);
            }
            if (shake > 0f) shake = Math.Max(0f, shake - dt * 30f);
            if (flash > 0f) flash = Math.Max(0f, flash - dt);
        }

        private void SpawnSparks(float x, float y)
        {
            for (int i = 0; i < 28; i++)
            {
                double a = rng.NextDouble() * Math.PI * 2.0;
                float sp = 45f + (float)rng.NextDouble() * 190f;
                sparks.Add(new Spark
                {
                    P = new PointF(x, y),
                    V = new PointF((float)Math.Cos(a) * sp, (float)Math.Sin(a) * sp),
                    Life = 0.5f + (float)rng.NextDouble() * 0.55f,
                    C = rng.NextDouble() < 0.5 ? Color.FromArgb(255, 170, 30) : Color.FromArgb(255, 65, 50)
                });
            }
        }

        private void OnMouseDownHandler(object sender, MouseEventArgs e)
        {
            PointF u = ScreenToUi(e.Location);
            mouseUi = u;
            mouseWorld = UiToWorld(u);

            if (e.Button == MouseButtons.Right || e.Button == MouseButtons.Middle)
            {
                if (screen == ScreenState.Editor && e.Button == MouseButtons.Right)
                {
                    HandleEditorRightClick(mouseWorld);
                    return;
                }
                rightDragging = true;
                lastMousePx = e.Location;
                return;
            }

            if (e.Button != MouseButtons.Left) return;

            // End-of-game modal button
            if (screen == ScreenState.Playing && ended)
            {
                RectangleF againBtn = new RectangleF(VIEW_W * 0.5f - 165f, VIEW_H * 0.5f + 64f, 155f, 40f);
                RectangleF mapsBtn = new RectangleF(VIEW_W * 0.5f + 10f, VIEW_H * 0.5f + 64f, 155f, 40f);
                if (againBtn.Contains(u)) { StartMap(activeMap); return; }
                if (mapsBtn.Contains(u)) { screen = ScreenState.LevelSelect; RebuildUi(); return; }
            }

            foreach (UiBtn b in uiButtons)
            {
                if (b.Rect.Contains(u))
                {
                    b.Click();
                    return;
                }
            }

            if (screen == ScreenState.Playing && !ended && u.Y > 74f)
            {
                // 1. Check signal hit (and begin swipe gesture across signals!)
                swipedSignals.Clear();
                leftSwiping = true;
                if (TrySwipeSignalAt(mouseWorld)) return;

                // 2. Check vehicle click (inspect planned route & toggle hold/stop)
                foreach (Vehicle v in vehicles)
                {
                    float dx = mouseWorld.X - v.Pos.X;
                    float dy = mouseWorld.Y - v.Pos.Y;
                    if (dx * dx + dy * dy <= 22f * 22f)
                    {
                        if (inspectedVehicle == v)
                            v.ManualStop = !v.ManualStop;
                        else
                            inspectedVehicle = v;
                        return;
                    }
                }
                inspectedVehicle = null;
            }
            else if (screen == ScreenState.Editor && u.Y > 56f)
            {
                HandleEditorLeftClick(mouseWorld);
            }
        }

        private bool TrySwipeSignalAt(PointF w)
        {
            if (activeMap == null) return false;
            bool hit = false;
            foreach (RoadEdge edge in activeMap.Edges)
            {
                if (!edge.HasSignal || swipedSignals.Contains(edge.Id)) continue;
                float dx = w.X - edge.SignalPos.X;
                float dy = w.Y - edge.SignalPos.Y;
                if (dx * dx + dy * dy <= 20f * 20f)
                {
                    swipedSignals.Add(edge.Id);
                    ToggleEdgeSignal(edge);
                    hit = true;
                }
            }
            return hit;
        }

        private void HandleEditorLeftClick(PointF w)
        {
            // Snap to 20px grid
            float gx = (float)Math.Round(w.X / 20f) * 20f;
            float gy = (float)Math.Round(w.Y / 20f) * 20f;

            int hitNode = -1;
            foreach (RoadNode n in editorMap.Nodes.Values)
            {
                float dx = w.X - n.X;
                float dy = w.Y - n.Y;
                if (dx * dx + dy * dy <= 22f * 22f) { hitNode = n.Id; break; }
            }

            if (hitNode == -1)
            {
                int newId = editorMap.Nodes.Count + 1;
                while (editorMap.Nodes.ContainsKey(newId)) newId++;
                editorMap.AddNode(newId, gx, gy, false, false, false);
                FinalizeEditorSpawnsSinks();
                editorSelectedNode = newId;
            }
            else
            {
                if (editorSelectedNode == -1 || editorSelectedNode == hitNode)
                {
                    editorSelectedNode = hitNode;
                }
                else
                {
                    editorMap.AddEdge(editorSelectedNode, hitNode, true, SignalColor.Green);
                    FinalizeEditorSpawnsSinks();
                    editorSelectedNode = hitNode;
                }
            }
        }

        private void HandleEditorRightClick(PointF w)
        {
            foreach (RoadEdge e in editorMap.Edges)
            {
                float ang;
                PointF mid = e.Eval(e.Length * 0.5f, out ang);
                float dx = w.X - mid.X;
                float dy = w.Y - mid.Y;
                float sdx = w.X - e.SignalPos.X;
                float sdy = w.Y - e.SignalPos.Y;
                if (dx * dx + dy * dy <= 26f * 26f || sdx * sdx + sdy * sdy <= 24f * 24f)
                {
                    if (!e.HasSignal) { e.HasSignal = true; e.Signal = SignalColor.Green; }
                    else if (e.Signal == SignalColor.Green) e.Signal = SignalColor.Red;
                    else e.HasSignal = false;
                    return;
                }
            }
        }

        private void OnMouseMoveHandler(object sender, MouseEventArgs e)
        {
            mouseUi = ScreenToUi(e.Location);
            mouseWorld = UiToWorld(mouseUi);

            if (rightDragging)
            {
                float s, ox, oy;
                ComputeUiViewport(out s, out ox, out oy);
                float dx = (e.Location.X - lastMousePx.X) / (s * camZoom);
                float dy = (e.Location.Y - lastMousePx.Y) / (s * camZoom);
                camX -= dx;
                camY -= dy;
                lastMousePx = e.Location;
            }
            else if (leftSwiping && screen == ScreenState.Playing && !ended)
            {
                TrySwipeSignalAt(mouseWorld);
            }
        }

        private void OnMouseUpHandler(object sender, MouseEventArgs e)
        {
            rightDragging = false;
            leftSwiping = false;
            swipedSignals.Clear();
        }

        private void OnMouseWheelHandler(object sender, MouseEventArgs e)
        {
            if (screen != ScreenState.Playing && screen != ScreenState.Editor) return;
            float factor = e.Delta > 0 ? 1.12f : (1f / 1.12f);
            camZoom = Math.Max(0.45f, Math.Min(2.2f, camZoom * factor));
        }

        private void OnKeyDownHandler(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.F11)
            {
                if (FormBorderStyle == FormBorderStyle.None)
                {
                    FormBorderStyle = FormBorderStyle.Sizable;
                    WindowState = FormWindowState.Normal;
                }
                else
                {
                    FormBorderStyle = FormBorderStyle.None;
                    WindowState = FormWindowState.Maximized;
                }
                return;
            }
            if (e.KeyCode == Keys.Escape)
            {
                if (FormBorderStyle == FormBorderStyle.None)
                {
                    FormBorderStyle = FormBorderStyle.Sizable;
                    WindowState = FormWindowState.Normal;
                }
                else if (screen == ScreenState.Playing)
                {
                    screen = ScreenState.LevelSelect;
                    RebuildUi();
                }
                else if (screen != ScreenState.Menu)
                {
                    screen = ScreenState.Menu;
                    RebuildUi();
                }
                return;
            }

            if (screen == ScreenState.Playing)
            {
                if (e.KeyCode == Keys.Space) { FlipAllSignals(); SoundBank.PlayClick(); }
                else if (e.KeyCode == Keys.X) { SetAllSignalsRed(); SoundBank.PlayClick(); }
                else if (e.KeyCode == Keys.A)
                {
                    autoPhases = !autoPhases;
                    if (autoPhases) { autoPhaseStep = 0; autoPhaseTimer = 5.5f; ApplyAutoPhaseAxis(true); }
                    SoundBank.PlayClick();
                    RebuildUi();
                }
                else if (e.KeyCode == Keys.M) { SoundBank.Muted = !SoundBank.Muted; RebuildUi(); }
                else if (e.KeyCode == Keys.N) nightTarget = nightTarget > 0.5f ? 0f : 1f;
                else if (e.KeyCode == Keys.W) raining = !raining;
                else if (e.KeyCode == Keys.P) { paused = !paused; RebuildUi(); }
                else if (e.KeyCode == Keys.R) StartMap(activeMap);
                else if (e.KeyCode == Keys.C) { camX = 0f; camY = 0f; camZoom = 0.88f; }
                else if (e.KeyCode == Keys.Oemplus || e.KeyCode == Keys.Add)
                {
                    trafficScale = Math.Min(2.5f, trafficScale + 0.25f);
                    RebuildUi();
                }
                else if (e.KeyCode == Keys.OemMinus || e.KeyCode == Keys.Subtract)
                {
                    trafficScale = Math.Max(0.5f, trafficScale - 0.25f);
                    RebuildUi();
                }
                else if (e.KeyCode == Keys.Left) camX -= 36f / camZoom;
                else if (e.KeyCode == Keys.Right) camX += 36f / camZoom;
                else if (e.KeyCode == Keys.Up) camY -= 36f / camZoom;
                else if (e.KeyCode == Keys.Down) camY += 36f / camZoom;
            }
        }

        private static Color LerpColor(Color a, Color b, float t)
        {
            if (t < 0f) t = 0f;
            if (t > 1f) t = 1f;
            return Color.FromArgb(
                (int)(a.R + (b.R - a.R) * t),
                (int)(a.G + (b.G - a.G) * t),
                (int)(a.B + (b.B - a.B) * t));
        }

        private static string FmtTime(float sec)
        {
            if (sec < 0f) sec = 0f;
            int m = (int)(sec / 60f);
            int s = (int)(sec % 60f);
            return m + ":" + (s < 10 ? "0" : "") + s;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.FromArgb(14, 19, 26));

            float scale, ox, oy;
            ComputeUiViewport(out scale, out ox, out oy);
            GraphicsState root = g.Save();
            g.TranslateTransform(ox, oy);
            g.ScaleTransform(scale, scale);
            g.SetClip(new RectangleF(0f, 0f, VIEW_W, VIEW_H));

            if (screen == ScreenState.Menu)
                DrawMenu(g);
            else if (screen == ScreenState.LevelSelect)
                DrawLevelSelect(g);
            else if (screen == ScreenState.Playing)
                DrawPlaying(g);
            else if (screen == ScreenState.Editor)
                DrawEditor(g);

            DrawButtons(g);
            g.Restore(root);
        }

        private void DrawButtons(Graphics g)
        {
            StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            foreach (UiBtn b in uiButtons)
            {
                bool hov = b.Rect.Contains(mouseUi);
                Color c = hov ? LerpColor(b.Fill, Color.White, 0.18f) : b.Fill;
                using (SolidBrush br = new SolidBrush(c))
                    g.FillRectangle(br, b.Rect);
                using (Pen p = new Pen(Color.FromArgb(140, 255, 255, 255), hov ? 1.8f : 1f))
                    g.DrawRectangle(p, b.Rect.X, b.Rect.Y, b.Rect.Width, b.Rect.Height);
                g.DrawString(b.Text, fBtn, Brushes.White, b.Rect, sf);
            }
        }

        private void DrawMenu(Graphics g)
        {
            using (LinearGradientBrush bg = new LinearGradientBrush(
                new RectangleF(0f, 0f, VIEW_W, VIEW_H),
                Color.FromArgb(24, 38, 52), Color.FromArgb(14, 20, 28), 90f))
            {
                g.FillRectangle(bg, 0f, 0f, VIEW_W, VIEW_H);
            }

            // Decorative stylized intersection backdrop
            using (Pen roadPen = new Pen(Color.FromArgb(40, 255, 255, 255), 54f))
            {
                g.DrawLine(roadPen, 0f, 210f, VIEW_W, 210f);
                g.DrawLine(roadPen, 220f, 0f, 220f, VIEW_H);
                g.DrawLine(roadPen, VIEW_W - 220f, 0f, VIEW_W - 220f, VIEW_H);
            }

            StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("INTERSECTION CONTROLLER", fHero, Brushes.White, new RectangleF(0f, 110f, VIEW_W, 54f), sf);
            using (SolidBrush subBr = new SolidBrush(Color.FromArgb(180, 215, 240)))
            {
                g.DrawString(
                    "Windows 7 / 10 / 11 PC Edition  ·  100% Ad-Free  ·  Multi-Intersection Maps, Rail Crossings & Map Editor",
                    fSub, subBr, new RectangleF(0f, 168f, VIEW_W, 32f), sf);
                g.DrawString(
                    "Click or drag across traffic lights to switch green/red  ·  Right-drag to pan  ·  Scroll wheel to zoom  ·  F11 Fullscreen",
                    fSmall, subBr, new RectangleF(0f, 610f, VIEW_W, 28f), sf);
            }
        }

        private void DrawLevelSelect(Graphics g)
        {
            using (SolidBrush bg = new SolidBrush(Color.FromArgb(20, 27, 36)))
                g.FillRectangle(bg, 0f, 0f, VIEW_W, VIEW_H);

            g.DrawString("Select Map & Game Mode", fCardTitle, Brushes.White, 156f, 29f);

            List<MapDef> combined = new List<MapDef>(allMaps);
            combined.AddRange(customMaps);

            for (int i = 0; i < combined.Count && i < 12; i++)
            {
                MapDef m = combined[i];
                int col = i % 4;
                int row = i / 4;
                float x = 36f + col * 254f;
                float y = 104f + row * 182f;
                RectangleF card = new RectangleF(x, y, 234f, 160f);

                using (SolidBrush cb = new SolidBrush(Color.FromArgb(30, 40, 54)))
                    g.FillRectangle(cb, card);
                using (Pen cp = new Pen(Color.FromArgb(75, 100, 130), 1f))
                    g.DrawRectangle(cp, card.X, card.Y, card.Width, card.Height);

                using (SolidBrush worldTag = new SolidBrush(Color.FromArgb(145, 195, 245)))
                    g.DrawString(m.World.ToUpperInvariant(), fSmall, worldTag, x + 12f, y + 10f);

                g.DrawString(m.Name, fCardTitle, Brushes.White, x + 12f, y + 30f);

                int hs = GetHighScore(m.Id, selectedMode);
                string meta = selectedMode == GameMode.Target
                    ? string.Format("Target: {0} pts in {1}   Best: {2}", m.TargetScore, FmtTime(m.TimeLimit), hs)
                    : string.Format("Signals: {0}   Local Best: {1}", CountSignals(m), hs);
                g.DrawString(meta, fSmall, Brushes.Silver, x + 12f, y + 64f);
                g.DrawString("Nodes: " + m.Nodes.Count + "  ·  Lanes: " + m.Edges.Count, fSmall, Brushes.Gray, x + 12f, y + 86f);
            }
        }

        private static int CountSignals(MapDef m)
        {
            int c = 0;
            foreach (RoadEdge e in m.Edges) if (e.HasSignal) c++;
            return c;
        }

        private void DrawWorldMap(Graphics g, MapDef map, bool showEditorNodes)
        {
            Color grass = LerpColor(Color.FromArgb(43, 76, 40), Color.FromArgb(14, 24, 20), night);
            Color shoulder = LerpColor(Color.FromArgb(95, 100, 108), Color.FromArgb(44, 47, 56), night);
            Color asphalt = LerpColor(Color.FromArgb(58, 60, 66), Color.FromArgb(32, 34, 42), night);
            Color laneMark = LerpColor(Color.FromArgb(210, 210, 190), Color.FromArgb(120, 120, 112), night);

            using (SolidBrush gb = new SolidBrush(grass))
                g.FillRectangle(gb, -4000f, -4000f, 8000f, 8000f);

            // Road shoulders
            using (Pen shPen = new Pen(shoulder, 30f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                foreach (RoadEdge e in map.Edges)
                {
                    if (!e.IsRail && e.Samples.Count >= 2)
                        g.DrawLines(shPen, e.Samples.ToArray());
                }
            }

            // Road asphalt
            using (Pen rdPen = new Pen(asphalt, 24f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                foreach (RoadEdge e in map.Edges)
                {
                    if (!e.IsRail && e.Samples.Count >= 2)
                        g.DrawLines(rdPen, e.Samples.ToArray());
                }
            }

            // Subtle lane direction dashes & stop bars
            using (Pen dashPen = new Pen(Color.FromArgb(90, laneMark), 1.5f) { DashPattern = new float[] { 6f, 8f } })
            using (Pen stopPen = new Pen(Color.FromArgb(225, 245, 245, 240), 3.5f))
            {
                foreach (RoadEdge e in map.Edges)
                {
                    if (e.IsRail || e.Samples.Count < 2) continue;
                    g.DrawLines(dashPen, e.Samples.ToArray());

                    if (e.HasSignal)
                    {
                        float ang;
                        PointF sp = e.Eval(Math.Max(0f, e.Length - 18f), out ang);
                        float nx = -(float)Math.Sin(ang) * 9f;
                        float ny = (float)Math.Cos(ang) * 9f;
                        g.DrawLine(stopPen, sp.X - nx, sp.Y - ny, sp.X + nx, sp.Y + ny);
                    }
                }
            }

            // Rail tracks
            using (Pen tiePen = new Pen(Color.FromArgb(92, 68, 48), 16f) { DashPattern = new float[] { 0.35f, 0.55f } })
            using (Pen railPen = new Pen(Color.FromArgb(180, 188, 196), 2.5f))
            {
                foreach (RoadEdge e in map.Edges)
                {
                    if (!e.IsRail || e.Samples.Count < 2) continue;
                    g.DrawLines(tiePen, e.Samples.ToArray());
                    PointF a = e.Samples[0];
                    PointF b = e.Samples[e.Samples.Count - 1];
                    float ang = (float)Math.Atan2(b.Y - a.Y, b.X - a.X);
                    float nx = -(float)Math.Sin(ang) * 5f;
                    float ny = (float)Math.Cos(ang) * 5f;
                    g.DrawLine(railPen, a.X - nx, a.Y - ny, b.X - nx, b.Y - ny);
                    g.DrawLine(railPen, a.X + nx, a.Y + ny, b.X + nx, b.Y + ny);
                }
            }

            // Highlight planned path of inspected vehicle
            if (inspectedVehicle != null && !inspectedVehicle.Crashed)
            {
                using (Pen routePen = new Pen(Color.FromArgb(190, 52, 225, 255), 5f) { DashPattern = new float[] { 3f, 2f } })
                {
                    for (int i = inspectedVehicle.RouteIndex; i < inspectedVehicle.Route.Count; i++)
                    {
                        RoadEdge re = inspectedVehicle.Route[i];
                        if (re.Samples.Count >= 2)
                            g.DrawLines(routePen, re.Samples.ToArray());
                    }
                }
            }

            if (showEditorNodes)
            {
                foreach (RoadNode n in map.Nodes.Values)
                {
                    Color nc = n.Id == editorSelectedNode
                        ? Color.FromArgb(241, 196, 15)
                        : (n.IsSpawn ? Color.FromArgb(46, 204, 113) : (n.IsSink ? Color.FromArgb(231, 76, 60) : Color.FromArgb(52, 152, 219)));
                    using (SolidBrush nb = new SolidBrush(nc))
                        g.FillEllipse(nb, n.X - 9f, n.Y - 9f, 18f, 18f);
                    g.DrawEllipse(Pens.White, n.X - 9f, n.Y - 9f, 18f, 18f);
                }
            }
        }

        private void DrawSignals(Graphics g, MapDef map)
        {
            foreach (RoadEdge e in map.Edges)
            {
                if (!e.HasSignal) continue;
                Color c = e.Signal == SignalColor.Green
                    ? Color.FromArgb(46, 255, 120)
                    : (e.Signal == SignalColor.Yellow ? Color.FromArgb(255, 212, 42) : Color.FromArgb(255, 62, 58));

                float sx = e.SignalPos.X;
                float sy = e.SignalPos.Y;
                float dx = mouseWorld.X - sx;
                float dy = mouseWorld.Y - sy;
                bool hov = dx * dx + dy * dy <= 20f * 20f;

                using (SolidBrush glow = new SolidBrush(Color.FromArgb(65, c)))
                    g.FillEllipse(glow, sx - 17f, sy - 17f, 34f, 34f);
                using (SolidBrush box = new SolidBrush(Color.FromArgb(26, 30, 38)))
                    g.FillEllipse(box, sx - 11f, sy - 11f, 22f, 22f);
                using (Pen ring = new Pen(hov ? Color.White : Color.FromArgb(130, 145, 165), hov ? 2.2f : 1.2f))
                    g.DrawEllipse(ring, sx - 11f, sy - 11f, 22f, 22f);
                using (SolidBrush lamp = new SolidBrush(c))
                    g.FillEllipse(lamp, sx - 7f, sy - 7f, 14f, 14f);
            }
        }

        private void DrawVehicles(Graphics g)
        {
            if (night > 0.12f)
            {
                int a = (int)(62f * night);
                using (SolidBrush coneBr = new SolidBrush(Color.FromArgb(a, 255, 248, 195)))
                {
                    foreach (Vehicle v in vehicles)
                    {
                        if (v.Crashed) continue;
                        GraphicsState st = g.Save();
                        g.TranslateTransform(v.Pos.X, v.Pos.Y);
                        g.RotateTransform(v.Angle * 180f / (float)Math.PI);
                        PointF[] cone = new PointF[]
                        {
                            new PointF(v.Length * 0.5f, -v.Width * 0.35f),
                            new PointF(v.Length * 0.5f + 56f, -19f),
                            new PointF(v.Length * 0.5f + 56f, 19f),
                            new PointF(v.Length * 0.5f, v.Width * 0.35f)
                        };
                        g.FillPolygon(coneBr, cone);
                        g.Restore(st);
                    }
                }
            }

            using (SolidBrush sh = new SolidBrush(Color.FromArgb(80, 0, 0, 0)))
            using (SolidBrush win = new SolidBrush(Color.FromArgb(195, 26, 36, 48)))
            using (SolidBrush hl = new SolidBrush(Color.FromArgb(255, 250, 210)))
            using (SolidBrush brk = new SolidBrush(Color.FromArgb(255, 48, 38)))
            {
                foreach (Vehicle v in vehicles)
                {
                    GraphicsState st = g.Save();
                    g.TranslateTransform(v.Pos.X, v.Pos.Y);
                    g.RotateTransform(v.Angle * 180f / (float)Math.PI);

                    float hlx = v.Length * 0.5f;
                    float hly = v.Width * 0.5f;

                    g.FillRectangle(sh, -hlx + 2f, -hly + 2f, v.Length, v.Width);

                    Color bodyCol = v.Crashed ? Color.FromArgb(65, 65, 68) : v.BodyColor;
                    using (SolidBrush bb = new SolidBrush(bodyCol))
                        g.FillRectangle(bb, -hlx, -hly, v.Length, v.Width);

                    if (v.Kind == VehicleKind.Truck && !v.Crashed)
                    {
                        using (SolidBrush cab = new SolidBrush(Color.FromArgb(210, 75, 60)))
                            g.FillRectangle(cab, hlx - 11f, -hly, 11f, v.Width);
                    }
                    else
                    {
                        g.FillRectangle(win, -hlx * 0.3f, -hly * 0.72f, v.Length * 0.42f, v.Width * 0.72f);
                    }

                    if (v.Kind == VehicleKind.Taxi && !v.Crashed)
                        g.FillRectangle(Brushes.Black, -3f, -3f, 6f, 6f);

                    if (v.Kind == VehicleKind.Emergency && !v.Crashed)
                    {
                        bool flip = ((int)v.StrobeTimer % 2) == 0;
                        g.FillRectangle(flip ? Brushes.Red : Brushes.DodgerBlue, -3f, -hly * 0.6f, 5f, hly * 0.55f);
                        g.FillRectangle(flip ? Brushes.DodgerBlue : Brushes.Red, -3f, 0.5f, 5f, hly * 0.55f);
                    }

                    g.FillRectangle(hl, hlx - 2.2f, -hly + 1.2f, 2.2f, 2.5f);
                    g.FillRectangle(hl, hlx - 2.2f, hly - 3.7f, 2.2f, 2.5f);
                    if (v.Braking)
                    {
                        g.FillRectangle(brk, -hlx, -hly + 1.2f, 2.6f, 3f);
                        g.FillRectangle(brk, -hlx, hly - 4.2f, 2.6f, 3f);
                    }

                    if (inspectedVehicle == v)
                    {
                        using (Pen sel = new Pen(Color.Cyan, 2f))
                            g.DrawRectangle(sel, -hlx - 3f, -hly - 3f, v.Length + 6f, v.Width + 6f);
                    }

                    g.Restore(st);

                    // Patience warning arc when waiting > 3.5s
                    if (!v.Crashed && v.WaitTime > 3.5f && selectedMode != GameMode.Simulation)
                    {
                        float frac = Math.Min(1f, (v.WaitTime - 3.5f) / (v.MaxPatience - 3.5f));
                        Color pc = frac < 0.5f
                            ? LerpColor(Color.LimeGreen, Color.Gold, frac * 2f)
                            : LerpColor(Color.Gold, Color.Red, (frac - 0.5f) * 2f);
                        using (Pen pp = new Pen(pc, 3f))
                            g.DrawArc(pp, v.Pos.X - 11f, v.Pos.Y - 24f, 22f, 22f, -90f, 360f * (1f - frac));
                    }
                }
            }
        }

        private void DrawPlaying(Graphics g)
        {
            float sx = 0f, sy = 0f;
            if (shake > 0f)
            {
                sx = ((float)rng.NextDouble() * 2f - 1f) * shake * 0.5f;
                sy = ((float)rng.NextDouble() * 2f - 1f) * shake * 0.5f;
            }

            GraphicsState worldState = g.Save();
            g.TranslateTransform(VIEW_W * 0.5f + sx, VIEW_H * 0.5f + 22f + sy);
            g.ScaleTransform(camZoom, camZoom);
            g.TranslateTransform(-camX, -camY);

            DrawWorldMap(g, activeMap, false);
            DrawVehicles(g);
            DrawSignals(g, activeMap);

            foreach (Spark sp in sparks)
            {
                int a = Math.Max(0, Math.Min(255, (int)(sp.Life * 255f)));
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(a, sp.C)))
                    g.FillEllipse(sb, sp.P.X - 3f, sp.P.Y - 3f, 6f, 6f);
            }

            g.Restore(worldState);

            if (raining)
            {
                using (Pen rp = new Pen(Color.FromArgb(105, 175, 215, 255), 1.3f))
                {
                    foreach (RainDrop r in rainDrops)
                        g.DrawLine(rp, r.X, r.Y, r.X - 4f, r.Y + 15f);
                }
            }

            if (flash > 0f)
            {
                int fa = Math.Max(0, Math.Min(175, (int)(flash * 360f)));
                using (SolidBrush fb = new SolidBrush(Color.FromArgb(fa, 255, 55, 42)))
                    g.FillRectangle(fb, 0f, 0f, VIEW_W, VIEW_H);
            }

            // Top HUD bar
            using (SolidBrush bar = new SolidBrush(Color.FromArgb(215, 14, 19, 27)))
                g.FillRectangle(bar, 0f, 0f, VIEW_W, 74f);

            int hs = GetHighScore(activeMap.Id, selectedMode);
            string modeStr = selectedMode == GameMode.Target
                ? string.Format("Target: {0}/{1}   Time Left: {2}   Crashes: {3}/3", score, activeMap.TargetScore, FmtTime(activeMap.TimeLimit - elapsed), crashes)
                : (selectedMode == GameMode.HighScore
                    ? string.Format("Score: {0}   High Score: {1}   Time: {2}", score, Math.Max(score, hs), FmtTime(elapsed))
                    : string.Format("Simulation Score: {0}   Active Vehicles: {1}   Time: {2}", score, vehicles.Count, FmtTime(elapsed)));

            g.DrawString(activeMap.Name + "   ·   " + modeStr, fHud, Brushes.White, 14f, 10f);

            if (inspectedVehicle != null)
            {
                string vInfo = string.Format("Selected: {0} ({1}) — Click again to {2}",
                    inspectedVehicle.Kind, inspectedVehicle.ManualStop ? "STOPPED" : "Moving",
                    inspectedVehicle.ManualStop ? "Release" : "Hold/Stop");
                g.DrawString(vInfo, fSmall, Brushes.Cyan, 700f, 12f);
            }
            else
            {
                g.DrawString("Tip: Click or drag across signals to switch  ·  Click a vehicle to see route/stop  ·  Right-drag pan, Wheel zoom",
                    fSmall, Brushes.Silver, 470f, 12f);
            }

            if (ended)
            {
                using (SolidBrush dim = new SolidBrush(Color.FromArgb(165, 0, 0, 0)))
                    g.FillRectangle(dim, 0f, 0f, VIEW_W, VIEW_H);

                RectangleF card = new RectangleF(VIEW_W * 0.5f - 250f, VIEW_H * 0.5f - 120f, 500f, 245f);
                using (SolidBrush cb = new SolidBrush(Color.FromArgb(244, 22, 28, 38)))
                    g.FillRectangle(cb, card);
                using (Pen cp = new Pen(won ? Color.FromArgb(46, 204, 113) : Color.FromArgb(231, 76, 60), 2f))
                    g.DrawRectangle(cp, card.X, card.Y, card.Width, card.Height);

                StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(won ? "Level Passed!" : "Game Over", fHero, Brushes.White,
                    new RectangleF(card.X, card.Y + 18f, card.Width, 46f), sf);
                g.DrawString(
                    string.Format("{0}\n\nScore: {1}   ·   Local Best: {2}", endReason, score, GetHighScore(activeMap.Id, selectedMode)),
                    fSub, Brushes.Gainsboro, new RectangleF(card.X + 24f, card.Y + 72f, card.Width - 48f, 95f), sf);

                RectangleF againBtn = new RectangleF(VIEW_W * 0.5f - 165f, VIEW_H * 0.5f + 64f, 155f, 40f);
                RectangleF mapsBtn = new RectangleF(VIEW_W * 0.5f + 10f, VIEW_H * 0.5f + 64f, 155f, 40f);
                using (SolidBrush b1 = new SolidBrush(Color.FromArgb(39, 174, 96)))
                    g.FillRectangle(b1, againBtn);
                using (SolidBrush b2 = new SolidBrush(Color.FromArgb(52, 152, 219)))
                    g.FillRectangle(b2, mapsBtn);
                g.DrawString("Play Again", fBtn, Brushes.White, againBtn, sf);
                g.DrawString("Select Map", fBtn, Brushes.White, mapsBtn, sf);
            }
        }

        private void DrawEditor(Graphics g)
        {
            GraphicsState ws = g.Save();
            g.TranslateTransform(VIEW_W * 0.5f, VIEW_H * 0.5f + 22f);
            g.ScaleTransform(camZoom, camZoom);
            g.TranslateTransform(-camX, -camY);

            DrawWorldMap(g, editorMap, true);
            DrawSignals(g, editorMap);

            g.Restore(ws);

            using (SolidBrush bar = new SolidBrush(Color.FromArgb(220, 14, 19, 27)))
                g.FillRectangle(bar, 0f, 0f, VIEW_W, 56f);
            g.DrawString(editorStatus, fSmall, Brushes.Gainsboro, 570f, 21f);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                fHero.Dispose();
                fSub.Dispose();
                fCardTitle.Dispose();
                fHud.Dispose();
                fSmall.Dispose();
                fBtn.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
