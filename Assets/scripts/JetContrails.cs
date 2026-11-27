using UnityEngine;

/// <summary>
/// Two glowing light-blue lines streaming from the wing tips while a boost is active.
/// Added to the jet automatically by the TrackSpawner. Values come from EffectSettings.
/// </summary>
public class JetContrails : MonoBehaviour
{
    EffectSettings fx;
    JetController jet;
    GameManager game;
    TrailRenderer left, right;
    Material mat;
    float lastProgress;

    // in the jet's own space: x = half wingspan, y = height, z = distance behind the centre (negative = behind)
    Vector3 tipOffset = new Vector3(1.6f, 0f, -0.6f);

    public void Init(EffectSettings settings, JetController j, GameManager gm)
    {
        fx = settings;
        jet = j;
        game = gm;

        if (left == null)
        {
            mat = SynthwaveWorld.Unlit(fx.contrailColor, "Contrail", true);
            left = MakeTrail("Contrail Left");
            right = MakeTrail("Contrail Right");
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", fx.contrailColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", fx.contrailColor);
        Configure(left);
        Configure(right);
        MeasureWings();
    }

    // The emitters are NOT children of the jet: the jet gets rescaled to fit the road, and we want
    // the lines to stay in world space behind it.
    TrailRenderer MakeTrail(string objName)
    {
        var go = new GameObject(objName);
        var t = go.AddComponent<TrailRenderer>();
        t.emitting = false;
        t.alignment = LineAlignment.View;
        t.numCapVertices = 3;
        t.minVertexDistance = 0.2f;
        t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        t.receiveShadows = false;
        t.sharedMaterial = mat;
        return t;
    }

    void Configure(TrailRenderer t)
    {
        t.time = fx.contrailTime;
        t.widthMultiplier = fx.contrailWidth;
        // curve time 0 = newest point (at the wing tip), 1 = oldest. It tapers to nothing, which is the fade-out.
        t.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.4f, 0.55f), new Keyframe(1f, 0f));
    }

    void MeasureWings()
    {
        if (!fx.contrailAutoFit)
        {
            tipOffset = new Vector3(fx.contrailHalfSpan, 0f, -fx.contrailBack);
            return;
        }

        // measure the model only while it is not turned, so the world box lines up with the jet's own axes
        Transform jt = jet.transform;
        if (Quaternion.Angle(jt.rotation, Quaternion.identity) > 2f) return;

        bool any = false;
        Bounds b = new Bounds();
        foreach (Renderer r in jt.GetComponentsInChildren<Renderer>())
        {
            if (r is TrailRenderer || r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        if (!any) return;

        Vector3 c = b.center - jt.position;
        tipOffset = new Vector3(b.extents.x * 0.95f, c.y, c.z - b.extents.z * 0.3f);
    }

    void LateUpdate()
    {
        if (jet == null || left == null) return;

        // restart: the jet jumped back to the start, drop the old lines so nothing streaks across the map
        if (jet.progress < lastProgress - 5f) { left.Clear(); right.Clear(); }
        lastProgress = jet.progress;

        Transform jt = jet.transform;
        left.transform.position = jt.position + jt.rotation * new Vector3(-tipOffset.x, tipOffset.y, tipOffset.z);
        right.transform.position = jt.position + jt.rotation * new Vector3(tipOffset.x, tipOffset.y, tipOffset.z);

        bool on = fx.showContrails && game != null && game.BoostAmount > 0.05f;
        left.emitting = on;
        right.emitting = on;
    }

    void OnDestroy()
    {
        if (left != null) Destroy(left.gameObject);
        if (right != null) Destroy(right.gameObject);
    }
}
