using UnityEngine;

/// <summary>Third-person camera behind the jet. It follows the path exactly, and the FOV widens during a boost.</summary>
[RequireComponent(typeof(Camera))]
public class ChaseCamera : MonoBehaviour
{
    public JetController jet;
    public GameManager game;

    [Header("Position")]
    public float distanceBehind = 11f;
    public float height = 3.2f;
    [Range(0f, 1f)] public float followX = 0.7f;   // how much the camera copies the jet's left/right
    [Range(0f, 1f)] public float followY = 0.8f;   // ... and up/down
    public float lookAhead = 30f;
    public float offsetSharpness = 8f;
    public float rotationSharpness = 10f;

    [Header("Field of view")]
    public float baseFov = 70f;
    public float boostFovAdd = 25f;
    public float boostPullback = 3f;               // camera drifts back a little during a boost
    public float fovSharpness = 6f;

    Camera cam;
    Vector2 camLocal;
    bool snap = true;

    void Awake()
    {
        cam = GetComponent<Camera>();
        cam.fieldOfView = baseFov;
    }

    public void Snap() { snap = true; }

    void LateUpdate()
    {
        if (jet == null || jet.path == null) return;
        float dt = Time.deltaTime;
        float boost = game != null ? game.BoostAmount : 0f;

        Vector2 targetLocal = new Vector2(jet.offset.x * followX, jet.offset.y * followY + height);
        camLocal = snap ? targetLocal : Vector2.Lerp(camLocal, targetLocal, 1f - Mathf.Exp(-offsetSharpness * dt));

        float back = distanceBehind + boost * boostPullback;
        transform.position = jet.path.Point(jet.progress - back, camLocal.x, camLocal.y);

        Vector3 lookPoint = jet.path.Point(jet.progress + lookAhead, jet.offset.x * 0.5f, jet.offset.y * 0.5f);
        Quaternion want = Quaternion.LookRotation(lookPoint - transform.position, Vector3.up);
        transform.rotation = snap ? want : Quaternion.Slerp(transform.rotation, want, 1f - Mathf.Exp(-rotationSharpness * dt));

        float targetFov = baseFov + boost * boostFovAdd;
        cam.fieldOfView = snap ? targetFov : Mathf.Lerp(cam.fieldOfView, targetFov, 1f - Mathf.Exp(-fovSharpness * dt));

        snap = false;
    }
}