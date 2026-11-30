// Intersection Controller — Native Windows PC Edition (Windows 7 / 10 / 11)
// Original, 100% ad-free offline implementation.
// Compiles with built-in .NET Framework csc.exe (zero external dependencies).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("Intersection Controller")]
[assembly: AssemblyDescription("Intersection Controller — Ad-Free Windows PC Edition")]
[assembly: AssemblyProduct("Intersection Controller")]
[assembly: AssemblyVersion("1.22.1.0")]
[assembly: AssemblyFileVersion("1.22.1.0")]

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
            Application.Run(new GameForm());
        }
    }

    public sealed class GameForm : Form
    {
        private const float W = 960f;
        private const float H = 600f;
        private const float CX = W / 2f;
        private const float CY = H / 2f;
        private const float ROAD = 46f;
        private const float LANE = 23f;
        private const float CAR_L = 26f;
        private const float CAR_W = 13f;
        private const float MAX_SPEED = 140f;
        private const float ACCEL = 320f;
        private const float DECEL = 540f;
        private const float YELLOW_TIME = 1.4f;
        private const int MAX_CRASHES = 3;
        private const int POOL = 48;

        private sealed class Car
        {
            public int Dir;
            public string Turn;
            public List<PointF> Pts;
            public float[] Cum;
            public float Len;
            public float StopS;
            public float S;
            public float Speed;
            public float Angle;
            public bool Braking;
            public bool Active;
            public Color BodyColor;
            public PointF Pos;
        }

        private sealed class Spark
        {
            public PointF P;
            public PointF V;
            public float Life;
            public Color C;
        }

        private sealed class HudButton
        {
            public string Id;
            public RectangleF Rect;
            public Func<string> Label;
            public Action OnClick;
        }

        private static readonly Color[] CarPalette = new Color[]
        {
            Color.FromArgb(231, 76, 60),
            Color.FromArgb(52, 152, 219),
            Color.FromArgb(241, 196, 15),
            Color.FromArgb(46, 204, 113),
            Color.FromArgb(155, 89, 182),
            Color.FromArgb(230, 126, 34),
            Color.FromArgb(236, 240, 241),
            Color.FromArgb(26, 188, 156)
        };

        private readonly List<Car> cars = new List<Car>();
        private readonly List<Spark> sparks = new List<Spark>();
        private readonly List<HudButton> hudButtons = new List<HudButton>();
        private readonly PointF[] lightPos = new PointF[4];
        private readonly string[] lightAxis = new string[4];
        private readonly Random rng = new Random();
        private readonly Stopwatch clock = new Stopwatch();
        private readonly Timer loopTimer = new Timer();

        private double lastSec;
        private int score;
        private int best;
        private int crashes;
        private int level = 1;
        private float elapsed;
        private float spawnTimer = 0.4f;
        private float spawnInterval = 1.6f;
        private bool running;
        private bool paused;
        private bool gameOver;
        private bool autoMode;
        private string axis = "EW";
        private string phase = "green";
        private float phaseTimer;
        private float autoTimer = 6f;
        private float night;
        private float nightTarget;
        private bool nightAuto = true;
        private float nightTimer;
        private float shake;
        private float flash;

        private RectangleF overlayButtonRect = new RectangleF(CX - 80f, CY + 62f, 160f, 38f);
        private PointF mouseWorld = new PointF(-999f, -999f);

        private readonly Font hudFont = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        private readonly Font btnFont = new Font("Segoe UI", 9f, FontStyle.Bold);
        private readonly Font hintFont = new Font("Segoe UI", 8.5f, FontStyle.Regular);
        private readonly Font titleFont = new Font("Segoe UI", 20f, FontStyle.Bold);
        private readonly Font bodyFont = new Font("Segoe UI", 10.5f, FontStyle.Regular);

        public GameForm()
        {
            Text = "Intersection Controller — Windows PC Edition (Ad-Free)";
            ClientSize = new Size((int)W, (int)H);
            MinimumSize = new Size(680, 460);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(24, 42, 24);
            DoubleBuffered = true;
            KeyPreview = true;

            for (int i = 0; i < POOL; i++)
                cars.Add(new Car());

            lightPos[0] = new PointF(CX - ROAD - 24f, CY - ROAD - 24f); lightAxis[0] = "NS";
            lightPos[1] = new PointF(CX + ROAD + 24f, CY - ROAD - 24f); lightAxis[1] = "EW";
            lightPos[2] = new PointF(CX - ROAD - 24f, CY + ROAD + 24f); lightAxis[2] = "EW";
            lightPos[3] = new PointF(CX + ROAD + 24f, CY + ROAD + 24f); lightAxis[3] = "NS";

            InitHudButtons();
            best = LoadBestScore();

            KeyDown += OnGameKeyDown;
            MouseDown += OnGameMouseDown;
            MouseMove += OnGameMouseMove;
            Resize += delegate { Invalidate(); };

            clock.Start();
            lastSec = clock.Elapsed.TotalSeconds;
            loopTimer.Interval = 15;
            loopTimer.Tick += OnTick;
            loopTimer.Start();
        }

        private void InitHudButtons()
        {
            hudButtons.Add(new HudButton
            {
                Id = "switch",
                Rect = new RectangleF(14f, 40f, 148f, 28f),
                Label = delegate { return "Switch Lights (Space)"; },
                OnClick = delegate { if (running && !paused) SwitchLights(); }
            });
            hudButtons.Add(new HudButton
            {
                Id = "auto",
                Rect = new RectangleF(170f, 40f, 112f, 28f),
                Label = delegate { return "Auto (A): " + (autoMode ? "ON" : "OFF"); },
                OnClick = delegate { autoMode = !autoMode; if (autoMode) autoTimer = 3f; }
            });
            hudButtons.Add(new HudButton
            {
                Id = "night",
                Rect = new RectangleF(290f, 40f, 112f, 28f),
                Label = delegate { return nightTarget > 0.5f ? "Day Mode (N)" : "Night Mode (N)"; },
                OnClick = delegate { nightAuto = false; nightTarget = nightTarget > 0.5f ? 0f : 1f; }
            });
            hudButtons.Add(new HudButton
            {
                Id = "pause",
                Rect = new RectangleF(410f, 40f, 102f, 28f),
                Label = delegate { return paused ? "Resume (P)" : "Pause (P)"; },
                OnClick = delegate { if (running) paused = !paused; }
            });
            hudButtons.Add(new HudButton
            {
                Id = "restart",
                Rect = new RectangleF(520f, 40f, 102f, 28f),
                Label = delegate { return "Restart (R)"; },
                OnClick = delegate { StartGame(); }
            });
        }

        private static string BestScorePath()
        {
            string root = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrEmpty(root)) root = Path.GetTempPath();
            return Path.Combine(root, "IntersectionController", "best_score.txt");
        }

        private static int LoadBestScore()
        {
            try
            {
                string p = BestScorePath();
                if (File.Exists(p))
                {
                    int v;
                    if (int.TryParse(File.ReadAllText(p).Trim(), out v) && v >= 0)
                        return v;
                }
            }
            catch { }
            return 0;
        }

        private static void SaveBestScore(int v)
        {
            try
            {
                string p = BestScorePath();
                string dir = Path.GetDirectoryName(p);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(p, v.ToString());
            }
            catch { }
        }

        private PointF ClientToWorld(Point pt)
        {
            float scale, ox, oy;
            ComputeViewport(out scale, out ox, out oy);
            return new PointF((pt.X - ox) / scale, (pt.Y - oy) / scale);
        }

        private void ComputeViewport(out float scale, out float ox, out float oy)
        {
            float cw = Math.Max(1, ClientSize.Width);
            float ch = Math.Max(1, ClientSize.Height);
            scale = Math.Min(cw / W, ch / H);
            ox = (cw - W * scale) * 0.5f;
            oy = (ch - H * scale) * 0.5f;
        }

        private void OnGameMouseMove(object sender, MouseEventArgs e)
        {
            mouseWorld = ClientToWorld(e.Location);
        }

        private void OnGameMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            PointF w = ClientToWorld(e.Location);

            if (!running)
            {
                if (overlayButtonRect.Contains(w))
                    StartGame();
                return;
            }

            foreach (HudButton b in hudButtons)
            {
                if (b.Rect.Contains(w))
                {
                    b.OnClick();
                    return;
                }
            }

            if (!paused)
            {
                for (int i = 0; i < 4; i++)
                {
                    float dx = w.X - lightPos[i].X;
                    float dy = w.Y - lightPos[i].Y;
                    if (Math.Abs(dx) <= 24f && Math.Abs(dy) <= 24f)
                    {
                        SwitchLights();
                        return;
                    }
                }
            }
        }

        private void OnGameKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space)
            {
                if (!running) StartGame();
                else if (!paused) SwitchLights();
            }
            else if (e.KeyCode == Keys.Enter && !running)
            {
                StartGame();
            }
            else if (e.KeyCode == Keys.A)
            {
                autoMode = !autoMode;
                if (autoMode) autoTimer = 3f;
            }
            else if (e.KeyCode == Keys.N)
            {
                nightAuto = false;
                nightTarget = nightTarget > 0.5f ? 0f : 1f;
            }
            else if (e.KeyCode == Keys.P && running)
            {
                paused = !paused;
            }
            else if (e.KeyCode == Keys.R)
            {
                StartGame();
            }
            else if (e.KeyCode == Keys.F11)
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
            }
            else if (e.KeyCode == Keys.Escape && FormBorderStyle == FormBorderStyle.None)
            {
                FormBorderStyle = FormBorderStyle.Sizable;
                WindowState = FormWindowState.Normal;
            }
        }

        private static PointF SpawnPoint(int dir)
        {
            switch (dir)
            {
                case 0: return new PointF(-40f, CY + LANE);      // Eastbound (from West)
                case 1: return new PointF(CX - LANE, -40f);      // Southbound (from North)
                case 2: return new PointF(W + 40f, CY - LANE);   // Westbound (from East)
                default: return new PointF(CX + LANE, H + 40f);  // Northbound (from South)
            }
        }

        private static PointF EdgePoint(int dir)
        {
            switch (dir)
            {
                case 0: return new PointF(CX - ROAD, CY + LANE);
                case 1: return new PointF(CX - LANE, CY - ROAD);
                case 2: return new PointF(CX + ROAD, CY - LANE);
                default: return new PointF(CX + LANE, CY + ROAD);
            }
        }

        private static PointF ExitPoint(int dir, string turn)
        {
            if (turn == "straight")
            {
                switch (dir)
                {
                    case 0: return new PointF(W + 40f, CY + LANE);
                    case 1: return new PointF(CX - LANE, H + 40f);
                    case 2: return new PointF(-40f, CY - LANE);
                    default: return new PointF(CX + LANE, -40f);
                }
            }
            if (turn == "right")
            {
                switch (dir)
                {
                    case 0: return new PointF(CX - LANE, H + 40f);   // E -> S
                    case 1: return new PointF(-40f, CY - LANE);      // S -> W
                    case 2: return new PointF(CX + LANE, -40f);      // W -> N
                    default: return new PointF(W + 40f, CY + LANE);  // N -> E
                }
            }
            switch (dir)
            {
                case 0: return new PointF(CX + LANE, -40f);      // E -> N
                case 1: return new PointF(W + 40f, CY + LANE);   // S -> E
                case 2: return new PointF(CX - LANE, H + 40f);   // W -> S
                default: return new PointF(-40f, CY - LANE);     // N -> W
            }
        }

        private static List<PointF> Bezier(PointF p0, PointF p1, PointF p2, int n)
        {
            List<PointF> pts = new List<PointF>(n + 1);
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float u = 1f - t;
                pts.Add(new PointF(
                    u * u * p0.X + 2f * u * t * p1.X + t * t * p2.X,
                    u * u * p0.Y + 2f * u * t * p1.Y + t * t * p2.Y));
            }
            return pts;
        }

        private static void BuildPath(Car c, int dir, string turn)
        {
            c.Dir = dir;
            c.Turn = turn;
            List<PointF> pts = new List<PointF>();
            pts.Add(SpawnPoint(dir));
            PointF e = EdgePoint(dir);

            if (turn == "straight")
            {
                pts.Add(e);
                pts.Add(ExitPoint(dir, turn));
            }
            else if (turn == "right")
            {
                PointF p1, p2;
                switch (dir)
                {
                    case 0: p1 = new PointF(CX - LANE, CY + LANE); p2 = new PointF(CX - LANE, CY + ROAD + 12f); break;
                    case 1: p1 = new PointF(CX - LANE, CY - LANE); p2 = new PointF(CX - ROAD - 12f, CY - LANE); break;
                    case 2: p1 = new PointF(CX + LANE, CY - LANE); p2 = new PointF(CX + LANE, CY - ROAD - 12f); break;
                    default: p1 = new PointF(CX + LANE, CY + LANE); p2 = new PointF(CX + ROAD + 12f, CY + LANE); break;
                }
                pts.AddRange(Bezier(e, p1, p2, 12));
                pts.Add(ExitPoint(dir, turn));
            }
            else
            {
                PointF q2;
                switch (dir)
                {
                    case 0: q2 = new PointF(CX + LANE, CY - ROAD - 12f); break;
                    case 1: q2 = new PointF(CX + ROAD + 12f, CY + LANE); break;
                    case 2: q2 = new PointF(CX - LANE, CY + ROAD + 12f); break;
                    default: q2 = new PointF(CX - ROAD - 12f, CY - LANE); break;
                }
                pts.AddRange(Bezier(e, new PointF(CX, CY), q2, 16));
                pts.Add(ExitPoint(dir, turn));
            }

            c.Pts = pts;
            c.Cum = new float[pts.Count];
            for (int i = 1; i < pts.Count; i++)
            {
                float dx = pts[i].X - pts[i - 1].X;
                float dy = pts[i].Y - pts[i - 1].Y;
                c.Cum[i] = c.Cum[i - 1] + (float)Math.Sqrt(dx * dx + dy * dy);
            }
            c.Len = c.Cum[pts.Count - 1];
            c.StopS = c.Cum[1] - 10f;
        }

        private static PointF PosOnPath(Car c, float s, out float angle)
        {
            List<PointF> pts = c.Pts;
            float[] cum = c.Cum;
            if (s <= 0f)
            {
                angle = (float)Math.Atan2(pts[1].Y - pts[0].Y, pts[1].X - pts[0].X);
                return pts[0];
            }
            if (s >= c.Len)
            {
                int n = pts.Count;
                angle = (float)Math.Atan2(pts[n - 1].Y - pts[n - 2].Y, pts[n - 1].X - pts[n - 2].X);
                return pts[n - 1];
            }
            int idx = 1;
            while (idx < cum.Length - 1 && cum[idx] < s) idx++;
            float seg = cum[idx] - cum[idx - 1];
            if (seg <= 0.0001f) seg = 1f;
            float t = (s - cum[idx - 1]) / seg;
            angle = (float)Math.Atan2(pts[idx].Y - pts[idx - 1].Y, pts[idx].X - pts[idx - 1].X);
            return new PointF(
                pts[idx - 1].X + (pts[idx].X - pts[idx - 1].X) * t,
                pts[idx - 1].Y + (pts[idx].Y - pts[idx - 1].Y) * t);
        }

        private static string LightFor(int dir)
        {
            return (dir == 0 || dir == 2) ? "EW" : "NS";
        }

        private string LightState(int dir)
        {
            string mine = LightFor(dir);
            if (axis == mine) return phase == "green" ? "green" : "yellow";
            return "red";
        }

        private void SwitchLights()
        {
            if (phase == "green")
            {
                phase = "yellow";
                phaseTimer = YELLOW_TIME;
            }
        }

        private void StartGame()
        {
            foreach (Car c in cars) c.Active = false;
            sparks.Clear();
            score = 0;
            crashes = 0;
            elapsed = 0f;
            level = 1;
            axis = "EW";
            phase = "green";
            phaseTimer = 0f;
            spawnTimer = 0.35f;
            spawnInterval = 1.6f;
            autoTimer = 6f;
            shake = 0f;
            flash = 0f;
            gameOver = false;
            paused = false;
            running = true;
        }

        private void EndGame()
        {
            gameOver = true;
            running = false;
            if (score > best)
            {
                best = score;
                SaveBestScore(best);
            }
        }

        private void TrySpawn()
        {
            int dir = rng.Next(4);
            double r = rng.NextDouble();
            string turn = r < 0.55 ? "straight" : (r < 0.80 ? "right" : "left");
            PointF sp = SpawnPoint(dir);

            foreach (Car existing in cars)
            {
                if (existing.Active &&
                    Math.Abs(existing.Pos.X - sp.X) < 54f &&
                    Math.Abs(existing.Pos.Y - sp.Y) < 54f)
                    return;
            }

            Car car = null;
            foreach (Car slot in cars)
            {
                if (!slot.Active) { car = slot; break; }
            }
            if (car == null) return;

            BuildPath(car, dir, turn);
            car.S = 0f;
            car.Speed = MAX_SPEED * 0.72f;
            car.Braking = false;
            car.Active = true;
            car.BodyColor = CarPalette[rng.Next(CarPalette.Length)];
            float ang;
            car.Pos = PosOnPath(car, 0f, out ang);
            car.Angle = ang;
        }

        private void Boom(float x, float y)
        {
            for (int i = 0; i < 26; i++)
            {
                double a = rng.NextDouble() * Math.PI * 2.0;
                float sp = 45f + (float)rng.NextDouble() * 175f;
                sparks.Add(new Spark
                {
                    P = new PointF(x, y),
                    V = new PointF((float)Math.Cos(a) * sp, (float)Math.Sin(a) * sp),
                    Life = 0.45f + (float)rng.NextDouble() * 0.55f,
                    C = rng.NextDouble() < 0.5 ? Color.FromArgb(255, 165, 30) : Color.FromArgb(255, 65, 54)
                });
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            double now = clock.Elapsed.TotalSeconds;
            float dt = (float)(now - lastSec);
            lastSec = now;
            if (dt <= 0f) dt = 0.001f;
            if (dt > 0.05f) dt = 0.05f;

            // Smooth day/night transition
            if (Math.Abs(night - nightTarget) > 0.001f)
                night += (nightTarget - night) * Math.Min(1f, dt * 2.5f);
            else
                night = nightTarget;

            if (running && !paused)
            {
                UpdateSimulation(dt);
            }

            Invalidate();
        }

        private void UpdateSimulation(float dt)
        {
            if (phase == "yellow")
            {
                phaseTimer -= dt;
                if (phaseTimer <= 0f)
                {
                    phase = "green";
                    axis = (axis == "EW") ? "NS" : "EW";
                }
            }

            if (autoMode)
            {
                autoTimer -= dt;
                if (autoTimer <= 0f)
                {
                    SwitchLights();
                    autoTimer = 6f * (0.8f + (float)rng.NextDouble() * 0.45f);
                }
            }

            elapsed += dt;
            level = 1 + (int)(elapsed / 30f);
            spawnInterval = Math.Max(0.45f, 1.6f - elapsed / 120f);
            spawnTimer -= dt;
            if (spawnTimer <= 0f)
            {
                TrySpawn();
                spawnTimer = spawnInterval * (0.65f + (float)rng.NextDouble() * 0.7f);
            }

            if (nightAuto)
            {
                nightTimer += dt;
                if (nightTimer > 42f)
                {
                    nightTimer = 0f;
                    nightTarget = nightTarget > 0.5f ? 0f : 1f;
                }
            }

            foreach (Car c in cars)
            {
                if (!c.Active) continue;
                float target = MAX_SPEED;
                string st = LightState(c.Dir);
                if (c.S < c.StopS + 2f && st != "green")
                    target = Math.Max(0f, Math.Min(target, (c.StopS - c.S) * 6f));

                float cosA = (float)Math.Cos(c.Angle);
                float sinA = (float)Math.Sin(c.Angle);
                foreach (Car o in cars)
                {
                    if (o == c || !o.Active) continue;
                    float rx = o.Pos.X - c.Pos.X;
                    float ry = o.Pos.Y - c.Pos.Y;
                    float dx = rx * cosA + ry * sinA;
                    float dy = -rx * sinA + ry * cosA;
                    if (dx > 0f && dx < CAR_L + 14f && Math.Abs(dy) < CAR_W)
                        target = Math.Min(target, Math.Max(0f, (dx - CAR_L - 4f) * 6f));
                }

                c.Braking = target < c.Speed - 8f || target < 5f;
                if (target > c.Speed)
                    c.Speed = Math.Min(target, c.Speed + ACCEL * dt);
                else
                    c.Speed = Math.Max(target, c.Speed - DECEL * dt);

                c.S += c.Speed * dt;
                float ang;
                c.Pos = PosOnPath(c, c.S, out ang);
                c.Angle = ang;

                if (c.S >= c.Len - 1f)
                {
                    c.Active = false;
                    score += 10;
                    if (score > best) best = score;
                }
            }

            for (int a = 0; a < cars.Count; a++)
            {
                Car ca = cars[a];
                if (!ca.Active) continue;
                float caCos = (float)Math.Cos(ca.Angle);
                float caSin = (float)Math.Sin(ca.Angle);
                for (int b = a + 1; b < cars.Count; b++)
                {
                    Car cb = cars[b];
                    if (!cb.Active) continue;
                    float rx = cb.Pos.X - ca.Pos.X;
                    float ry = cb.Pos.Y - ca.Pos.Y;
                    float dx = rx * caCos + ry * caSin;
                    float dy = -rx * caSin + ry * caCos;
                    if (Math.Abs(dx) < CAR_L - 6f && Math.Abs(dy) < CAR_W - 3f)
                    {
                        ca.Active = false;
                        cb.Active = false;
                        crashes++;
                        flash = 0.35f;
                        shake = 13f;
                        Boom((ca.Pos.X + cb.Pos.X) * 0.5f, (ca.Pos.Y + cb.Pos.Y) * 0.5f);
                        if (crashes >= MAX_CRASHES)
                        {
                            EndGame();
                            break;
                        }
                    }
                }
                if (!running) break;
            }

            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                Spark s = sparks[i];
                s.P = new PointF(s.P.X + s.V.X * dt, s.P.Y + s.V.Y * dt);
                s.V = new PointF(s.V.X * 0.92f, s.V.Y * 0.92f);
                s.Life -= dt;
                if (s.Life <= 0f) sparks.RemoveAt(i);
            }

            if (shake > 0f) shake = Math.Max(0f, shake - dt * 30f);
            if (flash > 0f) flash = Math.Max(0f, flash - dt);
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
            int m = (int)(sec / 60f);
            int s = (int)(sec % 60f);
            return m + ":" + (s < 10 ? "0" : "") + s;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(LerpColor(Color.FromArgb(30, 52, 28), Color.FromArgb(10, 16, 14), night));

            float scale, ox, oy;
            ComputeViewport(out scale, out ox, out oy);

            float sx = 0f, sy = 0f;
            if (shake > 0f)
            {
                sx = ((float)rng.NextDouble() * 2f - 1f) * shake * 0.5f;
                sy = ((float)rng.NextDouble() * 2f - 1f) * shake * 0.5f;
            }

            GraphicsState rootState = g.Save();
            g.TranslateTransform(ox + sx * scale, oy + sy * scale);
            g.ScaleTransform(scale, scale);
            g.SetClip(new RectangleF(0f, 0f, W, H));

            Color grass = LerpColor(Color.FromArgb(41, 74, 38), Color.FromArgb(15, 26, 20), night);
            Color curb = LerpColor(Color.FromArgb(92, 96, 102), Color.FromArgb(44, 46, 54), night);
            Color road = LerpColor(Color.FromArgb(58, 59, 64), Color.FromArgb(33, 34, 41), night);
            Color dash = LerpColor(Color.FromArgb(220, 220, 198), Color.FromArgb(148, 148, 138), night);
            Color stopCol = LerpColor(Color.FromArgb(245, 245, 240), Color.FromArgb(172, 172, 165), night);

            using (SolidBrush grassBrush = new SolidBrush(grass))
                g.FillRectangle(grassBrush, 0f, 0f, W, H);

            // Sidewalks / curbs
            using (SolidBrush curbBrush = new SolidBrush(curb))
            {
                g.FillRectangle(curbBrush, 0f, CY - ROAD - 7f, W, (ROAD + 7f) * 2f);
                g.FillRectangle(curbBrush, CX - ROAD - 7f, 0f, (ROAD + 7f) * 2f, H);
            }

            // Roads
            using (SolidBrush roadBrush = new SolidBrush(road))
            {
                g.FillRectangle(roadBrush, 0f, CY - ROAD, W, ROAD * 2f);
                g.FillRectangle(roadBrush, CX - ROAD, 0f, ROAD * 2f, H);
            }

            // Center dashed lines
            using (SolidBrush dashBrush = new SolidBrush(dash))
            {
                for (float x = 14f; x < CX - ROAD - 18f; x += 30f)
                    g.FillRectangle(dashBrush, x, CY - 1.5f, 15f, 3f);
                for (float x = CX + ROAD + 18f; x < W - 8f; x += 30f)
                    g.FillRectangle(dashBrush, x, CY - 1.5f, 15f, 3f);
                for (float y = 14f; y < CY - ROAD - 18f; y += 30f)
                    g.FillRectangle(dashBrush, CX - 1.5f, y, 3f, 15f);
                for (float y = CY + ROAD + 18f; y < H - 8f; y += 30f)
                    g.FillRectangle(dashBrush, CX - 1.5f, y, 3f, 15f);
            }

            // Stop lines for approaching lanes
            using (SolidBrush stopBrush = new SolidBrush(stopCol))
            {
                g.FillRectangle(stopBrush, CX - ROAD - 6f, CY + 4f, 4f, ROAD - 8f);   // Eastbound
                g.FillRectangle(stopBrush, CX + ROAD + 2f, CY - ROAD + 4f, 4f, ROAD - 8f); // Westbound
                g.FillRectangle(stopBrush, CX - ROAD + 4f, CY - ROAD - 6f, ROAD - 8f, 4f); // Southbound
                g.FillRectangle(stopBrush, CX + 4f, CY + ROAD + 2f, ROAD - 8f, 4f);   // Northbound
            }

            // Night headlight cones (drawn underneath cars)
            if (night > 0.15f)
            {
                int alpha = (int)(58f * night);
                using (SolidBrush beamBrush = new SolidBrush(Color.FromArgb(alpha, 255, 248, 195)))
                {
                    foreach (Car c in cars)
                    {
                        if (!c.Active) continue;
                        GraphicsState cs = g.Save();
                        g.TranslateTransform(c.Pos.X, c.Pos.Y);
                        g.RotateTransform(c.Angle * 180f / (float)Math.PI);
                        PointF[] cone = new PointF[]
                        {
                            new PointF(CAR_L * 0.5f, -CAR_W * 0.35f),
                            new PointF(CAR_L * 0.5f + 58f, -20f),
                            new PointF(CAR_L * 0.5f + 58f, 20f),
                            new PointF(CAR_L * 0.5f, CAR_W * 0.35f)
                        };
                        g.FillPolygon(beamBrush, cone);
                        g.Restore(cs);
                    }
                }
            }

            // Cars
            using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(75, 0, 0, 0)))
            using (SolidBrush glassBrush = new SolidBrush(Color.FromArgb(190, 28, 38, 48)))
            using (SolidBrush headLightBrush = new SolidBrush(Color.FromArgb(255, 250, 210)))
            using (SolidBrush brakeBrush = new SolidBrush(Color.FromArgb(255, 50, 40)))
            {
                foreach (Car c in cars)
                {
                    if (!c.Active) continue;
                    GraphicsState cs = g.Save();
                    g.TranslateTransform(c.Pos.X, c.Pos.Y);
                    g.RotateTransform(c.Angle * 180f / (float)Math.PI);

                    g.FillRectangle(shadowBrush, -CAR_L * 0.5f + 1.5f, -CAR_W * 0.5f + 2f, CAR_L, CAR_W);
                    using (SolidBrush body = new SolidBrush(c.BodyColor))
                        g.FillRectangle(body, -CAR_L * 0.5f, -CAR_W * 0.5f, CAR_L, CAR_W);

                    // Cabin / windshield
                    g.FillRectangle(glassBrush, -CAR_L * 0.18f, -CAR_W * 0.36f, CAR_L * 0.45f, CAR_W * 0.72f);

                    // Headlights
                    g.FillRectangle(headLightBrush, CAR_L * 0.5f - 2.2f, -CAR_W * 0.42f, 2.2f, 2.6f);
                    g.FillRectangle(headLightBrush, CAR_L * 0.5f - 2.2f, CAR_W * 0.42f - 2.6f, 2.2f, 2.6f);

                    // Taillights / brake lights
                    if (c.Braking)
                    {
                        g.FillRectangle(brakeBrush, -CAR_L * 0.5f, -CAR_W * 0.42f, 2.6f, 3f);
                        g.FillRectangle(brakeBrush, -CAR_L * 0.5f, CAR_W * 0.42f - 3f, 2.6f, 3f);
                    }

                    g.Restore(cs);
                }
            }

            // Traffic lights at the 4 corners
            for (int i = 0; i < 4; i++)
            {
                string st = (axis == lightAxis[i]) ? (phase == "green" ? "green" : "yellow") : "red";
                Color lamp = st == "green"
                    ? Color.FromArgb(46, 255, 122)
                    : (st == "yellow" ? Color.FromArgb(255, 210, 46) : Color.FromArgb(255, 64, 64));

                float lx = lightPos[i].X;
                float ly = lightPos[i].Y;
                bool hover = Math.Abs(mouseWorld.X - lx) <= 24f && Math.Abs(mouseWorld.Y - ly) <= 24f;

                using (SolidBrush glow = new SolidBrush(Color.FromArgb(55, lamp)))
                    g.FillEllipse(glow, lx - 22f, ly - 22f, 44f, 44f);

                using (SolidBrush housing = new SolidBrush(Color.FromArgb(30, 34, 42)))
                    g.FillRectangle(housing, lx - 14f, ly - 14f, 28f, 28f);

                using (Pen border = new Pen(hover ? Color.White : Color.FromArgb(110, 120, 135), hover ? 2f : 1.2f))
                    g.DrawRectangle(border, lx - 14f, ly - 14f, 28f, 28f);

                using (SolidBrush bulb = new SolidBrush(lamp))
                    g.FillEllipse(bulb, lx - 8.5f, ly - 8.5f, 17f, 17f);
            }

            // Crash sparks
            foreach (Spark s in sparks)
            {
                int a = Math.Max(0, Math.Min(255, (int)(s.Life * 255f)));
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(a, s.C)))
                    g.FillEllipse(sb, s.P.X - 3f, s.P.Y - 3f, 6f, 6f);
            }

            // Crash red flash
            if (flash > 0f)
            {
                int fa = Math.Max(0, Math.Min(180, (int)(flash * 380f)));
                using (SolidBrush fb = new SolidBrush(Color.FromArgb(fa, 255, 55, 40)))
                    g.FillRectangle(fb, 0f, 0f, W, H);
            }

            DrawHud(g);
            g.Restore(rootState);
        }

        private void DrawHud(Graphics g)
        {
            using (SolidBrush bar = new SolidBrush(Color.FromArgb(190, 14, 18, 24)))
                g.FillRectangle(bar, 0f, 0f, W, 76f);

            string stats = string.Format(
                "Score: {0}     Best: {1}     Crashes: {2}/{3}     Time: {4}     Level: {5}     Active Green: {6} ({7})",
                score, best, crashes, MAX_CRASHES, FmtTime(elapsed), level, axis, phase.ToUpperInvariant());
            g.DrawString(stats, hudFont, Brushes.White, 14f, 10f);

            StringFormat sf = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };

            foreach (HudButton b in hudButtons)
            {
                bool hov = b.Rect.Contains(mouseWorld);
                Color bg = hov ? Color.FromArgb(66, 135, 245) : Color.FromArgb(40, 48, 62);
                using (SolidBrush bb = new SolidBrush(bg))
                    g.FillRectangle(bb, b.Rect);
                using (Pen bp = new Pen(Color.FromArgb(110, 128, 152), 1f))
                    g.DrawRectangle(bp, b.Rect.X, b.Rect.Y, b.Rect.Width, b.Rect.Height);
                g.DrawString(b.Label(), btnFont, Brushes.White, b.Rect, sf);
            }

            using (SolidBrush hintBrush = new SolidBrush(Color.FromArgb(205, 220, 235)))
            {
                g.DrawString(
                    "Click a corner signal or press Space to switch lights  ·  F11 fullscreen  ·  100% Ad-Free PC Build",
                    hintFont, hintBrush, 634f, 47f);
            }

            if (!running)
            {
                using (SolidBrush dim = new SolidBrush(Color.FromArgb(150, 0, 0, 0)))
                    g.FillRectangle(dim, 0f, 0f, W, H);

                RectangleF card = new RectangleF(CX - 250f, CY - 125f, 500f, 250f);
                using (SolidBrush cb = new SolidBrush(Color.FromArgb(242, 22, 27, 34)))
                    g.FillRectangle(cb, card);
                using (Pen cp = new Pen(Color.FromArgb(90, 145, 220), 2f))
                    g.DrawRectangle(cp, card.X, card.Y, card.Width, card.Height);

                string heading = gameOver ? "Game Over" : "Intersection Controller";
                g.DrawString(heading, titleFont, Brushes.White, new RectangleF(card.X, card.Y + 18f, card.Width, 38f), sf);

                string desc = gameOver
                    ? string.Format(
                        "The intersection jammed after {0} crashes.\nFinal Score: {1}   ·   Best Score: {2}   ·   Survived: {3}\n\nClick below or press Space to play again.",
                        crashes, score, best, FmtTime(elapsed))
                    : "Control the 4-way traffic signals and prevent collisions.\n" +
                      "Click any traffic light or press Space to switch the green axis.\n" +
                      "Each vehicle safely exiting scores +10 points. 3 crashes = Game Over.";

                g.DrawString(desc, bodyFont, Brushes.Gainsboro, new RectangleF(card.X + 24f, card.Y + 66f, card.Width - 48f, 110f), sf);

                bool btnHover = overlayButtonRect.Contains(mouseWorld);
                using (SolidBrush ob = new SolidBrush(btnHover ? Color.FromArgb(56, 204, 113) : Color.FromArgb(39, 174, 96)))
                    g.FillRectangle(ob, overlayButtonRect);
                g.DrawString(gameOver ? "Play Again" : "Start Game", hudFont, Brushes.White, overlayButtonRect, sf);
            }
            else if (paused)
            {
                RectangleF pbox = new RectangleF(CX - 130f, CY - 32f, 260f, 64f);
                using (SolidBrush pb = new SolidBrush(Color.FromArgb(230, 20, 24, 32)))
                    g.FillRectangle(pb, pbox);
                using (Pen pp = new Pen(Color.White, 1.5f))
                    g.DrawRectangle(pp, pbox.X, pbox.Y, pbox.Width, pbox.Height);
                g.DrawString("PAUSED — Press P to Resume", hudFont, Brushes.White, pbox, sf);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                loopTimer.Dispose();
                hudFont.Dispose();
                btnFont.Dispose();
                hintFont.Dispose();
                titleFont.Dispose();
                bodyFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
