using UnityEngine;

/// <summary>
/// Squash and stretch for the ball's Visual child. On every bounce the ball flattens along the hit
/// normal, bulges sideways, then springs back with one small rebound. Only the visual deforms, the
/// collider is untouched. Runs on scaled time, so during hit-stop the squashed pose holds and the
/// ball trembles instead, like a fighter in hitlag.
/// </summary>
public class BallSquash : MonoBehaviour
{
    [Tooltip("How much the ball flattens along the hit normal (0.22 = 22% shorter).")]
    [Range(0f, 0.6f)]
    [SerializeField] private float squash = 0.22f;

    [Tooltip("Sideways bulge per unit of squash, so the ball keeps its volume.")]
    [Range(0f, 1.5f)]
    [SerializeField] private float bulge = 0.6f;

    [Tooltip("Spring speed in Hz. Higher snaps back faster.")]
    [SerializeField] private float frequency = 7f;

    [Range(0.05f, 1f)]
    [SerializeField] private float damping = 0.42f;

    [SerializeField] private float settleTime = 0.45f;

    [Tooltip("Tremble while hit-stop holds the frame, in world units.")]
    [SerializeField] private float freezeTremble = 0.025f;

    private Vector3 baseScale;
    private Vector3 basePosition;
    private float time = -1f;

    private void Awake()
    {
        baseScale = transform.localScale;
        basePosition = transform.localPosition;
    }

    private void OnEnable()
    {
        GameEvents.BallHitPaddle += OnImpact;
        GameEvents.BallHitWall += OnImpact;
        GameEvents.BrickDestroyed += OnImpact;
    }

    private void OnDisable()
    {
        GameEvents.BallHitPaddle -= OnImpact;
        GameEvents.BallHitWall -= OnImpact;
        GameEvents.BrickDestroyed -= OnImpact;

        time = -1f;
        transform.localScale = baseScale;
        transform.localPosition = basePosition;
    }

    private void OnImpact(ImpactInfo info)
    {
        Vector2 normal = info.Normal.sqrMagnitude > 0.0001f ? info.Normal : Vector2.up;

        // Point the visual's local X along the normal; the squash then happens on X.
        float angle = Mathf.Atan2(normal.y, normal.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
        time = 0f;
    }

    private void Update()
    {
        if (time >= 0f)
        {
            time += Time.deltaTime;
            float s = Easing.SpringFromDisplacement(squash, time, frequency, damping);
            if (time >= settleTime)
            {
                time = -1f;
                s = 0f;
            }

            transform.localScale = new Vector3(
                baseScale.x * (1f - s),
                baseScale.y * (1f + s * bulge),
                baseScale.z);
        }

        if (HitStop.IsFrozen)
        {
            float parentScale = transform.parent != null ? transform.parent.lossyScale.x : 1f;
            Vector2 jitter = Random.insideUnitCircle * (freezeTremble / Mathf.Max(0.0001f, parentScale));
            transform.localPosition = basePosition + (Vector3)jitter;
        }
        else
        {
            transform.localPosition = basePosition;
        }
    }
}
