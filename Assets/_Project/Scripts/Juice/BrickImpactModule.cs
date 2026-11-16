using UnityEngine;


public class BrickImpactModule : MonoBehaviour
{
    [Header("Hit-stop")]
    [Tooltip("Freeze length in seconds of real time. 0.06 is about 4 frames at 60 fps.")]
    [SerializeField] private float freezeTime = 0.06f;
    [Tooltip("Extra freeze per combo step, so long chains hit a little harder.")]
    [SerializeField] private float freezePerCombo = 0.008f;
    [SerializeField] private int maxComboSteps = 4;

    [Header("Camera shake")]
    [SerializeField] private float shakeAmplitude = 0.07f;
    [SerializeField] private float shakeDuration = 0.18f;
    [SerializeField] private float shakePerCombo = 0.006f;

    [Header("Hit spark")]
    [SerializeField] private ParticleSystem flash;
    [SerializeField] private ParticleSystem ring;
    [SerializeField] private ParticleSystem sparks;
    [SerializeField] private int sparkCount = 7;
    [SerializeField] private Vector2 sparkSpeed = new Vector2(4f, 7.5f);
    [Tooltip("How much of the brick colour tints the ring and sparks (0 = pure white).")]
    [Range(0f, 1f)]
    [SerializeField] private float tint = 0.45f;

    private void OnEnable() => GameEvents.BrickDestroyed += OnBrickDestroyed;

    private void OnDisable() => GameEvents.BrickDestroyed -= OnBrickDestroyed;

    private void OnBrickDestroyed(ImpactInfo info)
    {
        int comboSteps = Mathf.Clamp(info.Combo - 1, 0, maxComboSteps);

        HitStop.Freeze(freezeTime + comboSteps * freezePerCombo);
        CameraShaker.AddShake(shakeAmplitude + comboSteps * shakePerCombo, shakeDuration);
        EmitSpark(info);
    }

    private void EmitSpark(ImpactInfo info)
    {
        Color tinted = Color.Lerp(Color.white, info.Color, tint);
        tinted.a = 1f;

        var emit = new ParticleSystem.EmitParams
        {
            position = info.Point,
            applyShapeToPosition = false,
            startColor = Color.white
        };

        if (flash != null) flash.Emit(emit, 1);

        emit.startColor = tinted;
        if (ring != null) ring.Emit(emit, 1);

        if (sparks == null) return;

        // Evenly spread with a little jitter: reads as a starburst, never as a clump.
        float baseAngle = Random.Range(0f, 360f);
        for (int i = 0; i < sparkCount; i++)
        {
            float angle = (baseAngle + i * 360f / sparkCount + Random.Range(-14f, 14f)) * Mathf.Deg2Rad;
            float speed = Random.Range(sparkSpeed.x, sparkSpeed.y);
            emit.velocity = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * speed;
            sparks.Emit(emit, 1);
        }
    }
}
