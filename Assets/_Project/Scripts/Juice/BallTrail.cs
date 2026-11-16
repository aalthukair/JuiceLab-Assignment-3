using UnityEngine;

public class BallTrail : MonoBehaviour
{
    [Tooltip("Soft puffs along the path. Emission module off; this script emits.")]
    [SerializeField] private ParticleSystem trail;

    [Tooltip("Distance between trail puffs, in world units.")]
    [SerializeField] private float spacing = 0.05f;

    [Tooltip("Optional tiny glints that drift off the trail.")]
    [SerializeField] private ParticleSystem glints;

    [Tooltip("Chance of a glint per trail puff.")]
    [Range(0f, 1f)]
    [SerializeField] private float glintChance = 0.1f;

    [SerializeField] private Vector2 glintSpeed = new Vector2(0.2f, 0.6f);

    [Tooltip("A jump bigger than this in one frame is treated as a teleport.")]
    [SerializeField] private float teleportDistance = 1.5f;

    private Vector3 last;
    private bool hasLast;
    private float carry;

    private void OnEnable()
    {
        GameEvents.BallLost += ResetTrail;
        ResetTrail();
    }

    private void OnDisable() => GameEvents.BallLost -= ResetTrail;

    private void ResetTrail()
    {
        hasLast = false;
        carry = 0f;
    }

    private void LateUpdate()
    {
        if (trail == null) return;

        Vector3 position = transform.position;
        if (!hasLast)
        {
            last = position;
            hasLast = true;
            return;
        }

        Vector3 delta = position - last;
        float distance = delta.magnitude;
        if (distance > teleportDistance)
        {
            last = position;
            carry = 0f;
            return;
        }

        if (distance < 0.00001f) return;

        Vector3 direction = delta / distance;
        float lifetime = trail.main.startLifetime.constant;
        float secondsPerUnit = Time.deltaTime / distance;

        var emit = new ParticleSystem.EmitParams { applyShapeToPosition = false };
        carry += distance;
        while (carry >= spacing)
        {
            carry -= spacing;

            // The ball passed this spot "carry" units ago; age the puff to match so the trail tapers smoothly.
            emit.position = position - direction * carry;
            emit.startLifetime = Mathf.Max(0.01f, lifetime - carry * secondsPerUnit);
            trail.Emit(emit, 1);

            if (glints != null && Random.value < glintChance)
            {
                var glint = new ParticleSystem.EmitParams
                {
                    applyShapeToPosition = false,
                    position = emit.position + (Vector3)(Random.insideUnitCircle * 0.08f),
                    velocity = (Vector3)(Random.insideUnitCircle.normalized * Random.Range(glintSpeed.x, glintSpeed.y))
                };
                glints.Emit(glint, 1);
            }
        }

        last = position;
    }
}
