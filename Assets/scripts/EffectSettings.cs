using UnityEngine;

/// <summary>
/// Tunable values for the visual effects. Lives on the same object as the TrackSpawner
/// (it is added automatically if missing).
/// </summary>
public class EffectSettings : MonoBehaviour
{
    [Header("See-through walls")]
    [Tooltip("Master switch. Off = walls and pipes keep their far-away opacity everywhere.")]
    public bool fadeWalls = true;

    [Header("Kill tunnel walls (touching them = crash)")]
    [Tooltip("Opacity of the wall right next to the jet / between the camera and the jet.")]
    [Range(0f, 1f)] public float wallAlphaNearJet = 0.18f;
    [Tooltip("Opacity of the wall when it is far from the jet.")]
    [Range(0f, 1f)] public float wallAlphaFar = 1f;
    [Tooltip("Closer than this to the camera->jet line, the wall is fully faded (world units).")]
    public float wallFadeInner = 2.2f;
    [Tooltip("Further than this from the camera->jet line, the wall is back to normal (world units).")]
    public float wallFadeOuter = 6.5f;

    [Header("Note pipes (long tiles you fly through)")]
    [Range(0f, 1f)] public float pipeAlphaNearJet = 0.10f;
    [Range(0f, 1f)] public float pipeAlphaFar = 0.45f;
    public float pipeFadeInner = 3.5f;
    public float pipeFadeOuter = 9f;

    [Header("Hit impact frame")]
    public bool showHitImpact = true;
    [Tooltip("HDR colour (values above 1 glow with bloom).")]
    [ColorUsage(true, true)] public Color hitImpactColor = new Color(1.6f, 2.4f, 3.0f, 1f);
    [Tooltip("How long the frame lasts, in seconds.")]
    public float hitImpactBaseDuration = 0.35f;
    [Tooltip("Thickness of the frame bars at the start (they thin out as it fades).")]
    public float hitImpactThickness = 0.5f;
    [Tooltip("How far ahead of the jet the frame travels, so the camera can see it.")]
    public float hitImpactAhead = 5f;

    [Header("Boost contrails")]
    [Tooltip("Wing-tip contrails while boost is active.")]
    public bool showContrails = true;
    [ColorUsage(false, true)] public Color contrailColor = new Color(0.22f, 0.78f, 1f, 1f);
    [Range(0.1f, 6f)] public float contrailTime = 1.4f;
    [Range(0f, 4f)] public float contrailWidth = 1.2f;
    public bool contrailAutoFit = true;
    [Tooltip("Half the wingspan the contrails stream from, in world units.")]
    public float contrailHalfSpan = 1.6f;
    [Tooltip("How far behind the jet the emitters sit, in world units.")]
    public float contrailBack = 0.6f;

    [Header("Camera shake")]
    [Tooltip("Small shake when a boost starts.")]
    public bool shakeOnBoost = true;
    [Range(0f, 0.4f)] public float boostShake = 0.18f;
    [Tooltip("How fast the shake dies down (per second).")]
    public float shakeDecay = 4f;
    [Tooltip("Max offset the shake can add to the camera position (world units).")]
    public float shakeMaxOffset = 0.9f;
    [Tooltip("Max degrees the shake can add to the camera rotation.")]
    public float shakeMaxAngle = 3f;
}