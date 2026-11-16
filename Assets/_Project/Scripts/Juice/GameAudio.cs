using UnityEngine;

/// <summary>
/// Small sound system for the After scene. Listens to <see cref="GameEvents"/> and plays a
/// <see cref="SoundEffect"/> for each one, plus looping background music. Gameplay code never
/// calls it, so it can be removed or swapped without touching the game.
///
/// Every slot is optional: an empty slot is simply silent.
/// Sound effects play through a small pool of AudioSources so overlapping hits don't cut each
/// other off, and each play gets its own pitch. Audio ignores Time.timeScale, so hit-stop never
/// delays a sound.
/// </summary>
public class GameAudio : MonoBehaviour
{
    [Header("Mix")]
    [Range(0f, 1f)]
    [SerializeField] private float masterVolume = 1f;
    [Range(0f, 1f)]
    [SerializeField] private float effectsVolume = 1f;
    [Range(0f, 1f)]
    [SerializeField] private float musicVolume = 0.45f;

    [Header("Music")]
    [Tooltip("Loops for the whole session.")]
    [SerializeField] private AudioClip music;
    [Tooltip("Seconds to fade the music in at the start.")]
    [SerializeField] private float musicFadeIn = 1.5f;

    [Header("Sound effects")]
    [Tooltip("Ball bounces off the paddle.")]
    [SerializeField] private SoundEffect paddleHit = new SoundEffect(0.7f, 0.95f, 1.05f, 0.05f);
    [Tooltip("Ball bounces off a wall (optional).")]
    [SerializeField] private SoundEffect wallHit = new SoundEffect(0.45f, 0.92f, 1.08f, 0.05f);
    [Tooltip("A brick breaks.")]
    [SerializeField] private SoundEffect brickBreak = new SoundEffect(0.8f, 0.94f, 1.06f, 0.02f);
    [Tooltip("Ball falls past the paddle (a life is lost).")]
    [SerializeField] private SoundEffect ballLost = new SoundEffect(0.9f, 0.97f, 1.03f, 0.2f);
    [Tooltip("Last life lost. Plays instead of Ball Lost. Falls back to Ball Lost if empty.")]
    [SerializeField] private SoundEffect gameOver = new SoundEffect(1f, 1f, 1f, 0.2f);

    [Header("Brick combo")]
    [Tooltip("Each brick broken without touching the paddle plays a little higher. 0 turns it off.")]
    [SerializeField] private float comboPitchStep = 0.04f;
    [SerializeField] private int maxComboSteps = 6;

    [Header("Game over")]
    [Tooltip("Music volume while the game over sound plays (1 = no ducking).")]
    [Range(0f, 1f)]
    [SerializeField] private float gameOverMusicDuck = 0.35f;

    [Header("Voices")]
    [Tooltip("How many effects can overlap before the oldest is cut off.")]
    [SerializeField] private int voices = 8;

    private AudioSource musicSource;
    private AudioSource[] pool;
    private float[] voiceStart;
    private int lastLives = -1;
    private bool gameOverPending;
    private float musicFade;
    private float duck = 1f;
    private float duckUntil;

    private void Awake()
    {
        musicSource = CreateSource();
        musicSource.loop = true;

        pool = new AudioSource[Mathf.Max(1, voices)];
        voiceStart = new float[pool.Length];
        for (int i = 0; i < pool.Length; i++) pool[i] = CreateSource();
    }

    private AudioSource CreateSource()
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f; // 2D: same volume wherever the camera is
        return source;
    }

    private void OnEnable()
    {
        GameEvents.BallHitPaddle += OnBallHitPaddle;
        GameEvents.BallHitWall += OnBallHitWall;
        GameEvents.BrickDestroyed += OnBrickDestroyed;
        GameEvents.LivesChanged += OnLivesChanged;
        GameEvents.BallLost += OnBallLost;
    }

    private void OnDisable()
    {
        GameEvents.BallHitPaddle -= OnBallHitPaddle;
        GameEvents.BallHitWall -= OnBallHitWall;
        GameEvents.BrickDestroyed -= OnBrickDestroyed;
        GameEvents.LivesChanged -= OnLivesChanged;
        GameEvents.BallLost -= OnBallLost;
    }

    private void Start()
    {
        if (GameManager.Instance != null) lastLives = GameManager.Instance.Lives;
    }

    private void OnBallHitPaddle(ImpactInfo info) => Play(paddleHit);

    private void OnBallHitWall(ImpactInfo info) => Play(wallHit);

    private void OnBrickDestroyed(ImpactInfo info)
    {
        int step = Mathf.Clamp(info.Combo - 1, 0, maxComboSteps);
        Play(brickBreak, step * comboPitchStep);
    }

    // GameManager has no game-over event, but it refills the lives when the last one is lost,
    // so lives going *up* means the next BallLost is a game over. Gameplay code stays untouched.
    private void OnLivesChanged(int lives)
    {
        if (lastLives >= 0 && lives > lastLives) gameOverPending = true;
        lastLives = lives;
    }

    private void OnBallLost()
    {
        bool isGameOver = gameOverPending;
        gameOverPending = false;

        if (isGameOver && gameOver.Pick() is AudioClip clip)
        {
            Play(gameOver, 0f, clip);
            duckUntil = Time.unscaledTime + clip.length;
            return;
        }

        Play(ballLost);
    }

    private void Play(SoundEffect effect, float pitchOffset = 0f, AudioClip clip = null)
    {
        if (effect == null) return;
        if (clip == null) clip = effect.Pick();
        if (clip == null) return;
        if (!effect.TryConsume(Time.unscaledTime)) return;

        AudioSource source = TakeVoice(out int index);
        source.clip = clip;
        source.pitch = Mathf.Clamp(effect.RandomPitch() + pitchOffset, 0.1f, 3f);
        source.volume = effect.volume * effectsVolume * masterVolume;
        source.Play();
        voiceStart[index] = Time.unscaledTime;
    }

    // A free voice if there is one; otherwise steal the one that has been playing longest.
    private AudioSource TakeVoice(out int index)
    {
        index = 0;
        for (int i = 0; i < pool.Length; i++)
        {
            if (!pool[i].isPlaying)
            {
                index = i;
                return pool[i];
            }
            if (voiceStart[i] < voiceStart[index]) index = i;
        }
        return pool[index];
    }

    private void Update()
    {
        // Picks up a clip dropped in during Play mode, too.
        if (musicSource.clip != music)
        {
            musicSource.clip = music;
            musicFade = 0f;
            if (music != null) musicSource.Play();
            else musicSource.Stop();
        }

        float dt = Time.unscaledDeltaTime;
        musicFade = musicFadeIn > 0f ? Mathf.MoveTowards(musicFade, 1f, dt / musicFadeIn) : 1f;

        float duckTarget = Time.unscaledTime < duckUntil ? gameOverMusicDuck : 1f;
        duck = Mathf.MoveTowards(duck, duckTarget, dt * 3f);

        musicSource.volume = musicVolume * masterVolume * musicFade * duck;
    }
}
