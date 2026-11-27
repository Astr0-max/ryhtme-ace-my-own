using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Creates the visuals of the level just ahead of the jet and removes them behind it:
/// neon floor, tiles, long tiles (a see-through pipe you fly through), tunnels (see-through walls + rings),
/// roadside palms, the retrowave sun, and the little impact frame when you hit a tile.
/// </summary>
[RequireComponent(typeof(EffectSettings))]
[DefaultExecutionOrder(200)]   // LateUpdate runs after the camera has moved
public class TrackSpawner : MonoBehaviour
{
    [Header("Materials (leave empty for the built-in neon defaults)")]
    public Material tileMaterial;              // note tiles -> white by default
    public Material missMaterial;              // missed tiles -> red
    [Tooltip("Pipe of a long tile. To get the see-through effect it must use the Synthwave/FadeWall shader (the default does).")]
    public Material NoteLongTilePipeMaterial;
    [Tooltip("Thin rings along the long-tile pipe (Synthwave/FadeWall shader).")]
    public Material NoteTunnelRingMaterial;
    [Tooltip("Kill-tunnel walls (Synthwave/FadeWall shader).")]
    public Material tunnelWallMaterial;
    [Tooltip("Kill-tunnel rings (Synthwave/FadeWall shader).")]
    public Material tunnelRingMaterial;
    public Material floorMaterial;

    public EffectSettings effect;

    [Header("Optional")]
    [Tooltip("Your own tile prefab. It gets scaled to the tile size. Leave empty to use a glowing slab.")]
    public GameObject tilePrefab;

    [Header("Streaming")]
    public float spawnAhead = 600f;
    public float despawnBehind = 80f;

    [Header("Tile / tunnel look")]
    public float tileThickness = 0.4f;
    public float tunnelRingSpacing = 8f;
    public float tunnelRingWidth = 0.8f;
    public float uvTile = 8f;

    [Header("Floor")]
    public float floorDepth = 4f;             // how far below the flight area
    public float floorHalfWidth = 60f;
    public float floorStep = 4f;
    public float floorUvTile = 10f;

    [Header("Roadside decoration (palm trees... leave empty for the generated palms)")]
    public GameObject[] decorPrefabs;
    public float decorSpacing = 14f;
    public float decorMinOffset = 18f;
    public float decorMaxOffset = 60f;
    public float decorYOffset = 0f;

    struct DecorSlot { public float dist; public Vector3 pos; public Quaternion rot; public int prefab; public float scale; }

    LevelSettings L;
    TrackPath path;
    List<TrackObject> objs = new List<TrackObject>();
    int nextObj;
    readonly List<TrackObject> active = new List<TrackObject>();
    Transform root;
    float lastP;

    readonly List<DecorSlot> decor = new List<DecorSlot>();
    int nextDecor;
    readonly Queue<(float dist, GameObject go)> decorLive = new Queue<(float, GameObject)>();
    bool generatedDecor;

    // see-through walls: the shader needs to know where the camera and the jet are
    static readonly int CamId = Shader.PropertyToID("_SW_Cam");
    static readonly int JetId = Shader.PropertyToID("_SW_Jet");
    JetController jet;
    Transform camT;
    Material missPipeMaterial;

    // hit impact frames (pooled)
    Material fxMaterial;
    readonly List<HitFx> liveFx = new List<HitFx>();
    readonly Stack<HitFx> freeFx = new Stack<HitFx>();

    void Awake()
    {
        if (effect == null) effect = GetComponent<EffectSettings>();
        if (effect == null) effect = gameObject.AddComponent<EffectSettings>();
    }

    // ---------- init ----------
    public void Initialize(TrackPath p, List<TrackObject> objects, LevelSettings settings, int seed)
    {
        Clear();
        path = p;
        objs = objects;
        L = settings;
        nextObj = 0;
        nextDecor = 0;
        lastP = 0f;
        root = new GameObject("TrackRuntime").transform;

        if (jet == null) jet = FindAnyObjectByType<JetController>();
        if (camT == null)
        {
            ChaseCamera cc = FindAnyObjectByType<ChaseCamera>();
            if (cc != null) camT = cc.transform;
            else if (Camera.main != null) camT = Camera.main.transform;
        }

        EnsureMaterials();
        SynthwaveWorld.ApplySky();
        SynthwaveWorld.ApplyPostFx(root);
        SynthwaveWorld.BuildSun(root);
        BuildFloor();

        if (generatedDecor || decorPrefabs == null || decorPrefabs.Length == 0)
        {
            decorPrefabs = SynthwaveWorld.BuildPalmVariants(root);
            generatedDecor = true;
        }
        BuildDecorSlots(seed);

        // attach the juice behaviours (they are also wired by GameManager, but attaching here
        // makes a restart without GameManager re-setup work correctly)
        if (jet != null)
        {
            var c = jet.GetComponent<JetContrails>();
            if (c == null) c = jet.gameObject.AddComponent<JetContrails>();
            c.Init(effect, jet, null);
        }
        if (camT != null)
        {
            var s = camT.GetComponent<CameraShake>();
            if (s == null) s = camT.gameObject.AddComponent<CameraShake>();
            s.Init(effect, null);
        }
    }

    void EnsureMaterials()
    {
        if (tileMaterial == null) tileMaterial = SynthwaveWorld.NeonTileMaterial();
        if (missMaterial == null) missMaterial = SynthwaveWorld.MissMaterial();
        if (floorMaterial == null) floorMaterial = SynthwaveWorld.FloorMaterial();

        NoteLongTilePipeMaterial = FadeOrDefault(NoteLongTilePipeMaterial, SynthwaveWorld.NoteLongTilePipeMaterial);
        NoteTunnelRingMaterial = FadeOrDefault(NoteTunnelRingMaterial, SynthwaveWorld.NoteTunnelRingMaterial);
        tunnelWallMaterial = FadeOrDefault(tunnelWallMaterial, SynthwaveWorld.TunnelWallMaterial);
        tunnelRingMaterial = FadeOrDefault(tunnelRingMaterial, SynthwaveWorld.TunnelRingMaterial);
        if (missPipeMaterial == null) missPipeMaterial = SynthwaveWorld.MissPipeMaterial();

        // push the numbers from EffectSettings into the materials
        bool f = effect.fadeWalls;
        SetFade(tunnelWallMaterial, effect.wallAlphaNearJet, effect.wallAlphaFar, effect.wallFadeInner, effect.wallFadeOuter, f);
        SetFade(tunnelRingMaterial, Mathf.Max(effect.wallAlphaNearJet, 0.25f), effect.wallAlphaFar, effect.wallFadeInner, effect.wallFadeOuter, f);
        SetFade(NoteLongTilePipeMaterial, effect.pipeAlphaNearJet, effect.pipeAlphaFar, effect.pipeFadeInner, effect.pipeFadeOuter, f);
        SetFade(NoteTunnelRingMaterial, Mathf.Max(effect.pipeAlphaNearJet, 0.15f), 0.9f, effect.pipeFadeInner, effect.pipeFadeOuter, f);
        SetFade(missPipeMaterial, 0.05f, 0.25f, effect.pipeFadeInner, effect.pipeFadeOuter, f);

        if (fxMaterial == null) fxMaterial = SynthwaveWorld.Unlit(effect.hitImpactColor, "Hit Impact", false);
        else if (fxMaterial.HasProperty("_BaseColor")) fxMaterial.SetColor("_BaseColor", effect.hitImpactColor);
    }

    // keep the material you assigned if it already uses the fade shader, otherwise use the built-in one
    static Material FadeOrDefault(Material assigned, System.Func<Material> factory)
    {
        if (!SynthwaveWorld.HasFadeShader) return assigned != null ? assigned : factory();
        if (assigned != null && assigned.shader != null && assigned.shader.name == SynthwaveWorld.FadeShaderName) return assigned;
        return factory();
    }

    static void SetFade(Material m, float minA, float maxA, float inner, float outer, bool enabled)
    {
        if (m == null || m.shader == null || m.shader.name != SynthwaveWorld.FadeShaderName) return;
        m.SetFloat("_MinAlpha", enabled ? minA : maxA);
        m.SetFloat("_MaxAlpha", maxA);
        m.SetFloat("_FadeInner", inner);
        m.SetFloat("_FadeOuter", outer);
    }

    void Clear()
    {
        if (root != null) DestroyVisual(root.gameObject);
        active.Clear();
        decor.Clear();
        decorLive.Clear();
        liveFx.Clear();
        freeFx.Clear();
    }

    // ---------- every frame ----------
    public void Tick(float p)
    {
        if (path == null) return;
        lastP = p;

        while (nextObj < objs.Count && objs[nextObj].startDist < p + spawnAhead)
            Spawn(objs[nextObj++]);

        for (int i = active.Count - 1; i >= 0; i--)
        {
            if (active[i].endDist < p - despawnBehind)
            {
                DestroyVisual(active[i].visual);
                active.RemoveAt(i);
            }
        }

        for (int i = liveFx.Count - 1; i >= 0; i--)
        {
            HitFx fx = liveFx[i];
            if (!fx.Step(Time.deltaTime, path, p, effect.hitImpactAhead))
            {
                liveFx.RemoveAt(i);
                freeFx.Push(fx);
            }
        }

        while (nextDecor < decor.Count && decor[nextDecor].dist < p + spawnAhead)
        {
            DecorSlot s = decor[nextDecor++];
            GameObject go = Instantiate(decorPrefabs[s.prefab], s.pos, s.rot, root);
            go.SetActive(true);
            go.transform.localScale = Vector3.one * s.scale;
            decorLive.Enqueue((s.dist, go));
        }
        while (decorLive.Count > 0 && decorLive.Peek().dist < p - despawnBehind)
            Destroy(decorLive.Dequeue().go);
    }

    void LateUpdate()
    {
        // tell the see-through shader where the camera and the jet are
        if (jet == null || camT == null) return;
        Shader.SetGlobalVector(CamId, (Vector4)camT.position);
        Shader.SetGlobalVector(JetId, (Vector4)jet.transform.position);
    }

    static void DestroyVisual(GameObject go)
    {
        if (go == null) return;
        foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null && mf.sharedMesh.name == "TrackMesh") Destroy(mf.sharedMesh);
        Destroy(go);
    }

    // ---------- called by GameManager ----------
    public void MarkHit(TrackObject o)
    {
        if (o.visual != null)
        {
            Transform head = o.visual.transform.Find("Head");
            if (head != null) head.gameObject.SetActive(false);
        }
        PlayHitFx(o);
    }

    public void MarkMiss(TrackObject o)
    {
        if (o.visual == null) return;
        foreach (Renderer r in o.visual.GetComponentsInChildren<Renderer>())
        {
            string n = r.gameObject.name;
            if (n == "Body" || n == "Rings") { if (missPipeMaterial != null) r.sharedMaterial = missPipeMaterial; }
            else if (missMaterial != null) r.sharedMaterial = missMaterial;
        }
    }

    void PlayHitFx(TrackObject o)
    {
        if (!effect.showHitImpact || path == null || root == null || liveFx.Count >= 10) return;
        HitFx fx = freeFx.Count > 0 ? freeFx.Pop() : new HitFx(root, fxMaterial);
        fx.Play(o.center, o.halfSize, effect.hitImpactBaseDuration, effect.hitImpactThickness);
        fx.Step(0f, path, lastP, effect.hitImpactAhead);   // place it right away, no stray frame at the origin
        liveFx.Add(fx);
    }

    // ---------- spawning ----------
    void Spawn(TrackObject o)
    {
        var go = new GameObject(o.type.ToString());
        go.transform.SetParent(root, false);
        o.visual = go;
        active.Add(o);

        switch (o.type)
        {
            case TrackObjectType.Tile:
                MakeSlab(go.transform, o);
                break;

            case TrackObjectType.LongTile:
                MakeSlab(go.transform, o);

                var body = new MeshBuilder();
                AddTube(body, o.startDist, o.endDist, o.center, o.halfSize, 2f);
                MakeMeshChild(go.transform, "Body", body.ToMesh(), NoteLongTilePipeMaterial);

                var pipeRings = new MeshBuilder();
                Vector2 pin = o.halfSize - new Vector2(0.05f, 0.05f);
                for (float d = o.startDist + 4f; d < o.endDist; d += 12f)
                    AddTube(pipeRings, d, Mathf.Min(d + 0.5f, o.endDist), o.center, pin, 0.5f);
                if (!pipeRings.Empty) MakeMeshChild(go.transform, "Rings", pipeRings.ToMesh(), NoteTunnelRingMaterial);
                break;

            case TrackObjectType.Tunnel:
                var walls = new MeshBuilder();
                AddTube(walls, o.startDist, o.endDist, o.center, o.halfSize, 2f);
                MakeMeshChild(go.transform, "Walls", walls.ToMesh(), tunnelWallMaterial);

                var rings = new MeshBuilder();
                Vector2 inner = o.halfSize - new Vector2(0.05f, 0.05f);
                for (float d = o.startDist; d < o.endDist; d += tunnelRingSpacing)
                    AddTube(rings, d, Mathf.Min(d + tunnelRingWidth, o.endDist), o.center, inner, tunnelRingWidth);
                MakeMeshChild(go.transform, "Rings", rings.ToMesh(), tunnelRingMaterial);
                break;
        }
    }

    void MakeSlab(Transform parent, TrackObject o)
    {
        GameObject s;
        if (tilePrefab != null)
        {
            s = Instantiate(tilePrefab, parent);
        }
        else
        {
            s = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(s.GetComponent<Collider>());
            s.transform.SetParent(parent, false);
            s.GetComponent<Renderer>().sharedMaterial = tileMaterial;
        }
        s.name = "Head";
        path.Evaluate(o.startDist, out Vector3 pos, out Vector3 fwd, out Vector3 right);
        s.transform.position = pos + right * o.center.x + Vector3.up * o.center.y;
        s.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
        s.transform.localScale = new Vector3(o.halfSize.x * 2f, o.halfSize.y * 2f, tileThickness);
    }

    void MakeMeshChild(Transform parent, string childName, Mesh mesh, Material mat)
    {
        var g = new GameObject(childName);
        g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = g.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    // ---------- procedural meshes ----------
    // A rectangular tube along the path between two distances. The see-through shader draws both faces.
    void AddTube(MeshBuilder mb, float d0, float d1, Vector2 c, Vector2 half, float step)
    {
        Vector2[] corners =
        {
            new Vector2(c.x - half.x, c.y - half.y),
            new Vector2(c.x + half.x, c.y - half.y),
            new Vector2(c.x + half.x, c.y + half.y),
            new Vector2(c.x - half.x, c.y + half.y)
        };
        float[] widths = { half.x * 2f, half.y * 2f, half.x * 2f, half.y * 2f };

        for (float d = d0; d < d1 - 0.001f; d += step)
        {
            float da = d, db = Mathf.Min(d + step, d1);
            Vector3 axis = path.Point((da + db) * 0.5f, c.x, c.y);
            for (int k = 0; k < 4; k++)
            {
                Vector2 p = corners[k], q = corners[(k + 1) % 4];
                mb.Quad(path.Point(da, p.x, p.y), path.Point(da, q.x, q.y),
                        path.Point(db, q.x, q.y), path.Point(db, p.x, p.y),
                        axis, widths[k] / uvTile, da / uvTile, db / uvTile);
            }
        }
    }

    void BuildFloor()
    {
        if (floorMaterial == null) return;
        float y = -(L.roadHalfHeight + floorDepth);
        var mb = new MeshBuilder();
        for (float d = -50f; d < path.Length; d += floorStep)
        {
            float d1 = d + floorStep;
            Vector3 a = path.Point(d, -floorHalfWidth, y);
            Vector3 b = path.Point(d, floorHalfWidth, y);
            Vector3 c = path.Point(d1, floorHalfWidth, y);
            Vector3 e = path.Point(d1, -floorHalfWidth, y);
            mb.Quad(a, b, c, e, a + Vector3.up, 2f * floorHalfWidth / floorUvTile, d / floorUvTile, d1 / floorUvTile);
        }
        MakeMeshChild(root, "Floor", mb.ToMesh(), floorMaterial);
    }

    void BuildDecorSlots(int seed)
    {
        if (decorPrefabs == null || decorPrefabs.Length == 0) return;
        var rng = new System.Random(seed + 7);
        float y = -(L.roadHalfHeight + floorDepth) + decorYOffset;

        for (float d = 30f; d < path.Length - 50f; d += decorSpacing)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float dd = d + (float)rng.NextDouble() * decorSpacing * 0.5f;
                float off = side * (decorMinOffset + (float)rng.NextDouble() * (decorMaxOffset - decorMinOffset));
                path.Evaluate(dd, out _, out Vector3 fwd, out _);
                decor.Add(new DecorSlot
                {
                    dist = dd,
                    pos = path.Point(dd, off, y),
                    rot = Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, rng.Next(2) * 180f, 0f),
                    prefab = rng.Next(decorPrefabs.Length),
                    scale = 0.8f + (float)rng.NextDouble() * 0.55f
                });
            }
        }
        decor.Sort((p, q) => p.dist.CompareTo(q.dist));
    }

    // ---------- helpers ----------
    // Builds a mesh from quads. Each quad is wound so it faces the "inward" point (used by the floor, which is single sided).
    class MeshBuilder
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> t = new List<int>();

        public bool Empty { get { return v.Count == 0; } }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inward, float u1, float v0, float v1)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            uv.Add(new Vector2(0f, v0)); uv.Add(new Vector2(u1, v0));
            uv.Add(new Vector2(u1, v1)); uv.Add(new Vector2(0f, v1));

            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, inward - a) >= 0f)
            { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
            else
            { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
        }

        public Mesh ToMesh()
        {
            var m = new Mesh { name = "TrackMesh" };
            m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }

    // The impact frame: two rectangles the size of the tile you just hit. They fly along with the jet,
    // grow outwards and get thinner until they vanish.
    class HitFx
    {
        readonly GameObject go;
        readonly Transform[] bars = new Transform[8];   // 4 for the inner frame, 4 for the outer one
        Vector2 center, half;
        float t, dur = 0.35f, thick = 0.5f;

        public HitFx(Transform parent, Material mat)
        {
            go = new GameObject("HitFx");
            go.transform.SetParent(parent, false);
            for (int i = 0; i < bars.Length; i++)
            {
                GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.Destroy(c.GetComponent<Collider>());
                c.transform.SetParent(go.transform, false);
                Renderer r = c.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bars[i] = c.transform;
            }
            go.SetActive(false);
        }

        public void Play(Vector2 center, Vector2 half, float duration, float thickness)
        {
            this.center = center;
            this.half = half;
            dur = Mathf.Max(0.05f, duration);
            thick = thickness;
            t = 0f;
            go.SetActive(true);
        }

        // returns false when the effect is over
        public bool Step(float dt, TrackPath path, float progress, float ahead)
        {
            t += dt;
            float k = t / dur;
            if (k >= 1f) { go.SetActive(false); return false; }

            float e = 1f - (1f - k) * (1f - k);   // ease out: fast at first, then settles
            path.Evaluate(progress + ahead, out Vector3 p, out Vector3 f, out Vector3 r);
            go.transform.SetPositionAndRotation(p + r * center.x + Vector3.up * center.y, Quaternion.LookRotation(f, Vector3.up));

            Layout(0, 1.0f + 0.35f * e, thick * (1f - k));
            Layout(4, 1.0f + 1.00f * e, thick * 0.6f * (1f - k));
            return true;
        }

        void Layout(int i0, float s, float th)
        {
            float w = half.x * s, h = half.y * s;
            const float depth = 0.25f;
            Place(bars[i0], new Vector3(0f, h, 0f), new Vector3(2f * w + th, th, depth));
            Place(bars[i0 + 1], new Vector3(0f, -h, 0f), new Vector3(2f * w + th, th, depth));
            Place(bars[i0 + 2], new Vector3(-w, 0f, 0f), new Vector3(th, 2f * h, depth));
            Place(bars[i0 + 3], new Vector3(w, 0f, 0f), new Vector3(th, 2f * h, depth));
        }

        static void Place(Transform tr, Vector3 pos, Vector3 scale)
        {
            tr.localPosition = pos;
            tr.localScale = scale;
        }
    }
}