using UnityEngine;

/// <summary>
/// One sound "slot" in <see cref="GameAudio"/>: a few interchangeable clips plus how to play them.
/// Each play picks a clip at random (never the same one twice in a row when there are several)
/// and a random pitch inside <see cref="pitch"/>, so repeated hits never sound identical.
/// </summary>
[System.Serializable]
public class SoundEffect
{
    [Tooltip("Drop 1 or more clips here. One is picked at random each time.")]
    public AudioClip[] clips;

    [Range(0f, 1f)]
    public float volume = 0.8f;

    [Tooltip("Random pitch range (1 = original). 0.95 to 1.05 is a slight variation.")]
    public Vector2 pitch = new Vector2(0.95f, 1.05f);

    [Tooltip("Ignore repeat triggers closer together than this, in seconds, so stacked hits don't get loud.")]
    public float minInterval = 0.03f;

    [System.NonSerialized] private int lastIndex = -1;
    [System.NonSerialized] private float lastPlayTime = float.NegativeInfinity;

    public SoundEffect() { }

    public SoundEffect(float volume, float minPitch, float maxPitch, float minInterval)
    {
        this.volume = volume;
        pitch = new Vector2(minPitch, maxPitch);
        this.minInterval = minInterval;
    }

    /// <summary>True if the cooldown allows a play right now; records the play time when it does.</summary>
    public bool TryConsume(float now)
    {
        if (now - lastPlayTime < minInterval) return false;
        lastPlayTime = now;
        return true;
    }

    /// <summary>A random clip, avoiding an immediate repeat. Null if the slot is empty.</summary>
    public AudioClip Pick()
    {
        if (clips == null || clips.Length == 0) return null;

        int count = 0;
        for (int i = 0; i < clips.Length; i++)
            if (clips[i] != null) count++;
        if (count == 0) return null;

        // Choose among the non-empty clips, skipping the last one played when there is a choice.
        bool canSkip = count > 1 && lastIndex >= 0 && lastIndex < clips.Length && clips[lastIndex] != null;
        int skip = canSkip ? lastIndex : -1;
        int choices = skip >= 0 ? count - 1 : count;
        int target = Random.Range(0, choices);

        for (int i = 0, seen = 0; i < clips.Length; i++)
        {
            if (clips[i] == null || i == skip) continue;
            if (seen++ == target)
            {
                lastIndex = i;
                return clips[i];
            }
        }

        return null;
    }

    public float RandomPitch() => Random.Range(Mathf.Min(pitch.x, pitch.y), Mathf.Max(pitch.x, pitch.y));
}
