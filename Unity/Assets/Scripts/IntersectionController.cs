// Intersection Controller — Windows PC edition (Unity).
// Original, ad-free implementation. Everything in the scene is generated at
// runtime: Main.unity boots automatically via RuntimeInitializeOnLoadMethod,
// or you can attach this script to any GameObject in an empty scene.
using System.Collections.Generic;
using UnityEngine;

public class IntersectionController : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoBootstrap()
    {
        if (FindObjectOfType<IntersectionController>() == null)
        {
            var go = new GameObject("IntersectionController");
            go.AddComponent<IntersectionController>();
        }
    }
    // ----- world constants (units = pixels, y-up) -----
    const float W = 960f, H = 600f;
    const float CX = W / 2f, CY = H / 2f;
    const float ROAD = 46f;   // half-width of each road
    const float LANE = 23f;   // lane centre offset from road centre
    const float CAR_L = 24f, CAR_W = 12f;
    const float MAX_SPEED = 135f;
    const float ACCEL = 320f, DECEL = 520f;
    const float YELLOW_TIME = 1.4f;
    const int MAX_CRASHES = 3;
    const int POOL = 48;

    static readonly Vector2[] DIRS = {
        new Vector2(1, 0), new Vector2(0, -1), new Vector2(-1, 0), new Vector2(0, 1)
    }; // 0=E 1=S 2=W 3=N (y-up)

    static readonly Color[] CAR_COLORS = {
        new Color(0.91f,0.30f,0.24f), new Color(0.20f,0.60f,0.86f),
        new Color(0.95f,0.77f,0.06f), new Color(0.18f,0.80f,0.44f),
        new Color(0.61f,0.35f,0.71f), new Color(0.90f,0.49f,0.13f),
        new Color(0.93f,0.94f,0.95f), new Color(0.10f,0.74f,0.61f)
    };

    // ----- state -----
    class Car
    {
        public int dir; public string turn;
        public List<Vector2> pts; public float[] cum;
        public float len, stopS, s, speed, angle;
        public bool active; public GameObject go; public Color color;
        public Vector2 pos;
    }

    readonly List<Car> cars = new List<Car>();
    class Spark { public Vector2 p, v; public float life; public Color c; }
    readonly List<Spark> sparks = new List<Spark>();

    Sprite whiteSprite;
    Camera cam;
    GameObject roadH, roadV;
    SpriteRenderer roadHSr, roadVSr;
    readonly List<SpriteRenderer> dashSr = new List<SpriteRenderer>();
    readonly List<SpriteRenderer> stopSr = new List<SpriteRenderer>();
    SpriteRenderer[] lightOuter = new SpriteRenderer[4];
    SpriteRenderer[] lightInner = new SpriteRenderer[4];
    Vector2[] lightPos = new Vector2[4];
    string[] lightAxis = new string[4];

    int score, best, crashes, level;
    float elapsed, spawnTimer, spawnInterval = 1.6f;
    bool running, paused, gameOver, autoMode;
    string axis = "EW", phase = "green";
    float phaseTimer, autoTimer = 6f, autoInterval = 6f;
    float night; bool nightAuto = true; float nightTimer;
    float shake, flash;
    string overlayTitle = "Intersection Controller", overlayText, overlayBtn = "Start";

    static readonly Color DAY_GRASS = new Color(0.16f, 0.28f, 0.15f);
    static readonly Color NIGHT_GRASS = new Color(0.06f, 0.10f, 0.08f);
    static readonly Color DAY_ROAD = new Color(0.23f, 0.23f, 0.25f);
    static readonly Color NIGHT_ROAD = new Color(0.13f, 0.13f, 0.16f);
    static readonly Color DAY_LINE = new Color(0.86f, 0.86f, 0.78f);
    static readonly Color NIGHT_LINE = new Color(0.59f, 0.59f, 0.55f);

    // ================= setup =================
    void Awake()
    {
        cam = Camera.main;
        if (cam == null) { var go = new GameObject("Main Camera"); cam = go.AddComponent<Camera>(); go.tag = "MainCamera"; }
        cam.orthographic = true;
        cam.orthographicSize = H / 2f;
        cam.transform.position = new Vector3(CX, CY, -10f);
        cam.backgroundColor = DAY_GRASS;

        var tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white); tex.Apply();
        whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

        BuildRoads();
        BuildLights();
        BuildCarPool();
        best = PlayerPrefs.GetInt("ic_best_unity", 0);
    }

    GameObject Quad(string name, float x, float y, float w, float h, Color c, int order)
    {
        var go = new GameObject(name);
        go.transform.position = new Vector3(x, y, 0f);
        go.transform.localScale = new Vector3(w, h, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = whiteSprite; sr.color = c; sr.sortingOrder = order;
        return go;
    }

    void BuildRoads()
    {
        roadH = Quad("roadH", CX, CY, W, ROAD * 2f, DAY_ROAD, 0);
        roadV = Quad("roadV", CX, CY, ROAD * 2f, H, DAY_ROAD, 0);
        roadHSr = roadH.GetComponent<SpriteRenderer>();
        roadVSr = roadV.GetComponent<SpriteRenderer>();
        // centre dashes on the four half-roads
        for (float x = 16f; x < CX - ROAD; x += 30f) dashSr.Add(Quad("d", x, CY, 14f, 2f, DAY_LINE, 1).GetComponent<SpriteRenderer>());
        for (float x = CX + ROAD + 14f; x < W - 8f; x += 30f) dashSr.Add(Quad("d", x, CY, 14f, 2f, DAY_LINE, 1).GetComponent<SpriteRenderer>());
        for (float y = 16f; y < CY - ROAD; y += 30f) dashSr.Add(Quad("d", CX, y, 2f, 14f, DAY_LINE, 1).GetComponent<SpriteRenderer>());
        for (float y = CY + ROAD + 14f; y < H - 8f; y += 30f) dashSr.Add(Quad("d", CX, y, 2f, 14f, DAY_LINE, 1).GetComponent<SpriteRenderer>());
        // stop lines
        stopSr.Add(Quad("s", CX - ROAD - 4f, CY - LANE, 4f, 18f, Color.white, 1).GetComponent<SpriteRenderer>());
        stopSr.Add(Quad("s", CX + ROAD + 4f, CY + LANE, 4f, 18f, Color.white, 1).GetComponent<SpriteRenderer>());
        stopSr.Add(Quad("s", CX - LANE, CY + ROAD + 4f, 18f, 4f, Color.white, 1).GetComponent<SpriteRenderer>());
        stopSr.Add(Quad("s", CX + LANE, CY - ROAD - 4f, 18f, 4f, Color.white, 1).GetComponent<SpriteRenderer>());
    }

    void BuildLights()
    {
        lightPos[0] = new Vector2(CX - ROAD - 22f, CY + ROAD + 22f); lightAxis[0] = "NS";
        lightPos[1] = new Vector2(CX + ROAD + 22f, CY + ROAD + 22f); lightAxis[1] = "EW";
        lightPos[2] = new Vector2(CX - ROAD - 22f, CY - ROAD - 22f); lightAxis[2] = "EW";
        lightPos[3] = new Vector2(CX + ROAD + 22f, CY - ROAD - 22f); lightAxis[3] = "NS";
        for (int i = 0; i < 4; i++)
        {
            lightOuter[i] = Quad("lo", lightPos[i].x, lightPos[i].y, 26f, 26f, new Color(0.13f, 0.15f, 0.18f), 3).GetComponent<SpriteRenderer>();
            lightInner[i] = Quad("li", lightPos[i].x, lightPos[i].y, 16f, 16f, Color.red, 4).GetComponent<SpriteRenderer>();
        }
    }

    void BuildCarPool()
    {
        for (int i = 0; i < POOL; i++)
        {
            var go = Quad("car" + i, -100f, -100f, CAR_L, CAR_W, Color.white, 2);
            go.SetActive(false);
            cars.Add(new Car { go = go, active = false, s = 0f });
        }
    }

    // ================= paths =================
    static Vector2 SpawnPoint(int dir)
    {
        switch (dir)
        {
            case 0: return new Vector2(-40f, CY - LANE);
            case 1: return new Vector2(CX - LANE, H + 40f);
            case 2: return new Vector2(W + 40f, CY + LANE);
            default: return new Vector2(CX + LANE, -40f);
        }
    }
    static Vector2 ExitPoint(int dir, string turn)
    {
        if (turn == "straight")
        {
            switch (dir)
            {
                case 0: return new Vector2(W + 40f, CY - LANE);
                case 1: return new Vector2(CX - LANE, -40f);
                case 2: return new Vector2(-40f, CY + LANE);
                default: return new Vector2(CX + LANE, H + 40f);
            }
        }
        if (turn == "right")
        {
            switch (dir)
            {
                case 0: return new Vector2(CX - LANE, -40f);   // E -> S
                case 1: return new Vector2(-40f, CY + LANE);    // S -> W
                case 2: return new Vector2(CX + LANE, H + 40f); // W -> N
                default: return new Vector2(W + 40f, CY - LANE); // N -> E
            }
        }
        switch (dir)
        {
            case 0: return new Vector2(CX + LANE, H + 40f);  // E -> N
            case 1: return new Vector2(W + 40f, CY - LANE);  // S -> E
            case 2: return new Vector2(CX - LANE, -40f);     // W -> S
            default: return new Vector2(-40f, CY + LANE);    // N -> W
        }
    }
    static Vector2 EdgePoint(int dir)
    {
        switch (dir)
        {
            case 0: return new Vector2(CX - ROAD, CY - LANE);
            case 1: return new Vector2(CX - LANE, CY + ROAD);
            case 2: return new Vector2(CX + ROAD, CY + LANE);
            default: return new Vector2(CX + LANE, CY - ROAD);
        }
    }
    static List<Vector2> Bezier(Vector2 p0, Vector2 p1, Vector2 p2, int n)
    {
        var pts = new List<Vector2>();
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n, u = 1f - t;
            pts.Add(new Vector2(
                u * u * p0.x + 2f * u * t * p1.x + t * t * p2.x,
                u * u * p0.y + 2f * u * t * p1.y + t * t * p2.y));
        }
        return pts;
    }

    void BuildPath(Car c, int dir, string turn)
    {
        c.dir = dir; c.turn = turn;
        var pts = new List<Vector2> { SpawnPoint(dir) };
        Vector2 e = EdgePoint(dir);
        if (turn == "straight")
        {
            pts.Add(e); pts.Add(ExitPoint(dir, turn));
        }
        else if (turn == "right")
        {
            Vector2 p1, p2;
            switch (dir)
            {
                case 0: p1 = new Vector2(CX - LANE, CY - LANE); p2 = new Vector2(CX - LANE, CY - ROAD - 14f); break;
                case 1: p1 = new Vector2(CX - LANE, CY + LANE); p2 = new Vector2(CX - ROAD - 14f, CY + LANE); break;
                case 2: p1 = new Vector2(CX + LANE, CY + LANE); p2 = new Vector2(CX + LANE, CY + ROAD + 14f); break;
                default: p1 = new Vector2(CX + LANE, CY - LANE); p2 = new Vector2(CX + ROAD + 14f, CY - LANE); break;
            }
            pts.AddRange(Bezier(e, p1, p2, 12));
            pts.Add(ExitPoint(dir, turn));
        }
        else
        {
            Vector2 q2;
            switch (dir)
            {
                case 0: q2 = new Vector2(CX + LANE, CY + ROAD + 14f); break;
                case 1: q2 = new Vector2(CX + ROAD + 14f, CY - LANE); break;
                case 2: q2 = new Vector2(CX - LANE, CY - ROAD - 14f); break;
                default: q2 = new Vector2(CX - ROAD - 14f, CY + LANE); break;
            }
            pts.AddRange(Bezier(e, new Vector2(CX, CY), q2, 16));
            pts.Add(ExitPoint(dir, turn));
        }
        c.pts = pts;
        c.cum = new float[pts.Count];
        for (int i = 1; i < pts.Count; i++)
            c.cum[i] = c.cum[i - 1] + Vector2.Distance(pts[i - 1], pts[i]);
        c.len = c.cum[pts.Count - 1];
        c.stopS = c.cum[1] - 8f;
    }

    Vector2 PosOnPath(Car c, float s, out float angle)
    {
        var pts = c.pts; var cum = c.cum;
        if (s <= 0f) { angle = Mathf.Atan2(pts[1].y - pts[0].y, pts[1].x - pts[0].x); return pts[0]; }
        if (s >= c.len)
        {
            int n = pts.Count;
            angle = Mathf.Atan2(pts[n - 1].y - pts[n - 2].y, pts[n - 1].x - pts[n - 2].x);
            return pts[n - 1];
        }
        int i = 1;
        while (i < cum.Length - 1 && cum[i] < s) i++;
        float seg = cum[i] - cum[i - 1]; if (seg <= 0f) seg = 1f;
        float t = (s - cum[i - 1]) / seg;
        angle = Mathf.Atan2(pts[i].y - pts[i - 1].y, pts[i].x - pts[i - 1].x);
        return new Vector2(
            pts[i - 1].x + (pts[i].x - pts[i - 1].x) * t,
            pts[i - 1].y + (pts[i].y - pts[i - 1].y) * t);
    }

    // ================= lights =================
    static string LightFor(int dir) { return (dir == 0 || dir == 2) ? "EW" : "NS"; }
    string LightState(int dir)
    {
        string mine = LightFor(dir);
        if (axis == mine) return phase == "green" ? "green" : "yellow";
        return "red";
    }
    void SwitchLights() { if (phase == "green") { phase = "yellow"; phaseTimer = YELLOW_TIME; } }

    void UpdateLights(float dt)
    {
        if (phase == "yellow")
        {
            phaseTimer -= dt;
            if (phaseTimer <= 0f) { phase = "green"; axis = (axis == "EW") ? "NS" : "EW"; }
        }
        if (autoMode)
        {
            autoTimer -= dt;
            if (autoTimer <= 0f) { SwitchLights(); autoTimer = autoInterval * (0.8f + Random.value * 0.5f); }
        }
    }

    // ================= cars =================
    void TrySpawn()
    {
        int dir = Random.Range(0, 4);
        float r = Random.value;
        string turn = r < 0.55f ? "straight" : (r < 0.8f ? "right" : "left");
        Vector2 sp = SpawnPoint(dir);
        foreach (var c in cars)
            if (c.active && Mathf.Abs(c.pos.x - sp.x) < 50f && Mathf.Abs(c.pos.y - sp.y) < 50f) return;
        Car car = null;
        foreach (var c in cars) if (!c.active) { car = c; break; }
        if (car == null) return;
        BuildPath(car, dir, turn);
        car.s = 0f; car.speed = MAX_SPEED * 0.7f; car.active = true;
        car.color = CAR_COLORS[Random.Range(0, CAR_COLORS.Length)];
        car.pos = PosOnPath(car, 0f, out car.angle);
        car.go.SetActive(true);
        car.go.GetComponent<SpriteRenderer>().color = car.color;
    }

    void UpdateCars(float dt)
    {
        foreach (var c in cars)
        {
            if (!c.active) continue;
            float target = MAX_SPEED;
            string st = LightState(c.dir);
            if (c.s < c.stopS + 2f && st != "green")
                target = Mathf.Max(0f, Mathf.Min(target, (c.stopS - c.s) * 6f));
            float cosA = Mathf.Cos(c.angle), sinA = Mathf.Sin(c.angle);
            foreach (var o in cars)
            {
                if (o == c || !o.active) continue;
                float rx = o.pos.x - c.pos.x, ry = o.pos.y - c.pos.y;
                float dx = rx * cosA + ry * sinA;
                float dy = -rx * sinA + ry * cosA;
                if (dx > 0f && dx < CAR_L + 10f && Mathf.Abs(dy) < CAR_W)
                    target = Mathf.Min(target, Mathf.Max(0f, (dx - CAR_L - 2f) * 6f));
            }
            if (target > c.speed) c.speed = Mathf.Min(target, c.speed + ACCEL * dt);
            else c.speed = Mathf.Max(target, c.speed - DECEL * dt);
            c.s += c.speed * dt;
            c.pos = PosOnPath(c, c.s, out c.angle);
            if (c.s >= c.len - 1f) { c.active = false; c.go.SetActive(false); score += 10; }
        }
        // collisions
        for (int a = 0; a < cars.Count; a++)
        {
            var ca = cars[a];
            if (!ca.active) continue;
            float caCos = Mathf.Cos(ca.angle), caSin = Mathf.Sin(ca.angle);
            for (int b = a + 1; b < cars.Count; b++)
            {
                var cb = cars[b];
                if (!cb.active) continue;
                float rx = cb.pos.x - ca.pos.x, ry = cb.pos.y - ca.pos.y;
                float dx = rx * caCos + ry * caSin;
                float dy = -rx * caSin + ry * caCos;
                if (Mathf.Abs(dx) < CAR_L - 6f && Mathf.Abs(dy) < CAR_W - 3f)
                {
                    ca.active = cb.active = false;
                    ca.go.SetActive(false); cb.go.SetActive(false);
                    crashes++; flash = 0.35f; shake = 14f;
                    Boom((ca.pos.x + cb.pos.x) / 2f, (ca.pos.y + cb.pos.y) / 2f);
                    if (crashes >= MAX_CRASHES) EndGame();
                }
            }
        }
    }

    void Boom(float x, float y)
    {
        for (int i = 0; i < 22; i++)
        {
            float a = Random.value * Mathf.PI * 2f, sp = 40f + Random.value * 160f;
            sparks.Add(new Spark {
                p = new Vector2(x, y),
                v = new Vector2(Mathf.Cos(a) * sp, Mathf.Sin(a) * sp),
                life = 0.5f + Random.value * 0.5f,
                c = Random.value < 0.5f ? new Color(1f, 0.62f, 0.10f) : new Color(1f, 0.23f, 0.19f)
            });
        }
    }

    // ================= difficulty =================
    void UpdateDifficulty(float dt)
    {
        elapsed += dt;
        level = 1 + (int)(elapsed / 30f);
        spawnInterval = Mathf.Max(0.45f, 1.6f - elapsed / 120f);
        spawnTimer -= dt;
        if (spawnTimer <= 0f) { TrySpawn(); spawnTimer = spawnInterval * (0.6f + Random.value * 0.8f); }
        if (nightAuto)
        {
            nightTimer += dt;
            if (nightTimer > 40f) { nightTimer = 0f; night = night > 0.5f ? 0f : 1f; }
        }
    }

    // ================= flow =================
    void StartGame()
    {
        foreach (var c in cars) { c.active = false; c.go.SetActive(false); }
        sparks.Clear();
        score = 0; crashes = 0; elapsed = 0f; level = 1;
        axis = "EW"; phase = "green"; phaseTimer = 0f;
        spawnTimer = 0.4f; spawnInterval = 1.6f;
        autoTimer = 6f; shake = 0f; flash = 0f;
        gameOver = false; paused = false; running = true;
    }

    void EndGame()
    {
        gameOver = true; running = false;
        if (score > best) { best = score; PlayerPrefs.SetInt("ic_best_unity", best); PlayerPrefs.Save(); }
        overlayTitle = "Game Over";
        overlayText = "The intersection collapsed after " + crashes + " crashes.\n" +
            "Final score: " + score + "  ·  Best: " + best + "  ·  Survived " + FmtTime(elapsed);
        overlayBtn = "Play again";
    }

    static string FmtTime(float s)
    {
        int m = (int)(s / 60f), ss = (int)(s % 60f);
        return m + ":" + (ss < 10 ? "0" : "") + ss;
    }

    // ================= input =================
    void HandleInput()
    {
        if (Input.GetMouseButtonDown(0) && running)
        {
            Vector3 w = cam.ScreenToWorldPoint(Input.mousePosition);
            for (int i = 0; i < 4; i++)
                if (Mathf.Abs(w.x - lightPos[i].x) < 20f && Mathf.Abs(w.y - lightPos[i].y) < 20f) { SwitchLights(); break; }
        }
        if (Input.GetKeyDown(KeyCode.Space) && running) SwitchLights();
        if (Input.GetKeyDown(KeyCode.A)) { autoMode = !autoMode; if (autoMode) autoTimer = 3f; }
        if (Input.GetKeyDown(KeyCode.N)) { nightAuto = false; night = night > 0.5f ? 0f : 1f; }
        if (Input.GetKeyDown(KeyCode.P) && running) paused = !paused;
        if (Input.GetKeyDown(KeyCode.R)) StartGame();
    }

    // ================= per-frame =================
    void Update()
    {
        HandleInput();
        float dt = Time.deltaTime;
        if (running && !paused)
        {
            UpdateLights(dt);
            UpdateDifficulty(dt);
            UpdateCars(dt);
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                s.p += s.v * dt; s.v *= 0.92f; s.life -= dt;
                if (s.life <= 0f) sparks.RemoveAt(i);
            }
            if (shake > 0f) shake = Mathf.Max(0f, shake - dt * 30f);
            if (flash > 0f) flash = Mathf.Max(0f, flash - dt);
        }
        Render(dt);
    }

    void Render(float dt)
    {
        // car sprites
        foreach (var c in cars)
        {
            if (!c.active) continue;
            c.go.transform.position = new Vector3(c.pos.x, c.pos.y, 0f);
            c.go.transform.rotation = Quaternion.Euler(0f, 0f, c.angle * Mathf.Rad2Deg);
        }
        // sparks as camera-facing GUI-less quads would need objects; draw them in OnGUI instead.
        // lights
        for (int i = 0; i < 4; i++)
        {
            string st = (axis == lightAxis[i]) ? (phase == "green" ? "green" : "yellow") : "red";
            Color col = st == "green" ? new Color(0.18f, 1f, 0.48f) : (st == "yellow" ? new Color(1f, 0.82f, 0.18f) : new Color(1f, 0.25f, 0.25f));
            lightInner[i].color = col;
        }
        // day/night tint
        cam.backgroundColor = Color.Lerp(DAY_GRASS, NIGHT_GRASS, night);
        roadHSr.color = roadVSr.color = Color.Lerp(DAY_ROAD, NIGHT_ROAD, night);
        foreach (var d in dashSr) d.color = Color.Lerp(DAY_LINE, NIGHT_LINE, night);
        foreach (var s in stopSr) s.color = Color.Lerp(Color.white, new Color(0.67f, 0.67f, 0.63f), night);
        // camera shake
        if (shake > 0f)
            cam.transform.position = new Vector3(CX + Random.Range(-shake, shake) * 0.5f,
                                                  CY + Random.Range(-shake, shake) * 0.5f, -10f);
        else
            cam.transform.position = new Vector3(CX, CY, -10f);
    }

    // ================= HUD (OnGUI) =================
    void OnGUI()
    {
        GUI.color = Color.white;
        GUI.Label(new Rect(10, 8, 420, 24),
            "Score: " + score + "   Best: " + best + "   Crashes: " + crashes + "/" + MAX_CRASHES +
            "   Time: " + FmtTime(elapsed) + "   Level: " + level);
        if (GUI.Button(new Rect(10, 34, 150, 28), "Switch lights (Space)")) { if (running) SwitchLights(); }
        if (GUI.Button(new Rect(168, 34, 120, 28), "Auto: " + (autoMode ? "on" : "off"))) { autoMode = !autoMode; if (autoMode) autoTimer = 3f; }
        if (GUI.Button(new Rect(296, 34, 110, 28), night > 0.5f ? "Day (N)" : "Night (N)")) { nightAuto = false; night = night > 0.5f ? 0f : 1f; }
        if (GUI.Button(new Rect(414, 34, 100, 28), paused ? "Resume (P)" : "Pause (P)")) { if (running) paused = !paused; }
        if (GUI.Button(new Rect(522, 34, 100, 28), "Restart (R)")) StartGame();
        GUI.Label(new Rect(10, 66, 700, 22),
            "Click a traffic light or press Space to switch green. A=auto  N=day/night  P=pause  R=restart. Ad-free, offline.");

        // crash sparks + flash drawn over everything
        if (flash > 0f)
        {
            GUI.color = new Color(1f, 0.24f, 0.16f, flash * 0.9f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }
        foreach (var s in sparks)
        {
            Vector3 sp = cam.WorldToScreenPoint(new Vector3(s.p.x, s.p.y, 0f));
            GUI.color = new Color(s.c.r, s.c.g, s.c.b, Mathf.Clamp01(s.life * 1.6f));
            GUI.DrawTexture(new Rect(sp.x - 2, Screen.height - sp.y - 2, 4, 4), Texture2D.whiteTexture);
        }
        GUI.color = Color.white;

        if (!running)
        {
            GUI.Box(new Rect(Screen.width / 2 - 260, Screen.height / 2 - 110, 520, 220), "");
            GUI.Label(new Rect(Screen.width / 2 - 240, Screen.height / 2 - 95, 480, 30), overlayTitle);
            GUI.Label(new Rect(Screen.width / 2 - 240, Screen.height / 2 - 55, 480, 110),
                overlayText + "\n\nTake control of the traffic lights. Cars that finish their route score 10 points.\n" +
                "3 crashes = game over. Traffic gets denser over time.");
            if (GUI.Button(new Rect(Screen.width / 2 - 60, Screen.height / 2 + 80, 120, 34), overlayBtn))
                StartGame();
        }
        else if (paused)
        {
            GUI.Box(new Rect(Screen.width / 2 - 100, Screen.height / 2 - 30, 200, 60), "Paused — press P to resume");
        }
    }
}
