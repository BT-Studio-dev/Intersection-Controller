// Intersection Controller — Original Clean-Room Unity PC Edition (Win 7 / 10 / 11)
// 100% original C# code & procedural sprites. Zero ads, zero analytics, offline.
// Boots automatically when Main.unity loads via RuntimeInitializeOnLoadMethod.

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

    public enum GameMode { Target = 0, HighScore = 1, Simulation = 2 }
    public enum VehicleKind { Car, Taxi, Bus, Truck, Emergency, Train }
    public enum SignalState { Red, Yellow, Green }

    class Node
    {
        public int id;
        public Vector2 p;
        public bool spawn, sink, rail;
    }

    class Edge
    {
        public int id, from, to;
        public Vector2 ctrl;
        public bool curved, rail, hasSignal;
        public SignalState sig = SignalState.Green, nextSig = SignalState.Green;
        public float sigTimer;
        public List<Vector2> pts = new List<Vector2>();
        public float[] cum;
        public float len;
        public Vector2 sigPos;
        public SpriteRenderer sigRing, sigLamp;

        public void Build(Dictionary<int, Node> nodes)
        {
            pts.Clear();
            Vector2 a = nodes[from].p, b = nodes[to].p;
            if (!curved) { pts.Add(a); pts.Add(b); }
            else
            {
                for (int i = 0; i <= 16; i++)
                {
                    float t = i / 16f, u = 1f - t;
                    pts.Add(u * u * a + 2f * u * t * ctrl + t * t * b);
                }
            }
            cum = new float[pts.Count];
            for (int i = 1; i < pts.Count; i++)
                cum[i] = cum[i - 1] + Vector2.Distance(pts[i - 1], pts[i]);
            len = Mathf.Max(1f, cum[pts.Count - 1]);

            float ang;
            Vector2 bp = Eval(Mathf.Max(0f, len - 24f), out ang);
            // Right-hand side normal in Unity y-up coords is (sin(ang), -cos(ang))
            Vector2 rightNormal = new Vector2(Mathf.Sin(ang), -Mathf.Cos(ang));
            sigPos = bp + rightNormal * 18f;
        }

        public Vector2 Eval(float s, out float angle)
        {
            if (s <= 0f) { angle = Mathf.Atan2(pts[1].y - pts[0].y, pts[1].x - pts[0].x); return pts[0]; }
            if (s >= len)
            {
                int n = pts.Count;
                angle = Mathf.Atan2(pts[n - 1].y - pts[n - 2].y, pts[n - 1].x - pts[n - 2].x);
                return pts[n - 1];
            }
            int i = 1;
            while (i < cum.Length - 1 && cum[i] < s) i++;
            float seg = Mathf.Max(0.001f, cum[i] - cum[i - 1]);
            float t = (s - cum[i - 1]) / seg;
            angle = Mathf.Atan2(pts[i].y - pts[i - 1].y, pts[i].x - pts[i - 1].x);
            return Vector2.Lerp(pts[i - 1], pts[i], t);
        }
    }

    class MapPreset
    {
        public string id, world, title;
        public int targetScore;
        public float timeLimit;
        public System.Action<Dictionary<int, Node>, List<Edge>> builder;
    }

    class Veh
    {
        public VehicleKind kind;
        public List<Edge> route;
        public int idx;
        public float s, speed, maxSpeed, len, wid, angle, wait, maxPatience;
        public bool manualStop, crashed;
        public float crashTimer;
        public Vector2 pos;
        public GameObject go;
        public SpriteRenderer sr;
    }

    static readonly Color[] PALETTE = {
        new Color(0.91f,0.30f,0.24f), new Color(0.20f,0.60f,0.86f),
        new Color(0.18f,0.80f,0.44f), new Color(0.61f,0.35f,0.71f),
        new Color(0.90f,0.49f,0.13f), new Color(0.93f,0.94f,0.95f),
        new Color(0.10f,0.74f,0.61f)
    };

    Sprite whiteSprite;
    Camera cam;
    Transform mapRoot;

    readonly List<MapPreset> presets = new List<MapPreset>();
    readonly Dictionary<int, Node> nodes = new Dictionary<int, Node>();
    readonly List<Edge> edges = new List<Edge>();
    readonly Dictionary<int, List<Edge>> outgoing = new Dictionary<int, List<Edge>>();
    readonly List<Veh> vehicles = new List<Veh>();
    readonly HashSet<int> swiped = new HashSet<int>();

    bool inMenu = true, paused, ended, won, nightMode, autoPhases;
    int autoPhaseStep;
    float autoPhaseTimer = 6f;
    GameMode mode = GameMode.HighScore;
    MapPreset currentPreset;
    Veh inspected;

    int score, crashes;
    float elapsed, spawnTimer, trainTimer = 10f, trafficScale = 1f;
    float camZoom = 340f;
    Vector2 camPan;
    Vector3 lastMouse;
    bool swiping;
    string endMessage = "";

    void Awake()
    {
        cam = Camera.main;
        if (cam == null)
        {
            var cgo = new GameObject("Main Camera");
            cam = cgo.AddComponent<Camera>();
            cgo.tag = "MainCamera";
        }
        cam.orthographic = true;
        cam.orthographicSize = camZoom;
        cam.transform.position = new Vector3(0f, 0f, -10f);

        var tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

        RegisterPresets();
    }

    // Builds a 4-way junction in Unity y-up coordinates:
    // [0]=W_in, [1]=W_out, [2]=N_in, [3]=N_out, [4]=E_in, [5]=E_out, [6]=S_in, [7]=S_out
    static int[] AddJunction(Dictionary<int, Node> ns, List<Edge> es, ref int id, float cx, float cy)
    {
        const float L = 18f, B = 40f;
        int wIn = id++, wOut = id++, nIn = id++, nOut = id++, eIn = id++, eOut = id++, sIn = id++, sOut = id++;
        ns[wIn] = new Node { id = wIn, p = new Vector2(cx - B, cy - L) };
        ns[wOut] = new Node { id = wOut, p = new Vector2(cx - B, cy + L) };
        ns[nIn] = new Node { id = nIn, p = new Vector2(cx - L, cy + B) };
        ns[nOut] = new Node { id = nOut, p = new Vector2(cx + L, cy + B) };
        ns[eIn] = new Node { id = eIn, p = new Vector2(cx + B, cy + L) };
        ns[eOut] = new Node { id = eOut, p = new Vector2(cx + B, cy - L) };
        ns[sIn] = new Node { id = sIn, p = new Vector2(cx + L, cy - B) };
        ns[sOut] = new Node { id = sOut, p = new Vector2(cx - L, cy - B) };

        AddStraight(ns, es, wIn, eOut, false, SignalState.Green);
        AddCurve(ns, es, wIn, sOut, new Vector2(cx - L, cy - L), false, SignalState.Green);
        AddCurve(ns, es, wIn, nOut, new Vector2(cx + 4f, cy - 4f), false, SignalState.Green);

        AddStraight(ns, es, nIn, sOut, false, SignalState.Green);
        AddCurve(ns, es, nIn, wOut, new Vector2(cx - L, cy + L), false, SignalState.Green);
        AddCurve(ns, es, nIn, eOut, new Vector2(cx - 4f, cy - 4f), false, SignalState.Green);

        AddStraight(ns, es, eIn, wOut, false, SignalState.Green);
        AddCurve(ns, es, eIn, nOut, new Vector2(cx + L, cy + L), false, SignalState.Green);
        AddCurve(ns, es, eIn, sOut, new Vector2(cx - 4f, cy + 4f), false, SignalState.Green);

        AddStraight(ns, es, sIn, nOut, false, SignalState.Green);
        AddCurve(ns, es, sIn, eOut, new Vector2(cx + L, cy - L), false, SignalState.Green);
        AddCurve(ns, es, sIn, wOut, new Vector2(cx + 4f, cy + 4f), false, SignalState.Green);

        return new[] { wIn, wOut, nIn, nOut, eIn, eOut, sIn, sOut };
    }

    static void AddStraight(Dictionary<int, Node> ns, List<Edge> es, int a, int b, bool sig, SignalState st)
    {
        var e = new Edge { id = es.Count + 1, from = a, to = b, hasSignal = sig, sig = st, nextSig = st, rail = ns[a].rail && ns[b].rail };
        e.Build(ns);
        es.Add(e);
    }

    static void AddCurve(Dictionary<int, Node> ns, List<Edge> es, int a, int b, Vector2 ctrl, bool sig, SignalState st)
    {
        var e = new Edge { id = es.Count + 1, from = a, to = b, ctrl = ctrl, curved = true, hasSignal = sig, sig = st, nextSig = st, rail = ns[a].rail && ns[b].rail };
        e.Build(ns);
        es.Add(e);
    }

    static void CapArm(Dictionary<int, Node> ns, List<Edge> es, ref int id, int inPort, int outPort, Vector2 dirOutward, float len, SignalState st)
    {
        int sp = id++, sk = id++;
        ns[sp] = new Node { id = sp, p = ns[inPort].p + dirOutward * len, spawn = true };
        ns[sk] = new Node { id = sk, p = ns[outPort].p + dirOutward * len, sink = true };
        AddStraight(ns, es, sp, inPort, true, st);
        AddStraight(ns, es, outPort, sk, false, SignalState.Green);
    }

    void RegisterPresets()
    {
        presets.Add(new MapPreset {
            id = "sub1", world = "Suburb", title = "1. Maple Cross", targetScore = 200, timeLimit = 110f,
            builder = (ns, es) => {
                int id = 1;
                var j = AddJunction(ns, es, ref id, 0f, 0f);
                CapArm(ns, es, ref id, j[0], j[1], Vector2.left, 360f, SignalState.Green);
                CapArm(ns, es, ref id, j[4], j[5], Vector2.right, 360f, SignalState.Green);
                CapArm(ns, es, ref id, j[2], j[3], Vector2.up, 260f, SignalState.Red);
                CapArm(ns, es, ref id, j[6], j[7], Vector2.down, 260f, SignalState.Red);
            }
        });

        presets.Add(new MapPreset {
            id = "sub2", world = "Suburb", title = "2. Twin Elm Blvd", targetScore = 280, timeLimit = 130f,
            builder = (ns, es) => {
                int id = 1;
                var jL = AddJunction(ns, es, ref id, -190f, 0f);
                var jR = AddJunction(ns, es, ref id, 190f, 0f);
                AddStraight(ns, es, jL[5], jR[0], true, SignalState.Green);
                AddStraight(ns, es, jR[1], jL[4], true, SignalState.Green);
                CapArm(ns, es, ref id, jL[0], jL[1], Vector2.left, 260f, SignalState.Green);
                CapArm(ns, es, ref id, jL[2], jL[3], Vector2.up, 240f, SignalState.Red);
                CapArm(ns, es, ref id, jL[6], jL[7], Vector2.down, 240f, SignalState.Red);
                CapArm(ns, es, ref id, jR[4], jR[5], Vector2.right, 260f, SignalState.Green);
                CapArm(ns, es, ref id, jR[2], jR[3], Vector2.up, 240f, SignalState.Red);
                CapArm(ns, es, ref id, jR[6], jR[7], Vector2.down, 240f, SignalState.Red);
            }
        });

        presets.Add(new MapPreset {
            id = "dt1", world = "Downtown", title = "3. Central 2x2 Grid", targetScore = 360, timeLimit = 150f,
            builder = (ns, es) => {
                int id = 1;
                var nw = AddJunction(ns, es, ref id, -170f, 130f);
                var ne = AddJunction(ns, es, ref id, 170f, 130f);
                var sw = AddJunction(ns, es, ref id, -170f, -130f);
                var se = AddJunction(ns, es, ref id, 170f, -130f);
                AddStraight(ns, es, nw[5], ne[0], true, SignalState.Green);
                AddStraight(ns, es, ne[1], nw[4], true, SignalState.Green);
                AddStraight(ns, es, sw[5], se[0], true, SignalState.Green);
                AddStraight(ns, es, se[1], sw[4], true, SignalState.Green);
                AddStraight(ns, es, nw[7], sw[2], true, SignalState.Red);
                AddStraight(ns, es, sw[3], nw[6], true, SignalState.Red);
                AddStraight(ns, es, ne[7], se[2], true, SignalState.Red);
                AddStraight(ns, es, se[3], ne[6], true, SignalState.Red);
                CapArm(ns, es, ref id, nw[0], nw[1], Vector2.left, 230f, SignalState.Green);
                CapArm(ns, es, ref id, nw[2], nw[3], Vector2.up, 180f, SignalState.Red);
                CapArm(ns, es, ref id, ne[2], ne[3], Vector2.up, 180f, SignalState.Red);
                CapArm(ns, es, ref id, ne[4], ne[5], Vector2.right, 230f, SignalState.Green);
                CapArm(ns, es, ref id, sw[0], sw[1], Vector2.left, 230f, SignalState.Green);
                CapArm(ns, es, ref id, sw[6], sw[7], Vector2.down, 180f, SignalState.Red);
                CapArm(ns, es, ref id, se[6], se[7], Vector2.down, 180f, SignalState.Red);
                CapArm(ns, es, ref id, se[4], se[5], Vector2.right, 230f, SignalState.Green);
            }
        });

        presets.Add(new MapPreset {
            id = "ind1", world = "Industrial", title = "4. Harbor Rail Crossing", targetScore = 340, timeLimit = 145f,
            builder = (ns, es) => {
                int id = 1;
                var jL = AddJunction(ns, es, ref id, -180f, 0f);
                var jR = AddJunction(ns, es, ref id, 180f, 0f);
                AddStraight(ns, es, jL[5], jR[0], true, SignalState.Green);
                AddStraight(ns, es, jR[1], jL[4], true, SignalState.Green);
                CapArm(ns, es, ref id, jL[0], jL[1], Vector2.left, 250f, SignalState.Green);
                CapArm(ns, es, ref id, jL[2], jL[3], Vector2.up, 240f, SignalState.Red);
                CapArm(ns, es, ref id, jL[6], jL[7], Vector2.down, 240f, SignalState.Red);
                CapArm(ns, es, ref id, jR[4], jR[5], Vector2.right, 250f, SignalState.Green);
                CapArm(ns, es, ref id, jR[2], jR[3], Vector2.up, 240f, SignalState.Red);
                CapArm(ns, es, ref id, jR[6], jR[7], Vector2.down, 240f, SignalState.Red);
                int r1 = id++, r2 = id++;
                ns[r1] = new Node { id = r1, p = new Vector2(0f, 340f), spawn = true, rail = true };
                ns[r2] = new Node { id = r2, p = new Vector2(0f, -340f), sink = true, rail = true };
                AddStraight(ns, es, r1, r2, false, SignalState.Green);
            }
        });
    }

    SpriteRenderer MakeQuad(string nm, Vector2 pos, float w, float h, float rotDeg, Color col, int order)
    {
        var go = new GameObject(nm);
        go.transform.SetParent(mapRoot, false);
        go.transform.position = new Vector3(pos.x, pos.y, 0f);
        go.transform.localScale = new Vector3(w, h, 1f);
        go.transform.rotation = Quaternion.Euler(0f, 0f, rotDeg);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = whiteSprite;
        sr.color = col;
        sr.sortingOrder = order;
        return sr;
    }

    void StartPreset(MapPreset preset)
    {
        currentPreset = preset;
        if (mapRoot != null) Destroy(mapRoot.gameObject);
        mapRoot = new GameObject("MapRoot").transform;

        foreach (var v in vehicles) if (v.go != null) Destroy(v.go);
        vehicles.Clear();
        nodes.Clear();
        edges.Clear();
        outgoing.Clear();

        preset.builder(nodes, edges);
        foreach (int k in nodes.Keys) outgoing[k] = new List<Edge>();
        foreach (var e in edges) outgoing[e.from].Add(e);

        // Build visual road segments & signal lamps
        Color roadCol = new Color(0.23f, 0.24f, 0.27f);
        Color railCol = new Color(0.45f, 0.34f, 0.24f);
        foreach (var e in edges)
        {
            for (int i = 1; i < e.pts.Count; i++)
            {
                Vector2 a = e.pts[i - 1], b = e.pts[i];
                Vector2 mid = (a + b) * 0.5f;
                float d = Vector2.Distance(a, b) + 4f;
                float ang = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
                MakeQuad("seg", mid, d, e.rail ? 14f : 24f, ang, e.rail ? railCol : roadCol, e.rail ? 1 : 0);
            }
            if (e.hasSignal)
            {
                e.sigRing = MakeQuad("sigBox", e.sigPos, 22f, 22f, 0f, new Color(0.11f, 0.13f, 0.17f), 3);
                e.sigLamp = MakeQuad("sigLamp", e.sigPos, 14f, 14f, 0f, Color.green, 4);
            }
        }

        score = 0; crashes = 0; elapsed = 0f; spawnTimer = 0.4f; trainTimer = 9f;
        paused = false; ended = false; won = false; inMenu = false; inspected = null;
        camPan = Vector2.zero; camZoom = 340f;
    }

    void ToggleSignal(Edge e)
    {
        if (!e.hasSignal) return;
        if (e.sig == SignalState.Green) { e.sig = SignalState.Yellow; e.nextSig = SignalState.Red; e.sigTimer = 1.1f; }
        else if (e.sig == SignalState.Red) { e.sig = SignalState.Green; e.nextSig = SignalState.Green; e.sigTimer = 0f; }
    }

    List<Edge> RandomRoute(int startId)
    {
        var r = new List<Edge>();
        var seen = new HashSet<int> { startId };
        int cur = startId;
        for (int step = 0; step < 30; step++)
        {
            if (step > 0 && nodes[cur].sink) return r;
            var opts = outgoing[cur];
            if (opts.Count == 0) return step > 0 ? r : null;
            var valid = new List<Edge>();
            foreach (var o in opts) if (!seen.Contains(o.to)) valid.Add(o);
            if (valid.Count == 0) valid = opts;
            var pick = valid[Random.Range(0, valid.Count)];
            r.Add(pick);
            cur = pick.to;
            seen.Add(cur);
            if (nodes[cur].sink) return r;
        }
        return r.Count > 0 ? r : null;
    }

    void TrySpawnVehicle(bool railOnly)
    {
        var sps = new List<Node>();
        foreach (var n in nodes.Values) if (n.spawn && n.rail == railOnly) sps.Add(n);
        if (sps.Count == 0) return;
        var sp = sps[Random.Range(0, sps.Count)];
        foreach (var v in vehicles) if (Vector2.Distance(v.pos, sp.p) < 56f) return;
        var route = RandomRoute(sp.id);
        if (route == null || route.Count == 0) return;

        VehicleKind k = railOnly ? VehicleKind.Train : VehicleKind.Car;
        float len = 24f, wid = 12f, spd = 140f, pat = 24f;
        Color col = PALETTE[Random.Range(0, PALETTE.Length)];
        if (railOnly) { len = 108f; wid = 15f; spd = 190f; pat = 999f; col = new Color(0.83f, 0.33f, 0f); }
        else
        {
            float r = Random.value;
            if (r < 0.15f) { k = VehicleKind.Taxi; col = new Color(0.96f, 0.78f, 0.1f); }
            else if (r < 0.28f) { k = VehicleKind.Bus; len = 38f; wid = 14f; spd = 112f; col = new Color(0.16f, 0.5f, 0.73f); }
            else if (r < 0.40f) { k = VehicleKind.Truck; len = 40f; wid = 14f; spd = 108f; col = new Color(0.58f, 0.65f, 0.65f); }
            else if (r < 0.46f) { k = VehicleKind.Emergency; len = 27f; wid = 13f; spd = 172f; pat = 18f; col = Color.white; }
        }

        float ang;
        Vector2 p0 = route[0].Eval(0f, out ang);
        var sr = MakeQuad("veh", p0, len, wid, ang * Mathf.Rad2Deg, col, 2);
        vehicles.Add(new Veh {
            kind = k, route = route, idx = 0, s = 0f, speed = spd * 0.7f, maxSpeed = spd,
            len = len, wid = wid, pos = p0, angle = ang, maxPatience = pat, go = sr.gameObject, sr = sr
        });
    }

    void Update()
    {
        cam.backgroundColor = nightMode ? new Color(0.06f, 0.10f, 0.08f) : new Color(0.17f, 0.30f, 0.16f);
        if (inMenu) return;

        // Pan & zoom
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.001f)
            camZoom = Mathf.Clamp(camZoom * (1f - scroll * 0.8f), 160f, 620f);
        if (Input.GetMouseButtonDown(1)) lastMouse = Input.mousePosition;
        if (Input.GetMouseButton(1))
        {
            Vector3 d = cam.ScreenToWorldPoint(Input.mousePosition) - cam.ScreenToWorldPoint(lastMouse);
            camPan -= new Vector2(d.x, d.y);
            lastMouse = Input.mousePosition;
        }
        cam.orthographicSize = camZoom;
        cam.transform.position = new Vector3(camPan.x, camPan.y, -10f);

        // Swipe or click signals
        if (Input.GetMouseButtonDown(0) && !ended && Input.mousePosition.y < Screen.height - 72f)
        {
            swiped.Clear();
            swiping = true;
            Vector2 mw = cam.ScreenToWorldPoint(Input.mousePosition);
            if (!SwipeAt(mw))
            {
                foreach (var v in vehicles)
                {
                    if (Vector2.Distance(mw, v.pos) < 22f)
                    {
                        if (inspected == v) v.manualStop = !v.manualStop;
                        else inspected = v;
                        break;
                    }
                }
            }
        }
        if (Input.GetMouseButton(0) && swiping && !ended)
            SwipeAt(cam.ScreenToWorldPoint(Input.mousePosition));
        if (Input.GetMouseButtonUp(0)) { swiping = false; swiped.Clear(); }

        if (Input.GetKeyDown(KeyCode.Space)) foreach (var e in edges) ToggleSignal(e);
        if (Input.GetKeyDown(KeyCode.X)) foreach (var e in edges) if (e.hasSignal && e.sig == SignalState.Green) ToggleSignal(e);
        if (Input.GetKeyDown(KeyCode.A)) { autoPhases = !autoPhases; if (autoPhases) { autoPhaseStep = 0; autoPhaseTimer = 5.5f; ApplyAutoAxis(true); } }
        if (Input.GetKeyDown(KeyCode.N)) nightMode = !nightMode;
        if (Input.GetKeyDown(KeyCode.P)) paused = !paused;
        if (Input.GetKeyDown(KeyCode.R)) StartPreset(currentPreset);

        if (!paused && !ended) StepSimulation(Time.deltaTime);

        foreach (var e in edges)
        {
            if (!e.hasSignal) continue;
            e.sigLamp.color = e.sig == SignalState.Green
                ? new Color(0.18f, 1f, 0.47f)
                : (e.sig == SignalState.Yellow ? new Color(1f, 0.83f, 0.16f) : new Color(1f, 0.24f, 0.23f));
        }
    }

    bool SwipeAt(Vector2 w)
    {
        bool hit = false;
        foreach (var e in edges)
        {
            if (!e.hasSignal || swiped.Contains(e.id)) continue;
            if (Vector2.Distance(w, e.sigPos) <= 20f)
            {
                swiped.Add(e.id);
                ToggleSignal(e);
                hit = true;
            }
        }
        return hit;
    }

    void ApplyAutoAxis(bool ewGreen)
    {
        foreach (var e in edges)
        {
            if (!e.hasSignal) continue;
            float ang;
            e.Eval(e.len, out ang);
            bool isEw = Mathf.Abs(Mathf.Cos(ang)) >= Mathf.Abs(Mathf.Sin(ang));
            if (isEw == ewGreen) { e.sig = SignalState.Green; e.nextSig = SignalState.Green; e.sigTimer = 0f; }
            else if (e.sig == SignalState.Green) { e.sig = SignalState.Yellow; e.nextSig = SignalState.Red; e.sigTimer = 1.0f; }
        }
    }

    void StepSimulation(float dt)
    {
        elapsed += dt;
        if (mode == GameMode.Target && elapsed >= currentPreset.timeLimit)
        {
            ended = true; won = score >= currentPreset.targetScore;
            endMessage = won ? "Target reached!" : "Time expired!";
            return;
        }

        foreach (var e in edges)
            if (e.sig == SignalState.Yellow && (e.sigTimer -= dt) <= 0f) e.sig = e.nextSig;

        if (autoPhases && (autoPhaseTimer -= dt) <= 0f)
        {
            autoPhaseStep = (autoPhaseStep + 1) % 4;
            if (autoPhaseStep == 0) { ApplyAutoAxis(true); autoPhaseTimer = 6f; }
            else if (autoPhaseStep == 1) { foreach (var e in edges) if (e.hasSignal && e.sig == SignalState.Green) ToggleSignal(e); autoPhaseTimer = 1.7f; }
            else if (autoPhaseStep == 2) { ApplyAutoAxis(false); autoPhaseTimer = 6f; }
            else { foreach (var e in edges) if (e.hasSignal && e.sig == SignalState.Green) ToggleSignal(e); autoPhaseTimer = 1.7f; }
        }

        spawnTimer -= dt;
        if (spawnTimer <= 0f)
        {
            TrySpawnVehicle(false);
            float ramp = mode == GameMode.HighScore ? (1f + elapsed / 95f) : 1.1f;
            spawnTimer = Mathf.Max(0.32f, 1.35f / (trafficScale * ramp));
        }
        trainTimer -= dt;
        if (trainTimer <= 0f) { TrySpawnVehicle(true); trainTimer = 18f; }

        for (int i = vehicles.Count - 1; i >= 0; i--)
        {
            var v = vehicles[i];
            if (v.crashed)
            {
                if ((v.crashTimer -= dt) <= 0f) { Destroy(v.go); vehicles.RemoveAt(i); }
                continue;
            }
            var ce = v.route[v.idx];
            Edge ne = (v.idx + 1 < v.route.Count) ? v.route[v.idx + 1] : null;
            float target = v.manualStop ? 0f : v.maxSpeed;
            if (v.kind != VehicleKind.Train)
            {
                if (ce.hasSignal && ce.sig != SignalState.Green)
                {
                    float stopS = Mathf.Max(0f, ce.len - v.len * 0.5f - 10f);
                    if (v.s <= stopS + 3f) target = Mathf.Min(target, Mathf.Max(0f, (stopS - v.s) * 6f));
                }
                else if (ne != null && ne.hasSignal && ne.sig != SignalState.Green)
                {
                    float rem = (ce.len - v.s) + Mathf.Max(0f, ne.len - v.len * 0.5f - 10f);
                    if (rem < 55f) target = Mathf.Min(target, Mathf.Max(0f, rem * 5.5f));
                }
                float ca = Mathf.Cos(v.angle), sa = Mathf.Sin(v.angle);
                foreach (var o in vehicles)
                {
                    if (o == v) continue;
                    float gap = (v.len + o.len) * 0.5f + 10f;
                    var oe = o.route[o.idx];
                    if (oe == ce && o.s > v.s)
                    {
                        float ds = o.s - v.s - gap;
                        if (ds < 34f) target = Mathf.Min(target, Mathf.Max(0f, ds * 6f));
                        continue;
                    }
                    if (ne != null && oe == ne)
                    {
                        float ds = (ce.len - v.s) + o.s - gap;
                        if (ds < 34f) target = Mathf.Min(target, Mathf.Max(0f, ds * 6f));
                        continue;
                    }
                    Vector2 r = o.pos - v.pos;
                    float dx = r.x * ca + r.y * sa, dy = -r.x * sa + r.y * ca;
                    if (dx > 0f && dx < gap + 26f && Mathf.Abs(dy) < (v.wid + o.wid) * 0.55f)
                    {
                        float dot = Mathf.Cos(v.angle) * Mathf.Cos(o.angle) + Mathf.Sin(v.angle) * Mathf.Sin(o.angle);
                        if (dot > 0.30f || mode == GameMode.Simulation)
                            target = Mathf.Min(target, Mathf.Max(0f, (dx - gap) * 6f));
                    }
                }
            }
            v.speed = target > v.speed ? Mathf.Min(target, v.speed + 330f * dt) : Mathf.Max(target, v.speed - 560f * dt);
            if (v.speed < 8f && v.kind != VehicleKind.Train)
            {
                v.wait += dt;
                if (mode != GameMode.Simulation && v.wait >= v.maxPatience)
                {
                    ended = true; won = false; endMessage = "A driver lost all patience waiting at a red light!";
                    return;
                }
            }
            else v.wait = Mathf.Max(0f, v.wait - dt * 2f);

            float mv = v.speed * dt;
            while (mv > 0f && v.idx < v.route.Count)
            {
                float rem = v.route[v.idx].len - v.s;
                if (mv < rem) { v.s += mv; mv = 0f; }
                else { mv -= rem; v.idx++; v.s = 0f; }
            }
            if (v.idx >= v.route.Count)
            {
                score += v.kind == VehicleKind.Emergency ? 25 : 10;
                int prev = PlayerPrefs.GetInt("hs_" + currentPreset.id + "_" + (int)mode, 0);
                if (score > prev) PlayerPrefs.SetInt("hs_" + currentPreset.id + "_" + (int)mode, score);
                Destroy(v.go);
                vehicles.RemoveAt(i);
                if (mode == GameMode.Target && score >= currentPreset.targetScore)
                {
                    ended = true; won = true; endMessage = "Level Passed!";
                    return;
                }
            }
            else
            {
                v.pos = v.route[v.idx].Eval(v.s, out v.angle);
                v.go.transform.position = new Vector3(v.pos.x, v.pos.y, 0f);
                v.go.transform.rotation = Quaternion.Euler(0f, 0f, v.angle * Mathf.Rad2Deg);
            }
        }

        if (mode != GameMode.Simulation)
        {
            for (int a = 0; a < vehicles.Count; a++)
            {
                var va = vehicles[a];
                if (va.crashed) continue;
                var ea = va.route[va.idx];
                float ca = Mathf.Cos(va.angle), sa = Mathf.Sin(va.angle);
                for (int b = a + 1; b < vehicles.Count; b++)
                {
                    var vb = vehicles[b];
                    if (vb.crashed) continue;
                    var eb = vb.route[vb.idx];
                    if (ea == eb || ea.to == eb.from || eb.to == ea.from || ea.from == eb.from) continue;
                    Vector2 r = vb.pos - va.pos;
                    float dx = r.x * ca + r.y * sa, dy = -r.x * sa + r.y * ca;
                    if (Mathf.Abs(dx) < (va.len + vb.len) * 0.42f && Mathf.Abs(dy) < (va.wid + vb.wid) * 0.42f)
                    {
                        va.crashed = vb.crashed = true;
                        va.crashTimer = vb.crashTimer = 2.2f;
                        va.sr.color = vb.sr.color = new Color(0.25f, 0.25f, 0.27f);
                        crashes++;
                        if (mode == GameMode.HighScore || crashes >= 3)
                        {
                            ended = true; won = false; endMessage = "Collision in the intersection!";
                            return;
                        }
                    }
                }
            }
        }
    }

    void OnGUI()
    {
        if (inMenu)
        {
            GUI.Box(new Rect(Screen.width / 2 - 260, 50, 520, 460), "INTERSECTION CONTROLLER — UNITY PC (AD-FREE)");
            GUI.Label(new Rect(Screen.width / 2 - 230, 88, 460, 26), "Select Game Mode:");
            if (GUI.Button(new Rect(Screen.width / 2 - 230, 114, 145, 32), mode == GameMode.Target ? "[Target Score]" : "Target Score")) mode = GameMode.Target;
            if (GUI.Button(new Rect(Screen.width / 2 - 75, 114, 145, 32), mode == GameMode.HighScore ? "[High Score]" : "High Score")) mode = GameMode.HighScore;
            if (GUI.Button(new Rect(Screen.width / 2 + 80, 114, 150, 32), mode == GameMode.Simulation ? "[Simulation]" : "Simulation")) mode = GameMode.Simulation;

            GUI.Label(new Rect(Screen.width / 2 - 230, 162, 460, 26), "Select World Map:");
            for (int i = 0; i < presets.Count; i++)
            {
                var p = presets[i];
                int hs = PlayerPrefs.GetInt("hs_" + p.id + "_" + (int)mode, 0);
                if (GUI.Button(new Rect(Screen.width / 2 - 230, 192 + i * 54, 460, 44),
                    p.world + "  —  " + p.title + "    (Best: " + hs + ")"))
                    StartPreset(p);
            }
            return;
        }

        GUI.Box(new Rect(0, 0, Screen.width, 68), "");
        GUI.Label(new Rect(12, 8, 650, 24),
            currentPreset.title + "   |   Score: " + score + "   |   Crashes: " + crashes +
            "   |   Time: " + (int)elapsed + "s   |   Click/drag lights to switch, Right-drag pan, Wheel zoom");
        if (GUI.Button(new Rect(12, 34, 90, 28), "Maps")) { inMenu = true; }
        if (GUI.Button(new Rect(110, 34, 110, 28), "All Red (X)")) foreach (var e in edges) if (e.hasSignal && e.sig == SignalState.Green) ToggleSignal(e);
        if (GUI.Button(new Rect(228, 34, 120, 28), "Flip All (Space)")) foreach (var e in edges) ToggleSignal(e);
        if (GUI.Button(new Rect(356, 34, 110, 28), "Auto (A): " + (autoPhases ? "ON" : "OFF"))) { autoPhases = !autoPhases; if (autoPhases) { autoPhaseStep = 0; autoPhaseTimer = 5.5f; ApplyAutoAxis(true); } }
        if (GUI.Button(new Rect(474, 34, 100, 28), nightMode ? "Day (N)" : "Night (N)")) nightMode = !nightMode;
        if (GUI.Button(new Rect(582, 34, 100, 28), paused ? "Resume (P)" : "Pause (P)")) paused = !paused;
        if (GUI.Button(new Rect(690, 34, 100, 28), "Restart (R)")) StartPreset(currentPreset);

        if (ended)
        {
            GUI.Box(new Rect(Screen.width / 2 - 210, Screen.height / 2 - 90, 420, 180), won ? "LEVEL PASSED!" : "GAME OVER");
            GUI.Label(new Rect(Screen.width / 2 - 190, Screen.height / 2 - 50, 380, 60), endMessage + "\nFinal Score: " + score);
            if (GUI.Button(new Rect(Screen.width / 2 - 140, Screen.height / 2 + 30, 130, 34), "Play Again")) StartPreset(currentPreset);
            if (GUI.Button(new Rect(Screen.width / 2 + 10, Screen.height / 2 + 30, 130, 34), "Select Map")) inMenu = true;
        }
    }
}
