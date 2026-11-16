using TMPro;
using UnityEngine;
using UnityEngine.UI;


public class RollingScoreCounter : MonoBehaviour
{
    [SerializeField] private HUD hud;

    [Tooltip("Digit strips, most significant first. Each holds 11 digits: 0-9, then 0 again.")]
    [SerializeField] private RectTransform[] strips;

    [Tooltip("Optional shine bar inside each drum, same order as the strips.")]
    [SerializeField] private Graphic[] shines;

    [SerializeField] private Graphic twinkle;

    [Tooltip("Distance between two digits on a strip, in canvas pixels.")]
    [SerializeField] private float digitStep = 60f;

    [Header("Roll")]
    [Tooltip("Roll time for a one-digit step, in seconds.")]
    [SerializeField] private float rollTime = 0.45f;
    [SerializeField] private float extraTimePerDigit = 0.04f;
    [SerializeField] private float maxRollTime = 0.8f;
    [Tooltip("Finishing speed relative to the average speed. 3 = ease-in cubic: slow start, slams in. Lower is gentler.")]
    [Range(2f, 3f)]
    [SerializeField] private float slam = 3f;

    [Header("Click")]
    [Tooltip("Largest overshoot past the digit when it slams in, in digits.")]
    [SerializeField] private float maxOvershoot = 0.1f;
    [SerializeField] private float clickFrequency = 12f;
    [Range(0.1f, 1f)]
    [SerializeField] private float clickDamping = 0.55f;
    [Tooltip("Scale punch of the drum on landing (0.07 = 7% bigger for an instant).")]
    [SerializeField] private float punch = 0.07f;
    [SerializeField] private float punchTime = 0.16f;

    [Header("Shine and twinkle")]
    [SerializeField] private Color digitColor = new Color(1f, 0.96f, 0.88f, 1f);
    [SerializeField] private Color clickColor = new Color(1f, 0.84f, 0.38f, 1f);
    [SerializeField] private float colorFadeTime = 0.35f;
    [SerializeField] private float shineTime = 0.3f;
    [Range(0f, 1f)]
    [SerializeField] private float shineAlpha = 0.4f;
    [Tooltip("Delay between neighbouring drums, so the shine reads as one sweep left to right.")]
    [SerializeField] private float shineStagger = 0.03f;
    [SerializeField] private float twinkleTime = 0.42f;
    [SerializeField] private float twinkleSpin = 90f;

    private class Drum
    {
        public RectTransform Strip;
        public RectTransform Frame;
        public TMP_Text[] Digits;
        public Graphic Shine;
        public float ShineTravel;

        public float Value;
        public float From;
        public float To;
        public float StartSlope;
        public float Duration;
        public float Time;
        public bool Rolling;

        public float ClickTime = -1f;
        public float ClickAmplitude;
        public float PunchTime = -1f;
        public float ColorTime = -1f;
        public float ShineTime;
        public bool Shining;
        public bool LandedThisFrame;
    }

    private Drum[] drums;
    private RectTransform twinkleRect;
    private float twinkleTimer = -1f;
    private readonly Vector3[] corners = new Vector3[4];

    private void Awake()
    {
        drums = new Drum[strips.Length];
        for (int i = 0; i < strips.Length; i++)
        {
            var drum = new Drum
            {
                Strip = strips[i],
                Frame = strips[i].parent as RectTransform,
                Digits = strips[i].GetComponentsInChildren<TMP_Text>(true),
                Shine = shines != null && i < shines.Length ? shines[i] : null
            };
            drum.ShineTravel = drum.Frame != null ? drum.Frame.rect.width : 60f;
            SetShine(drum, -drum.ShineTravel, 0f);
            SetDigitColor(drum, digitColor);
            drums[i] = drum;
        }

        if (twinkle != null)
        {
            twinkleRect = twinkle.rectTransform;
            twinkleRect.localScale = Vector3.zero;
        }
    }

    private void OnEnable()
    {
        GameEvents.ScoreChanged += SetScore;
        if (hud != null) hud.ScoreHandledExternally = true;
    }

    private void OnDisable()
    {
        GameEvents.ScoreChanged -= SetScore;
        if (hud != null) hud.ScoreHandledExternally = false;
    }

    private void Start()
    {
        Snap(GameManager.Instance != null ? GameManager.Instance.Score : 0);
    }

    /// <summary>Show a score immediately, without rolling.</summary>
    public void Snap(int score)
    {
        for (int i = 0; i < drums.Length; i++)
        {
            Drum d = drums[i];
            d.Value = Place(score, i);
            d.Rolling = false;
            d.ClickTime = -1f;
            ApplyStrip(d, 0f);
        }
    }

    /// <summary>Roll to a new score.</summary>
    public void SetScore(int score)
    {
        for (int i = 0; i < drums.Length; i++)
        {
            Drum d = drums[i];
            float target = Place(score, i);
            float current = d.Value;
            float velocity = 0f;

            if (d.Rolling)
            {
                if (Mathf.Approximately(d.To, target)) continue;
                velocity = Velocity(d);
            }
            else if (Mathf.Approximately(current, target))
            {
                continue;
            }

            // Drums store a running count, not a digit (the tens drum reads 12 at a score of 120).
            // Shift by whole turns so a big jump never spins more than one lap; the face shown is unchanged.
            float diff = target - current;
            if (Mathf.Abs(diff) >= 10f)
            {
                float shift = 10f * (float)System.Math.Truncate(diff / 10f);
                current += shift;
                diff -= shift;
            }

            if (Mathf.Abs(diff) < 0.0001f)
            {
                d.Value = target;
                d.Rolling = false;
                continue;
            }

            float duration = Mathf.Min(maxRollTime, rollTime + extraTimePerDigit * (Mathf.Abs(diff) - 1f));

            // Re-targeted mid-roll: keep the current speed instead of stalling back to a slow start.
            float startSlope = 0f;
            if (d.Rolling)
            {
                duration *= 0.75f;
                startSlope = velocity * duration;
                if (startSlope * diff < 0f) startSlope = 0f;
                startSlope = Mathf.Clamp(startSlope, -1.5f * Mathf.Abs(diff), 1.5f * Mathf.Abs(diff));
            }

            d.From = current;
            d.Value = current;
            d.To = target;
            d.StartSlope = startSlope;
            d.Duration = duration;
            d.Time = 0f;
            d.Rolling = true;
            d.ClickTime = -1f;
        }
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        int firstLanded = -1;

        for (int i = 0; i < drums.Length; i++)
        {
            Drum d = drums[i];
            d.LandedThisFrame = false;

            if (d.Rolling)
            {
                d.Time += dt;
                float u = d.Time / d.Duration;
                if (u >= 1f)
                {
                    float endVelocity = slam * (d.To - d.From) / d.Duration;
                    d.Value = d.To;
                    d.Rolling = false;
                    StartClick(d, endVelocity);

                    // Celebrate gains only; a game-over rewind just clicks.
                    if (endVelocity > 0f)
                    {
                        d.LandedThisFrame = true;
                        if (firstLanded < 0) firstLanded = i;
                    }
                }
                else
                {
                    d.Value = Evaluate(d, u);
                }
            }

            float offset = 0f;
            if (d.ClickTime >= 0f)
            {
                d.ClickTime += dt;
                offset = Easing.SpringFromImpulse(d.ClickAmplitude, d.ClickTime, clickFrequency, clickDamping);
                if (d.ClickTime > 0.5f) d.ClickTime = -1f;
            }

            ApplyStrip(d, offset);
        }

        if (firstLanded >= 0)
        {
            for (int i = firstLanded; i < drums.Length; i++)
            {
                Drum d = drums[i];
                if (!d.LandedThisFrame) continue;
                d.PunchTime = 0f;
                d.ColorTime = 0f;
                d.ShineTime = -shineStagger * (i - firstLanded);
                d.Shining = true;
            }

            StartTwinkle(drums[firstLanded]);
        }

        for (int i = 0; i < drums.Length; i++) AnimateLanding(drums[i], dt);
        AnimateTwinkle(dt);
    }

    private int Place(int score, int index)
    {
        int power = 1;
        for (int k = 0; k < drums.Length - 1 - index; k++) power *= 10;
        return Mathf.Max(0, score) / power;
    }

    // Cubic Hermite from the start value/slope to the target with a steep end slope (= slam).
    // With a zero start slope and slam = 3 this is exactly ease-in cubic.
    private float Evaluate(Drum d, float u)
    {
        float delta = d.To - d.From;
        float u2 = u * u;
        float u3 = u2 * u;
        float h10 = u3 - 2f * u2 + u;
        float h01 = -2f * u3 + 3f * u2;
        float h11 = u3 - u2;
        return d.From + h10 * d.StartSlope + h01 * delta + h11 * (slam * delta);
    }

    private float Velocity(Drum d)
    {
        float u = Mathf.Clamp01(d.Time / d.Duration);
        float delta = d.To - d.From;
        float dh10 = 3f * u * u - 4f * u + 1f;
        float dh01 = -6f * u * u + 6f * u;
        float dh11 = 3f * u * u - 2f * u;
        return (dh10 * d.StartSlope + dh01 * delta + dh11 * slam * delta) / d.Duration;
    }

    private void StartClick(Drum d, float endVelocity)
    {
        // Carry the slam's speed into a short, stiff spring: a tiny overshoot that snaps back.
        float omega = Easing.SpringDampedOmega(clickFrequency, clickDamping);
        float limit = maxOvershoot / Easing.SpringImpulsePeak(clickDamping);
        d.ClickAmplitude = Mathf.Clamp(endVelocity / omega, -limit, limit);
        d.ClickTime = 0f;
    }

    private void ApplyStrip(Drum d, float offset)
    {
        Vector2 position = d.Strip.anchoredPosition;
        position.y = Mathf.Repeat(d.Value + offset, 10f) * digitStep;
        d.Strip.anchoredPosition = position;
    }

    private void AnimateLanding(Drum d, float dt)
    {
        if (d.PunchTime >= 0f && d.Frame != null)
        {
            d.PunchTime += dt;
            float k = Mathf.Clamp01(d.PunchTime / punchTime);
            d.Frame.localScale = Vector3.one * (1f + punch * (1f - Easing.OutCubic(k)));
            if (k >= 1f) d.PunchTime = -1f;
        }

        if (d.ColorTime >= 0f)
        {
            d.ColorTime += dt;
            float k = Mathf.Clamp01(d.ColorTime / colorFadeTime);
            SetDigitColor(d, Color.Lerp(clickColor, digitColor, Easing.OutQuad(k)));
            if (k >= 1f) d.ColorTime = -1f;
        }

        if (d.Shining)
        {
            d.ShineTime += dt;
            if (d.ShineTime < 0f) return;

            float k = Mathf.Clamp01(d.ShineTime / shineTime);
            float x = Mathf.Lerp(-d.ShineTravel, d.ShineTravel, Easing.InOutSine(k));
            SetShine(d, x, shineAlpha * Mathf.Sin(Mathf.PI * k));
            if (k >= 1f) d.Shining = false;
        }
    }

    private void StartTwinkle(Drum d)
    {
        if (twinkleRect == null || d.Frame == null) return;

        d.Frame.GetWorldCorners(corners);
        twinkleRect.position = corners[2]; // top-right corner of the drum
        twinkleTimer = 0f;
    }

    private void AnimateTwinkle(float dt)
    {
        if (twinkleRect == null || twinkleTimer < 0f) return;

        twinkleTimer += dt;
        float k = Mathf.Clamp01(twinkleTimer / twinkleTime);
        float scale = k < 0.3f
            ? Easing.OutBack(k / 0.3f)
            : 1f - Easing.InCubic((k - 0.3f) / 0.7f);

        twinkleRect.localScale = Vector3.one * Mathf.Max(0f, scale);
        twinkleRect.localEulerAngles = new Vector3(0f, 0f, twinkleSpin * k);
        if (k >= 1f)
        {
            twinkleTimer = -1f;
            twinkleRect.localScale = Vector3.zero;
        }
    }

    private static void SetShine(Drum d, float x, float alpha)
    {
        if (d.Shine == null) return;
        RectTransform rect = d.Shine.rectTransform;
        Vector2 position = rect.anchoredPosition;
        position.x = x;
        rect.anchoredPosition = position;

        Color c = d.Shine.color;
        c.a = alpha;
        d.Shine.color = c;
    }

    private static void SetDigitColor(Drum d, Color color)
    {
        for (int i = 0; i < d.Digits.Length; i++) d.Digits[i].color = color;
    }
}
