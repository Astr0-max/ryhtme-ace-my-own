// File: Assets/scripts/SynthwaveSun.cs
using UnityEngine;

[DefaultExecutionOrder(500)]   // after the ChaseCamera has moved this frame
public class SynthwaveSun : MonoBehaviour
{
    public float distance = 900f;
    [Tooltip("1 = the sun always stays dead ahead of the camera. Lower = it slides across the sky in corners.")]
    [Range(0f, 1f)] public float yawFollow = 0.8f;
    [Tooltip("Moves the flat bottom of the sun up (+) or down (-) relative to the camera's eye level.")]
    public float horizonOffset = 0f;

    Transform cam;

    void LateUpdate()
    {
        if (cam == null)
        {
            // Find the camera (or the ChaseCamera if it exists)
            ChaseCamera chase = FindAnyObjectByType<ChaseCamera>();
            if (chase != null) cam = chase.transform;
            else if (Camera.main != null) cam = Camera.main.transform;
            if (cam == null) return;

            // make sure the camera can see this far away object
            Camera c = cam.GetComponent<Camera>();
            if (c != null && c.farClipPlane < distance * 1.7f)
                c.farClipPlane = distance * 1.7f;
        }

        float yaw = Mathf.DeltaAngle(0f, cam.eulerAngles.y);
        Quaternion rot = Quaternion.Euler(0f, yaw * yawFollow, 0f);

        Vector3 pos = cam.position + rot * Vector3.forward * distance;
        pos.y = cam.position.y + horizonOffset;
        transform.SetPositionAndRotation(pos, rot);
    }
}