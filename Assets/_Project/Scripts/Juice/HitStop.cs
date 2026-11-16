using UnityEngine;


public class HitStop : MonoBehaviour
{
    [Tooltip("Ceiling for any single freeze, so chained hits can never lock the game up.")]
    [SerializeField] private float maxFreeze = 0.12f;

    private static HitStop instance;

    private float endTime;
    private bool frozen;
    private float restoreScale = 1f;

    /// <summary>True while the game is held in a hit-stop.</summary>
    public static bool IsFrozen => instance != null && instance.frozen;

    private void OnEnable() => instance = this;

    private void OnDisable()
    {
        if (frozen) Release();
        if (instance == this) instance = null;
    }

    /// <summary>Freeze the game for <paramref name="duration"/> seconds of real time.</summary>
    public static void Freeze(float duration)
    {
        if (instance == null || duration <= 0f) return;
        instance.Begin(duration);
    }

    private void Begin(float duration)
    {
        float now = Time.unscaledTime;
        float requestedEnd = now + Mathf.Min(duration, maxFreeze);

        if (!frozen)
        {
            restoreScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            frozen = true;
            endTime = requestedEnd;
        }
        else
        {
            endTime = Mathf.Max(endTime, requestedEnd);
        }
    }

    private void Update()
    {
        if (frozen && Time.unscaledTime >= endTime) Release();
    }

    private void Release()
    {
        frozen = false;
        Time.timeScale = restoreScale;
    }
}
