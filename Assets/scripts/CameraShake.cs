using UnityEngine;

/// <summary>
/// Small screen shake on the camera. Added to the camera automatically by the TrackSpawner.
/// Kicks come from the start of a boost and from leaving a tunnel. Values come from EffectSettings.
/// </summary>
[DefaultExecutionOrder(600)]   // runs after the ChaseCamera has placed the camera this frame
public class CameraShake : MonoBehaviour
{
    EffectSettings fx;
    GameManager game;
    bool listening;
    float trauma;       // 0..1, the shake strength is trauma squared
    float seed;
    Quaternion applied = Quaternion.identity;
    bool hasApplied;

    void Awake() { seed = Random.value * 100f; }

    public void Init(EffectSettings settings, GameManager gm)
    {
        fx = settings;
        if (gm != game)
        {
            Unlisten();
            game = gm;
            if (game != null)
            {
                game.onBoostStart.AddListener(OnBoost);
                listening = true;
            }
        }
    }

    void OnBoost()
    {
        if (fx != null && fx.shakeOnBoost) Kick(fx.boostShake);
    }

    public void Kick(float amount)
    {
        trauma = Mathf.Clamp01(trauma + amount);
    }

    void Unlisten()
    {
        if (listening && game != null) game.onBoostStart.RemoveListener(OnBoost);
        listening = false;
    }

    void OnDestroy() { Unlisten(); }

    // Update always runs before any LateUpdate: take last frame's tilt off, so the ChaseCamera
    // (which blends from the camera's current rotation) never sees the shake.
    void Update()
    {
        if (!hasApplied) return;
        transform.rotation = transform.rotation * Quaternion.Inverse(applied);
        hasApplied = false;
    }

    void LateUpdate()
    {
        if (fx == null || trauma <= 0f) return;

        trauma = Mathf.Max(0f, trauma - fx.shakeDecay * Time.deltaTime);
        float s = trauma * trauma;
        float t = Time.time * 28f;
        float nx = Mathf.PerlinNoise(seed, t) * 2f - 1f;
        float ny = Mathf.PerlinNoise(seed + 10f, t) * 2f - 1f;
        float nr = Mathf.PerlinNoise(seed + 20f, t) * 2f - 1f;

        // the position is rebuilt from scratch by the ChaseCamera every frame, so no need to undo it
        transform.position += transform.right * (nx * fx.shakeMaxOffset * s) + transform.up * (ny * fx.shakeMaxOffset * s);

        applied = Quaternion.Euler(ny * fx.shakeMaxAngle * s * 0.6f, nx * fx.shakeMaxAngle * s * 0.6f, nr * fx.shakeMaxAngle * s);
        transform.rotation = transform.rotation * applied;
        hasApplied = true;
    }
}
