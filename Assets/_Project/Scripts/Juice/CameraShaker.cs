using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Light, smooth camera shake. Two kinds of motion, both on unscaled time so they keep playing
/// through hit-stop:
///  - Shake: a smooth Perlin-noise wobble that fades out (brick impacts).
///  - Kick: a single directional push that eases out and glides back, no oscillation (death).
/// Translation only, no rotation, and the summed offset is clamped, so stacked events stay gentle.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraShaker : MonoBehaviour
{
    [Tooltip("Global multiplier for every shake. 0 turns camera shake off entirely.")]
    [Range(0f, 2f)]
    [SerializeField] private float intensity = 1f;

    [Tooltip("Largest offset the camera may ever reach, in world units (the view is 12 units tall).")]
    [SerializeField] private float maxOffset = 0.3f;

    [Tooltip("Wobble speed in noise cycles per second. Lower reads smoother, higher reads sharper.")]
    [SerializeField] private float frequency = 14f;

    [Tooltip("Time to fade a shake in, so it never starts with a jump.")]
    [SerializeField] private float fadeIn = 0.02f;

    private struct Shake
    {
        public float Amplitude;
        public float Duration;
        public float Time;
        public float Seed;
    }

    private struct Kick
    {
        public Vector2 Offset;
        public float Attack;
        public float Release;
        public float Time;
    }

    private static CameraShaker instance;

    private readonly List<Shake> shakes = new List<Shake>();
    private readonly List<Kick> kicks = new List<Kick>();
    private Vector3 basePosition;

    private void OnEnable()
    {
        instance = this;
        basePosition = transform.localPosition;
    }

    private void OnDisable()
    {
        transform.localPosition = basePosition;
        shakes.Clear();
        kicks.Clear();
        if (instance == this) instance = null;
    }

    /// <summary>A short, smooth wobble that fades out over <paramref name="duration"/> seconds.</summary>
    public static void AddShake(float amplitude, float duration)
    {
        if (instance == null) return;
        instance.shakes.Add(new Shake
        {
            Amplitude = amplitude,
            Duration = Mathf.Max(0.01f, duration),
            Seed = Random.Range(0f, 1000f)
        });
    }

    /// <summary>
    /// Push the camera <paramref name="distance"/> units along <paramref name="direction"/>,
    /// easing out over <paramref name="attack"/> seconds, then glide back over <paramref name="release"/>.
    /// </summary>
    public static void AddKick(Vector2 direction, float distance, float attack, float release)
    {
        if (instance == null) return;
        instance.kicks.Add(new Kick
        {
            Offset = direction.normalized * distance,
            Attack = Mathf.Max(0.01f, attack),
            Release = Mathf.Max(0.01f, release)
        });
    }

    private void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        Vector2 offset = Vector2.zero;

        for (int i = shakes.Count - 1; i >= 0; i--)
        {
            Shake s = shakes[i];
            s.Time += dt;
            if (s.Time >= s.Duration)
            {
                shakes.RemoveAt(i);
                continue;
            }

            float k = s.Time / s.Duration;
            float envelope = (1f - k) * (1f - k) * Mathf.Clamp01(s.Time / fadeIn);
            float n = s.Time * frequency;
            float x = Mathf.PerlinNoise(s.Seed, n) * 2f - 1f;
            float y = Mathf.PerlinNoise(s.Seed + 37.1f, n) * 2f - 1f;
            offset += new Vector2(x, y) * (s.Amplitude * envelope);
            shakes[i] = s;
        }

        for (int i = kicks.Count - 1; i >= 0; i--)
        {
            Kick kick = kicks[i];
            kick.Time += dt;
            float total = kick.Attack + kick.Release;
            if (kick.Time >= total)
            {
                kicks.RemoveAt(i);
                continue;
            }

            float weight = kick.Time < kick.Attack
                ? Easing.OutQuad(kick.Time / kick.Attack)
                : 1f - Easing.InOutSine((kick.Time - kick.Attack) / kick.Release);
            offset += kick.Offset * weight;
            kicks[i] = kick;
        }

        offset = Vector2.ClampMagnitude(offset * intensity, maxOffset);
        transform.localPosition = basePosition + (Vector3)offset;
    }
}
