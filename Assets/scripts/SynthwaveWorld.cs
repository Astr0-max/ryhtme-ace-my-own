using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Builds the whole look of the game out of thin air - no textures, models or materials needed:
/// retrowave sun, neon sky, mountain ridges, palm trees, glowing grid floor and bloom.
/// Everything is generated in code so the project runs straight from a fresh scene.
/// </summary>
public static class SynthwaveWorld
{
    // ---- night palette (values above 1 are HDR, so they bloom) ----
    public static readonly Color Cyan = new Color(0.20f, 2.10f, 2.60f);
    public static readonly Color Pink = new Color(2.70f, 0.30f, 1.60f);

    // retrowave sun: hot pink at the horizon -> orange -> yellow at the top
    public static readonly Color SunPink = new Color(3.00f, 0.25f, 0.75f);
    public static readonly Color SunOrange = new Color(3.00f, 1.05f, 0.25f);
    public static readonly Color SunYellow = new Color(3.00f, 2.45f, 0.30f);

    public static float SunRadius = 150f;
    public static float SunHeight = 55f;        // height of the sun's centre above the horizon
    public static float SunDistance = 900f;

    public const string FadeShaderName = "Synthwave/FadeWall";
    static bool warnedNoFadeShader;

    // ------------------------------------------------------------------ material factories
    /// <summary>Unlit material with the given colour. When doubleSided is on, CullMode.Off so trims/pipes are fully visible.</summary>
    public static Material Unlit(Color c, string name, bool doubleSided = true)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Unlit/Color");
        if (sh == null)
        {
            Debug.LogError("[SynthwaveWorld] No unlit shader found.");
            return new Material(Shader.Find("Hidden/InternalErrorShader"));
        }

        var m = new Material(sh) { name = name };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (doubleSided && m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);   // CullMode.Off
        return m;
    }

    public static bool HasFadeShader { get { return Shader.Find(FadeShaderName) != null; } }

    /// <summary>
    /// See-through material: fades near the line camera -> jet (see SynthwaveFadeWall.shader).
    /// Falls back to an opaque unlit material if the shader file is not in the project.
    /// </summary>
    public static Material FadeMaterial(Color c, float minAlpha, float maxAlpha, float inner, float outer, string name, int queueOffset)
    {
        Shader sh = Shader.Find(FadeShaderName);
        if (sh == null)
        {
            if (!warnedNoFadeShader)
            {
                warnedNoFadeShader = true;
                Debug.LogWarning("[SynthwaveWorld] Shader '" + FadeShaderName + "' not found. Add SynthwaveFadeWall.shader to your project, " +
                                 "otherwise tunnels and pipes stay opaque.");
            }
            return Unlit(c, name);
        }

        var m = new Material(sh) { name = name };
        m.SetColor("_BaseColor", c);
        m.SetFloat("_MinAlpha", minAlpha);
        m.SetFloat("_MaxAlpha", maxAlpha);
        m.SetFloat("_FadeInner", inner);
        m.SetFloat("_FadeOuter", outer);
        m.renderQueue = 3000 + queueOffset;   // rings (1) are drawn after the walls (0) they sit on
        return m;
    }

    public static Material TileMaterial() { return NeonTileMaterial(); }
    public static Material NoteTileMaterial() { return NeonTileMaterial(); }

    public static Material NeonTileMaterial()
    {
        var m = Unlit(new Color(1f, 1f, 1f), "Neon Tile");
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(0.4f, 0.4f, 1f));
        if (m.HasProperty("_EmissionIntensity")) m.SetFloat("_EmissionIntensity", 1f);
        return m;
    }

    /// <summary>Note long-tile pipe (the tube you fly through) - magenta, see-through.</summary>
    public static Material NoteLongTilePipeMaterial() { return FadeMaterial(new Color(2.7f, 0.3f, 1.6f), 0.10f, 0.45f, 3.5f, 9f, "Note Pipe", 0); }
    public static Material NoteTunnelMaterial() { return NoteLongTilePipeMaterial(); }

    /// <summary>Thin rings along the note pipe.</summary>
    public static Material NoteTunnelRingMaterial() { return FadeMaterial(Cyan, 0.15f, 0.90f, 3.0f, 8.0f, "Note Pipe Ring", 1); }

    /// <summary>Tunnel walls (kill you) - dark purple.</summary>
    public static Material TunnelWallMaterial() { return FadeMaterial(new Color(0.18f, 0.03f, 0.35f), 0.18f, 1f, 2.2f, 6.5f, "Tunnel Wall", 0); }

    /// <summary>Tunnel rings (structural).</summary>
    public static Material TunnelRingMaterial() { return FadeMaterial(Cyan, 0.25f, 1f, 2.2f, 6.5f, "Tunnel Ring", 1); }

    /// <summary>Missed tiles - red to contrast with the white notes.</summary>
    public static Material MissMaterial() { return Unlit(new Color(1.6f, 0.08f, 0.12f), "Neon Miss"); }

    /// <summary>Missed long tile pipe - same see-through behaviour, but red.</summary>
    public static Material MissPipeMaterial() { return FadeMaterial(new Color(1.6f, 0.08f, 0.12f), 0.05f, 0.25f, 3.5f, 9f, "Miss Pipe", 0); }

    public static readonly Color NotePipeStartColor = new Color(1f, 1f, 1f);
    public static readonly Color NotePipeEndColor = new Color(2.7f, 0.3f, 1.6f);

    /// <summary>Glowing grid floor.</summary>
    public static Material FloorMaterial()
    {
        var m = Unlit(Color.white, "Neon Grid", false);
        Texture2D tex = GridTexture();
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.85f, 0.85f, 0.85f));
        return m;
    }

    static Texture2D GridTexture()
    {
        const int S = 128;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, true, false);
        var px = new Color32[S * S];
        Color32 bg = new Color(0.030f, 0.010f, 0.060f, 1f);
        Color32 line = new Color(0.150f, 0.850f, 1.000f, 1f);
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
                px[y * S + x] = (x < 3 || y < 3) ? line : bg;
        tex.SetPixels32(px);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Trilinear;
        tex.anisoLevel = 4;
        tex.Apply(true);
        return tex;
    }

    // ------------------------------------------------------------------ sky + post
    public static void ApplySky()
    {
        Shader sh = Shader.Find("Skybox/Procedural");
        if (sh == null) return;

        var m = new Material(sh) { name = "Synthwave Sky" };
        // night sky: dark purple-blue above, almost black at the ground, glow on the horizon
        if (m.HasProperty("_SkyTint")) m.SetColor("_SkyTint", new Color(0.42f, 0.14f, 0.58f));
        if (m.HasProperty("_GroundColor")) m.SetColor("_GroundColor", new Color(0.04f, 0.01f, 0.06f));
        if (m.HasProperty("_AtmosphereThickness")) m.SetFloat("_AtmosphereThickness", 0.80f);
        if (m.HasProperty("_Exposure")) m.SetFloat("_Exposure", 0.25f);   // low exposure so night looks dark and bloom glows on the neon

        if (m.HasProperty("_SunDisk")) m.SetFloat("_SunDisk", 0f);        // off: we draw our own retrowave sun

        RenderSettings.skybox = m;
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 1f;
    }

    public static void ApplyPostFx(Transform parent)
    {
        var go = new GameObject("Synthwave Post FX");
        go.transform.SetParent(parent, false);

        var volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 10f;

        var profile = ScriptableObject.CreateInstance<VolumeProfile>();

        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(0.85f);
        bloom.intensity.Override(1.1f);
        bloom.scatter.Override(0.75f);

        var color = profile.Add<ColorAdjustments>(true);
        color.contrast.Override(14f);
        color.saturation.Override(22f);

        var vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.32f);
        vignette.smoothness.Override(0.55f);

        volume.sharedProfile = profile;
    }

    // ------------------------------------------------------------------ sun
    static Color SunColor(float u)   // u: 0 = horizon, 1 = top of the sun
    {
        if (u < 0.35f) return Color.Lerp(SunPink, SunOrange, Mathf.InverseLerp(0f, 0.35f, u));
        return Color.Lerp(SunOrange, SunYellow, Mathf.InverseLerp(0.35f, 0.80f, u));
    }

    /// <summary>
    /// Builds the striped retrowave sun. Only the part above the horizon exists, its flat bottom is the horizon line.
    /// The SynthwaveSun component keeps it far in front of the camera.
    /// </summary>
    public static Transform BuildSun(Transform parent)
    {
        float radius = SunRadius;
        float center = SunHeight;
        float top = center + radius;

        var root = new GameObject("Synthwave Sun").transform;
        root.SetParent(parent, false);

        const int bands = 14;
        for (int i = 0; i < bands; i++)
        {
            float t0 = i / (float)bands;                 // 0 = bottom of the disc, 1 = top
            float t1 = (i + 1) / (float)bands;
            float fill = Mathf.Lerp(0.30f, 0.92f, t0);   // lower slats are thinner = the classic retrowave stripes

            float y0 = center + Mathf.Lerp(-radius, radius, t0);
            float yFull = center + Mathf.Lerp(-radius, radius, t1);
            float y1 = y0 + (yFull - y0) * fill;

            if (y1 <= 0f) continue;                      // below the horizon
            y0 = Mathf.Max(y0, 0f);

            float ym = (y0 + y1) * 0.5f;
            float dy = ym - center;
            float halfW = Mathf.Sqrt(Mathf.Max(1f, radius * radius - dy * dy));

            var band = new GameObject("Band " + i);
            band.transform.SetParent(root, false);
            band.transform.localPosition = new Vector3(0f, ym, 0f);
            band.AddComponent<MeshFilter>().sharedMesh = Quad(halfW * 2f, y1 - y0);

            var mr = band.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Unlit(SunColor(Mathf.Clamp01(ym / top)), "Sun Band");
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        var follower = root.gameObject.AddComponent<SynthwaveSun>();
        follower.distance = SunDistance;
        return root;
    }

    // ------------------------------------------------------------------ mountains
    public static void BuildMountains(Transform parent, TrackPath path, float innerEdge, float baseY, int seed)
    {
        BuildRidge(parent, path, innerEdge, baseY, 60f, new Color(0.34f, 0.06f, 0.62f), "Mountains", seed);
        BuildRidge(parent, path, innerEdge * 2.1f, baseY, 105f, new Color(0.16f, 0.03f, 0.33f), "Distant Mountains", seed + 11);
    }

    static void BuildRidge(Transform parent, TrackPath path, float offset, float baseY, float maxHeight, Color color, string name, int seed)
    {
        const float step = 14f;
        int n = Mathf.CeilToInt(path.Length / step) + 1;

        var verts = new List<Vector3>(n * 4);
        var tris = new List<int>(n * 12);

        for (int side = -1; side <= 1; side += 2)
        {
            int start = verts.Count;
            for (int i = 0; i < n; i++)
            {
                float d = Mathf.Min(i * step, path.Length);
                Vector3 p = path.Point(d, offset * side, baseY);
                float h = RidgeHeight(d, seed + (side > 0 ? 37 : 0), maxHeight);
                verts.Add(p);
                verts.Add(p + Vector3.up * h);
            }
            for (int i = 0; i < n - 1; i++)
            {
                int b0 = start + i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                tris.Add(b0); tris.Add(t0); tris.Add(t1);
                tris.Add(b0); tris.Add(t1); tris.Add(b1);
            }
        }

        var mesh = new Mesh { name = name };
        mesh.indexFormat = IndexFormat.UInt32;
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;

        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = Unlit(color, name);
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    static float RidgeHeight(float d, int seed, float maxHeight)
    {
        float a = Mathf.PerlinNoise(d * 0.0040f + seed * 0.37f, 0.5f);
        float b = Mathf.PerlinNoise(d * 0.0160f, seed * 0.91f);
        float peak = Mathf.Clamp01(a * 0.75f + b * 0.35f);
        return 22f + peak * maxHeight;
    }

    // ------------------------------------------------------------------ palms
    /// <summary>Templates the TrackSpawner scatters along the road (inactive, used with Instantiate).</summary>
    public static GameObject[] BuildPalmVariants(Transform parent)
    {
        var list = new List<GameObject>();
        for (int v = 0; v < 3; v++)
        {
            GameObject palm = CreatePalm(9f + v * 4.5f, 1000 + v * 77);
            palm.name = "Palm " + v;
            palm.transform.SetParent(parent, false);
            palm.SetActive(false);
            list.Add(palm);
        }
        return list.ToArray();
    }

    static GameObject CreatePalm(float height, int seed)
    {
        var rng = new System.Random(seed);
        var root = new GameObject("Palm");
        float trunkH = height * 0.8f;

        // ---- trunk: a slightly leaning 6 sided prism ----
        const int sides = 6, rings = 4;
        var trunkV = new List<Vector3>();
        var trunkT = new List<int>();

        for (int r = 0; r <= rings; r++)
        {
            float t = r / (float)rings;
            float y = trunkH * t;
            float radius = Mathf.Lerp(0.42f, 0.16f, t);
            float lean = Mathf.Sin(t * 1.1f) * height * 0.06f;
            for (int s = 0; s < sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f;
                trunkV.Add(new Vector3(Mathf.Cos(a) * radius + lean, y, Mathf.Sin(a) * radius));
            }
        }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int i0 = r * sides + s;
                int i1 = r * sides + (s + 1) % sides;
                int j0 = (r + 1) * sides + s;
                int j1 = (r + 1) * sides + (s + 1) % sides;
                trunkT.Add(i0); trunkT.Add(j0); trunkT.Add(j1);
                trunkT.Add(i0); trunkT.Add(j1); trunkT.Add(i1);
            }
        AddMeshPart(root, trunkV, trunkT, Unlit(new Color(0.38f, 0.09f, 0.55f), "Palm Trunk"));

        // ---- fronds: curved leaves radiating from the crown ----
        const int leaves = 7, seg = 4;
        var frV = new List<Vector3>();
        var frT = new List<int>();

        for (int l = 0; l < leaves; l++)
        {
            float ang = l / (float)leaves * Mathf.PI * 2f + (float)rng.NextDouble() * 0.35f;
            Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
            Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
            float len = height * (0.36f + (float)rng.NextDouble() * 0.20f);

            int start = frV.Count;
            for (int i = 0; i <= seg; i++)
            {
                float t = i / (float)seg;
                float droop = Mathf.Sin(t * Mathf.PI) * height * 0.16f - t * t * height * 0.24f;
                Vector3 c = dir * (len * t) + Vector3.up * (trunkH + droop);
                float w = Mathf.Lerp(0.55f, 0.02f, t);
                frV.Add(c - side * w);
                frV.Add(c + side * w);
            }
            for (int i = 0; i < seg; i++)
            {
                int a0 = start + i * 2, b0 = a0 + 1, a1 = a0 + 2, b1 = a0 + 3;
                frT.Add(a0); frT.Add(b0); frT.Add(b1);
                frT.Add(a0); frT.Add(b1); frT.Add(a1);
            }
        }
        AddMeshPart(root, frV, frT, Unlit(new Color(2.40f, 0.35f, 1.70f), "Palm Fronds"));

        return root;
    }

    // ------------------------------------------------------------------ helpers
    static void AddMeshPart(GameObject parent, List<Vector3> verts, List<int> tris, Material mat)
    {
        var mesh = new Mesh();
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var go = new GameObject("Part");
        go.transform.SetParent(parent.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;

        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    static Mesh Quad(float w, float h)
    {
        var m = new Mesh();
        m.vertices = new[]
        {
            new Vector3(-w * 0.5f, -h * 0.5f, 0f),
            new Vector3( w * 0.5f, -h * 0.5f, 0f),
            new Vector3( w * 0.5f,  h * 0.5f, 0f),
            new Vector3(-w * 0.5f,  h * 0.5f, 0f)
        };
        m.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        m.RecalculateNormals();
        return m;
    }
}