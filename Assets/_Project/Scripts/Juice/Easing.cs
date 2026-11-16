using UnityEngine;

/// <summary>
/// Easing curves shared by the juice modules. Every function takes t in 0..1 and returns 0..1
/// (OutBack overshoots past 1 on purpose).
/// </summary>
public static class Easing
{
    public static float InCubic(float t) => t * t * t;

    public static float OutCubic(float t)
    {
        t = 1f - t;
        return 1f - t * t * t;
    }

    public static float OutQuad(float t) => 1f - (1f - t) * (1f - t);

    public static float InOutSine(float t) => -(Mathf.Cos(Mathf.PI * t) - 1f) * 0.5f;

    public static float OutBack(float t, float overshoot = 1.70158f)
    {
        t -= 1f;
        return 1f + (overshoot + 1f) * t * t * t + overshoot * t * t;
    }

    /// <summary>
    /// Damped spring released from <paramref name="amplitude"/> at t = 0 (cosine form: starts at full
    /// displacement). Closed form, so it is stable at any frame rate.
    /// </summary>
    public static float SpringFromDisplacement(float amplitude, float time, float frequency, float damping)
    {
        float omega = 2f * Mathf.PI * frequency;
        float dampedOmega = omega * Mathf.Sqrt(Mathf.Max(0.0001f, 1f - damping * damping));
        return amplitude * Mathf.Exp(-damping * omega * time) * Mathf.Cos(dampedOmega * time);
    }

    /// <summary>
    /// Damped spring kicked with a velocity at t = 0 (sine form: starts at rest, moves out, glides back).
    /// <paramref name="amplitude"/> is roughly the size of the first swing.
    /// </summary>
    public static float SpringFromImpulse(float amplitude, float time, float frequency, float damping)
    {
        float omega = 2f * Mathf.PI * frequency;
        float dampedOmega = omega * Mathf.Sqrt(Mathf.Max(0.0001f, 1f - damping * damping));
        return amplitude * Mathf.Exp(-damping * omega * time) * Mathf.Sin(dampedOmega * time);
    }

    /// <summary>
    /// Height of the first swing of <see cref="SpringFromImpulse"/> for amplitude 1.
    /// Divide by this to make "amplitude" mean "how far it actually goes".
    /// </summary>
    public static float SpringImpulsePeak(float damping)
    {
        float root = Mathf.Sqrt(Mathf.Max(0.0001f, 1f - damping * damping));
        float phase = Mathf.Atan2(root, damping);
        return Mathf.Exp(-damping / root * phase) * root;
    }

    /// <summary>Angular speed of the damped spring, used to match a starting velocity.</summary>
    public static float SpringDampedOmega(float frequency, float damping)
    {
        return 2f * Mathf.PI * frequency * Mathf.Sqrt(Mathf.Max(0.0001f, 1f - damping * damping));
    }
}
