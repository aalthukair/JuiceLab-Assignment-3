using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Feedback for losing the ball: a quick red tint over the screen (stronger at the edges) that
/// fades straight away, plus a small, smooth downward camera kick. Unscaled time throughout.
/// </summary>
public class DeathFeedback : MonoBehaviour
{
    [Header("Red tint")]
    [Tooltip("Full-screen image. Must not be a raycast target, or the paddle stops following the mouse.")]
    [SerializeField] private Image tint;
    [SerializeField] private Color tintColor = new Color(1f, 0.12f, 0.14f, 1f);
    [Tooltip("The project renders in Linear colour space, where overlays read much stronger than the number suggests. Keep this low.")]
    [Range(0f, 1f)]
    [SerializeField] private float peakAlpha = 0.14f;
    [SerializeField] private float fadeIn = 0.04f;
    [SerializeField] private float fadeOut = 0.4f;

    [Header("Camera")]
    [Tooltip("How far the camera dips, in world units (the view is 12 units tall).")]
    [SerializeField] private float kickDistance = 0.22f;
    [SerializeField] private float kickAttack = 0.07f;
    [SerializeField] private float kickRelease = 0.35f;
    [Tooltip("A faint wobble on top of the dip. 0 for a pure dip.")]
    [SerializeField] private float shakeAmplitude = 0.03f;
    [SerializeField] private float shakeDuration = 0.25f;

    private float time = -1f;

    private void Awake() => SetAlpha(0f);

    private void OnEnable() => GameEvents.BallLost += OnBallLost;

    private void OnDisable()
    {
        GameEvents.BallLost -= OnBallLost;
        time = -1f;
        SetAlpha(0f);
    }

    private void OnBallLost()
    {
        time = 0f;
        CameraShaker.AddKick(Vector2.down, kickDistance, kickAttack, kickRelease);
        if (shakeAmplitude > 0f) CameraShaker.AddShake(shakeAmplitude, shakeDuration);
    }

    private void Update()
    {
        if (time < 0f) return;

        time += Time.unscaledDeltaTime;
        float alpha;
        if (time < fadeIn)
        {
            alpha = Easing.OutQuad(time / fadeIn);
        }
        else
        {
            float k = Mathf.Clamp01((time - fadeIn) / fadeOut);
            alpha = (1f - k) * (1f - k);
            if (k >= 1f) time = -1f;
        }

        SetAlpha(alpha * peakAlpha);
    }

    private void SetAlpha(float alpha)
    {
        if (tint == null) return;
        Color c = tintColor;
        c.a = alpha;
        tint.color = c;
        tint.enabled = alpha > 0.001f;
    }
}
