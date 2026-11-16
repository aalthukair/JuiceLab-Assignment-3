using UnityEngine;

/// <summary>
/// Visual recoil for the paddle's Visual child. When the ball lands, the paddle dips a little,
/// squashes (shorter and wider), then springs back. Only the visual moves: the paddle's collider
/// and the bounce-angle maths (Paddle.Width, measured once in Awake) are unaffected.
/// </summary>
public class PaddleRecoil : MonoBehaviour
{
    [Tooltip("How far the paddle dips on impact, in world units.")]
    [SerializeField] private float recoilDistance = 0.1f;

    [Tooltip("How much the paddle flattens on impact (0.15 = 15% shorter).")]
    [Range(0f, 0.5f)]
    [SerializeField] private float squash = 0.15f;

    [Tooltip("Sideways bulge per unit of squash.")]
    [Range(0f, 1.5f)]
    [SerializeField] private float bulge = 0.35f;

    [Tooltip("Spring speed in Hz. Lower is a slower, softer dip.")]
    [SerializeField] private float frequency = 4f;

    [Range(0.05f, 1f)]
    [SerializeField] private float damping = 0.5f;

    [SerializeField] private float settleTime = 0.5f;

    private Vector3 baseScale;
    private Vector3 basePosition;
    private float time = -1f;

    private void Awake()
    {
        baseScale = transform.localScale;
        basePosition = transform.localPosition;
    }

    private void OnEnable() => GameEvents.BallHitPaddle += OnBallHitPaddle;

    private void OnDisable()
    {
        GameEvents.BallHitPaddle -= OnBallHitPaddle;
        time = -1f;
        transform.localScale = baseScale;
        transform.localPosition = basePosition;
    }

    private void OnBallHitPaddle(ImpactInfo info) => time = 0f;

    private void Update()
    {
        if (time < 0f) return;

        time += Time.deltaTime;
        if (time >= settleTime)
        {
            time = -1f;
            transform.localScale = baseScale;
            transform.localPosition = basePosition;
            return;
        }

        // Dip: starts at rest and glides down and back (impulse form), so there is no pop.
        float peak = Easing.SpringImpulsePeak(damping);
        float dip = Easing.SpringFromImpulse(recoilDistance / peak, time, frequency, damping);
        Vector3 worldOffset = Vector3.down * dip;
        Vector3 localOffset = transform.parent != null
            ? transform.parent.InverseTransformVector(worldOffset)
            : worldOffset;
        transform.localPosition = basePosition + localOffset;

        // Squash: full on contact, then springs back.
        float s = Easing.SpringFromDisplacement(squash, time, frequency * 1.4f, damping);
        transform.localScale = new Vector3(
            baseScale.x * (1f + s * bulge),
            baseScale.y * (1f - s),
            baseScale.z);
    }
}
