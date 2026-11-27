using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;

/// <summary>
/// Runs the whole game: loads the song, analyses it, builds the level, runs the countdown,
/// moves the jet along the track using the audio clock, judges tiles / tunnels, handles score, boost, crash.
/// </summary>
public class GameManager : MonoBehaviour
{
    public enum GameState { Idle, Loading, Countdown, Playing, Dead, Finished }
    public enum Difficulty { Easy, Normal, Hard }

    [Header("References")]
    public JetController jet;
    public ChaseCamera chaseCamera;
    public TrackSpawner spawner;
    public AudioSource music;

    [Header("HUD (all optional)")]
    public Text scoreText;
    public Text comboText;
    public Text hitsText;
    public Text statusText;

    [Header("Song  (priority: Song Path > Test Clip > StreamingAssets file)")]
    [Tooltip("Absolute path of an mp3/wav/ogg on disk. Leave empty to use Test Clip or StreamingAssets.")]
    public string songPath = "";
    public AudioClip testClip;
    [Tooltip("File inside Assets/StreamingAssets, e.g. song.mp3")]
    public string streamingAssetsFile = "song.mp3";
    public bool autoStart = true;

    [Header("Level")]
    public Difficulty difficulty = Difficulty.Normal;
    public LevelSettings level = new LevelSettings();
    [Tooltip("Seconds. If you hear the beat AFTER passing the tile use a negative value, if BEFORE use a positive one.")]
    public float timingOffset = 0f;

    [Header("Scoring and boost")]
    public int pointsPerTile = 100;
    public int pointsPerLongTile = 300;
    public float boostDuration = 3f;
    public float boostScoreMultiplier = 2f;   // set to 1 to disable the score bonus

    [Header("Effects / hooks")]
    public GameObject explosionPrefab;
    public UnityEvent onTileHit, onTileMiss, onBoostStart, onCrash, onFinish;

    public GameState CurrentState { get; private set; } = GameState.Idle;
    public float BoostAmount { get; private set; }   // 0..1, read by the camera
    public float SongTime { get; private set; }      // seconds into the song (negative during countdown)

    CameraShake cameraShake;
    JetContrails contrails;

    SongAnalysis analysis;
    AudioClip clip;
    int seed;
    List<TrackObject> tiles = new List<TrackObject>();
    List<TrackObject> tunnels = new List<TrackObject>();
    int tileIdx, tunnelIdx;
    double songStartDsp;
    float boostTimer, statusClearAt;
    int score, combo, bestCombo, hits, judged;

    void Start()
    {
        // find anything that was not wired in the inspector, so the scene works either way
        if (jet == null) jet = FindAnyObjectByType<JetController>();
        if (spawner == null) spawner = FindAnyObjectByType<TrackSpawner>();
        if (chaseCamera == null) chaseCamera = FindAnyObjectByType<ChaseCamera>();

        if (music == null) music = GetComponent<AudioSource>();
        if (music == null) music = gameObject.AddComponent<AudioSource>();

        if (jet == null || spawner == null)
        {
            Debug.LogError("[GameManager] No JetController or TrackSpawner found in the scene.");
            enabled = false;
            return;
        }

        if (scoreText == null || statusText == null) SynthwaveHud.Build(this);

        // wire the juice: boost contrails on the jet, camera shake on the camera
        ContrailsSetup();
        ShakeSetup();

        music.playOnAwake = false;
        music.loop = false;
        music.spatialBlend = 0f;   // 2D: the music never gets quieter as the jet flies away

        if (autoStart) StartCoroutine(LoadAndStart());
    }

    void ContrailsSetup()
    {
        if (jet == null) return;
        contrails = jet.GetComponent<JetContrails>();
        if (contrails == null) contrails = jet.gameObject.AddComponent<JetContrails>();
        contrails.Init(spawner != null ? spawner.effect : null, jet, this);
    }

    void ShakeSetup()
    {
        if (chaseCamera == null) return;
        cameraShake = chaseCamera.GetComponent<CameraShake>();
        if (cameraShake == null) cameraShake = chaseCamera.gameObject.AddComponent<CameraShake>();
        cameraShake.Init(spawner != null ? spawner.effect : null, this);
    }

    /// <summary>Call this from a button / file browser to play a specific file.</summary>
    public void PlayFromPath(string path)
    {
        songPath = path;
        analysis = null;
        StopAllCoroutines();
        music.Stop();
        StartCoroutine(LoadAndStart());
    }

    // ------------------------------------------------------------ loading
    IEnumerator LoadAndStart()
    {
        CurrentState = GameState.Loading;
        Status("LOADING SONG...");

        AudioClip loaded = null;
        if (!string.IsNullOrEmpty(songPath))
            yield return SongLoader.Load(songPath, c => loaded = c);
        else if (testClip != null)
            loaded = testClip;
        else
            yield return SongLoader.Load(Path.Combine(Application.streamingAssetsPath, streamingAssetsFile), c => loaded = c);

        if (loaded == null)
        {
            Status("COULD NOT LOAD THE SONG\nPut song.mp3 in Assets/StreamingAssets\nor assign Test Clip in the GameManager");
            yield break;
        }

        Status("ANALYZING MUSIC...");
        yield return null;

        if (loaded.loadState != AudioDataLoadState.Loaded)
        {
            loaded.LoadAudioData();
            while (loaded.loadState == AudioDataLoadState.Loading) yield return null;
        }

        int channels = loaded.channels;
        int freq = loaded.frequency;
        float dur = loaded.length;
        float[] data = new float[loaded.samples * channels];
        if (!loaded.GetData(data, 0))
        {
            Status("COULD NOT READ THE AUDIO DATA\n(set the clip to Decompress On Load)");
            yield break;
        }

        BeatAnalyzer.Settings settings = MakeAnalyzerSettings();
        Task<SongAnalysis> task = Task.Run(() => BeatAnalyzer.Analyze(data, channels, freq, dur, settings));
        while (!task.IsCompleted) yield return null;
        if (task.IsFaulted)
        {
            Debug.LogException(task.Exception);
            Status("ANALYSIS FAILED (see Console)");
            yield break;
        }

        analysis = task.Result;
        clip = loaded;
        seed = loaded.samples ^ (int)(loaded.length * 1000f);
        music.clip = clip;

        Debug.Log($"[GameManager] {analysis.onsets.Count} beats, {analysis.tunnels.Count} tunnels in {dur:0}s");

        if (analysis.onsets.Count < 8)
        {
            Status("NOT ENOUGH BEATS FOUND\nTry a song with a clear kick drum,\nor set Difficulty to Hard");
            yield break;
        }

        BuildLevel();
        StartRun();
    }

    BeatAnalyzer.Settings MakeAnalyzerSettings()
    {
        var s = new BeatAnalyzer.Settings();
        switch (difficulty)
        {
            case Difficulty.Easy: s.minOnsetGap = 0.42f; s.sensitivity = 1.50f; break;
            case Difficulty.Normal: s.minOnsetGap = 0.30f; s.sensitivity = 1.30f; break;
            case Difficulty.Hard: s.minOnsetGap = 0.20f; s.sensitivity = 1.15f; break;
        }
        return s;
    }

    // ------------------------------------------------------------ level
    void BuildLevel()
    {
        TrackPath path;
        List<TrackObject> objects;
        TrackGenerator.Build(analysis, level, seed, out path, out objects);

        tiles = new List<TrackObject>();
        tunnels = new List<TrackObject>();
        foreach (TrackObject o in objects)
        {
            if (o.type == TrackObjectType.Tunnel) tunnels.Add(o);
            else tiles.Add(o);
        }

        tileIdx = 0;
        tunnelIdx = 0;
        score = combo = bestCombo = hits = judged = 0;
        boostTimer = 0f;
        BoostAmount = 0f;

        jet.Init(path, level);
        jet.SetVisible(true);
        spawner.Initialize(path, objects, level, seed);
        if (chaseCamera != null) chaseCamera.Snap();
        RefreshHud();
        Status("");
    }

    void StartRun()
    {
        music.Stop();
        songStartDsp = AudioSettings.dspTime + level.leadInSeconds;
        music.PlayScheduled(songStartDsp);
        CurrentState = GameState.Countdown;
    }

    void Restart()
    {
        StopAllCoroutines();
        music.Stop();
        if (analysis == null) { StartCoroutine(LoadAndStart()); return; }
        BuildLevel();
        StartRun();
    }

    // ------------------------------------------------------------ main loop
    void Update()
    {
        float dt = Time.deltaTime;

        if (boostTimer > 0f) boostTimer -= dt;
        BoostAmount = Mathf.MoveTowards(BoostAmount, boostTimer > 0f ? 1f : 0f, dt * 4f);

        if ((CurrentState == GameState.Dead || CurrentState == GameState.Finished) && GameInput.RestartPressed())
        {
            Restart();
            return;
        }
        if (CurrentState != GameState.Countdown && CurrentState != GameState.Playing) return;

        // The audio clock drives everything, so the jet can never drift away from the music.
        SongTime = (float)(AudioSettings.dspTime - songStartDsp) + timingOffset;
        float progress = Mathf.Max(0f, (SongTime + level.leadInSeconds) * level.speed);

        jet.Tick(progress, dt, true);
        spawner.Tick(progress);
        Judge(progress);
        if (CurrentState == GameState.Dead) return;

        if (CurrentState == GameState.Countdown)
        {
            if (SongTime >= 0f)
            {
                CurrentState = GameState.Playing;
                Status("GO!");
                statusClearAt = Time.time + 0.8f;
            }
            else
            {
                Status(Mathf.CeilToInt(-SongTime).ToString());
            }
        }
        else if (statusClearAt > 0f && Time.time >= statusClearAt)
        {
            statusClearAt = 0f;
            Status("");
        }

        if (SongTime > analysis.duration + 1.5f) Finish();
    }

    // ------------------------------------------------------------ judging
    bool Inside(TrackObject t)
    {
        Vector2 o = jet.offset;
        return Mathf.Abs(o.x - t.center.x) <= t.halfSize.x + level.hitPadding &&
               Mathf.Abs(o.y - t.center.y) <= t.halfSize.y + level.hitPadding;
    }

    bool InsideTunnel(TrackObject t)
    {
        Vector2 o = jet.offset;
        return Mathf.Abs(o.x - t.center.x) + level.jetRadius <= t.halfSize.x &&
               Mathf.Abs(o.y - t.center.y) + level.jetRadius <= t.halfSize.y;
    }

    void Judge(float p)
    {
        while (tileIdx < tiles.Count)
        {
            TrackObject t = tiles[tileIdx];
            if (p < t.startDist) break;

            if (t.type == TrackObjectType.Tile)
            {
                if (Inside(t)) RegisterHit(t, pointsPerTile); else RegisterMiss(t);
                tileIdx++;
                continue;
            }

            // ---- long tile: enter it, then stay inside until it ends ----
            if (t.state == ObjectState.Pending)
            {
                if (!Inside(t))
                {
                    RegisterMiss(t);
                    tileIdx++;
                    continue;
                }

                // flight through the pipe starts here: first points on entry,
                // the long-tile bonus + boost are only given if the hold is completed
                t.state = ObjectState.Active;
                hits++;
                judged++;
                combo++;
                if (combo > bestCombo) bestCombo = combo;
                score += Mathf.RoundToInt(pointsPerTile * CurrentMultiplier());
                spawner.MarkHit(t);
                onTileHit.Invoke();
                RefreshHud();
            }

            if (!Inside(t))
            {
                // hold broken halfway through
                t.state = ObjectState.Missed;
                judged++;
                combo = 0;
                spawner.MarkMiss(t);
                onTileMiss.Invoke();
                RefreshHud();
                tileIdx++;
                continue;
            }

            if (p >= t.endDist)
            {
                t.state = ObjectState.Hit;
                score += Mathf.RoundToInt(pointsPerLongTile * CurrentMultiplier());
                StartBoost();
                RefreshHud();
                tileIdx++;
                continue;
            }

            break;   // still holding the long tile
        }

        // ---- tunnels: touching a wall is instant death ----
        while (tunnelIdx < tunnels.Count && p > tunnels[tunnelIdx].endDist) tunnelIdx++;
        if (tunnelIdx < tunnels.Count)
        {
            TrackObject tn = tunnels[tunnelIdx];
            if (p >= tn.startDist && p <= tn.endDist && !InsideTunnel(tn)) Die();
        }
    }

    float CurrentMultiplier() { return boostTimer > 0f ? boostScoreMultiplier : 1f; }

    void RegisterHit(TrackObject t, int points)
    {
        t.state = ObjectState.Hit;
        hits++;
        judged++;
        combo++;
        if (combo > bestCombo) bestCombo = combo;
        score += Mathf.RoundToInt(points * CurrentMultiplier());
        spawner.MarkHit(t);
        onTileHit.Invoke();
        RefreshHud();
    }

    void RegisterMiss(TrackObject t)
    {
        t.state = ObjectState.Missed;
        judged++;
        combo = 0;
        spawner.MarkMiss(t);
        onTileMiss.Invoke();
        RefreshHud();
    }

    void StartBoost()
    {
        boostTimer = boostDuration;
        onBoostStart.Invoke();
    }

    // ------------------------------------------------------------ end states
    void Die()
    {
        CurrentState = GameState.Dead;
        music.Stop();
        boostTimer = 0f;
        jet.SetVisible(false);
        if (explosionPrefab != null) Instantiate(explosionPrefab, jet.transform.position, Quaternion.identity);
        onCrash.Invoke();
        Status($"CRASHED!\nScore {score:N0}\nHits {hits}/{tiles.Count}\n\nPress R to retry");
    }

    void Finish()
    {
        CurrentState = GameState.Finished;
        onFinish.Invoke();
        float pct = tiles.Count > 0 ? 100f * hits / tiles.Count : 0f;
        Status($"FINISHED!\nScore {score:N0}\nHits {hits}/{tiles.Count} ({pct:0}%)\nBest combo {bestCombo}\n\nPress R to play again");
    }

    // ------------------------------------------------------------ HUD
    void RefreshHud()
    {
        if (scoreText != null) scoreText.text = "SCORE " + score.ToString("N0");
        if (comboText != null) comboText.text = combo > 1 ? "x" + combo : "";
        if (hitsText != null) hitsText.text = "HITS " + hits + "/" + judged;
    }

    void Status(string msg)
    {
        if (statusText != null) statusText.text = msg;
    }
}
