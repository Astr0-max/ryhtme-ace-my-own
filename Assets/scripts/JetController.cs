using UnityEngine;

/// <summary>
/// The jet does not use physics. Its distance along the track is driven by the music clock (GameManager),
/// and the player only moves it left/right/up/down inside the road area.
/// </summary>
public class JetController : MonoBehaviour
{
    [Header("Visual")]
    [Tooltip("Child object holding your jet model (nose pointing +Z). Used to hide the jet on crash.")]
    public GameObject model;
    public float maxRoll = 40f;
    public float maxPitch = 15f;
    public float maxYaw = 10f;
    public float rotationSharpness = 10f;

    [Header("Feel")]
    public float acceleration = 150f;
    public bool invertY = false;

    [Header("Model fitting")]
    [Tooltip("Automatically rescales the jet so it is neither a speck nor a building.")]
    public bool autoFitModel = true;
    public float targetModelLength = 4.5f;   // longest dimension of the jet in world units

    // read by the camera and the GameManager
    public TrackPath path { get; private set; }
    public float progress { get; private set; }
    public Vector2 offset { get; private set; }

    LevelSettings L;
    Vector2 velocity;
    Vector2 off;

    public void Init(TrackPath p, LevelSettings settings)
    {
        path = p;
        L = settings;
        progress = 0f;
        off = Vector2.zero;
        offset = off;
        velocity = Vector2.zero;
        FitModel();
        Apply(0f, true);
    }

    // imported fbx models come in all sizes - measure the mesh and scale it to fit the road
    void FitModel()
    {
        if (!autoFitModel) return;

        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);

        float size = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (size < 0.01f) return;

        float k = targetModelLength / size;
        if (k > 0.5f && k < 2f) return;   // close enough, leave the artist's scale alone

        transform.localScale *= k;
        Debug.Log($"[JetController] Jet was {size:0.##} units long, rescaled by {k:0.##} to {targetModelLength}.");
    }

    public void Tick(float newProgress, float dt, bool allowInput)
    {
        progress = newProgress;

        Vector2 input = allowInput ? GameInput.Move() : Vector2.zero;
        if (invertY) input.y = -input.y;

        Vector2 target = new Vector2(input.x * L.jetSpeedX, input.y * L.jetSpeedY);
        velocity = Vector2.MoveTowards(velocity, target, acceleration * dt);
        off += velocity * dt;

        if (off.x > L.roadHalfWidth) { off.x = L.roadHalfWidth; velocity.x = 0f; }
        if (off.x < -L.roadHalfWidth) { off.x = -L.roadHalfWidth; velocity.x = 0f; }
        if (off.y > L.roadHalfHeight) { off.y = L.roadHalfHeight; velocity.y = 0f; }
        if (off.y < -L.roadHalfHeight) { off.y = -L.roadHalfHeight; velocity.y = 0f; }
        offset = off;

        Apply(dt, false);
    }

    void Apply(float dt, bool snap)
    {
        path.Evaluate(progress, out Vector3 p, out Vector3 f, out Vector3 r);
        transform.position = p + r * off.x + Vector3.up * off.y;

        float nx = L.jetSpeedX > 0f ? velocity.x / L.jetSpeedX : 0f;
        float ny = L.jetSpeedY > 0f ? velocity.y / L.jetSpeedY : 0f;
        Quaternion target = Quaternion.LookRotation(f, Vector3.up) *
                            Quaternion.Euler(-ny * maxPitch, nx * maxYaw, -nx * maxRoll);
        transform.rotation = snap ? target
            : Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-rotationSharpness * dt));
    }

    public void SetVisible(bool visible)
    {
        if (model != null) { model.SetActive(visible); return; }
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = visible;
    }
}
