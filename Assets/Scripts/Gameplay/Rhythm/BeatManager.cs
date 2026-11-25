using System.Collections.Generic;
using UnityEngine;

public enum BeatGrade { Perfect, Good, Miss }

[DefaultExecutionOrder(-100)]
public class BeatManager : MonoBehaviour
{
    public static BeatManager instance;

    [Header("Tempo")]
    public float bpm = 120f;

    [Header("Music")]
    public AudioSource musicSource;
    public float songOffsetSeconds = 0f;

    [Header("Live Readout")]
    public float songPositionInSeconds;
    public float songPositionInBeats;

    [Header("Offset Calibration (Enter = tap, [ ] = nudge)")]
    public KeyCode testTapKey = KeyCode.Return;
    [SerializeField] private KeyCode offsetDownKey = KeyCode.LeftBracket;
    [SerializeField] private KeyCode offsetUpKey = KeyCode.RightBracket;
    [SerializeField] private int calibrationTaps = 8;
    public BeatGrade lastTestGrade;
    public float lastTestOffset;

    [Header("Calibration Tap Window (fraction of a beat)")]
    [SerializeField] private float perfectWindow = 0.2f;
    [SerializeField] private float goodWindow = 0.45f;

    private float virtualStartTime;
    private float lastMusicTime;
    private float lastRawMusicTime;
    private int musicLoopCount;
    private bool hasMusicPosition;
    private readonly List<float> tapErrors = new List<float>();

    public float BeatDuration => 60f / bpm;

    void Awake()
    {
        instance = this;
    }

    void Start()
    {
        StartBeatClock();
    }

    public void StartBeatClock()
    {
        if (HasMusic) musicSource.Play();
        else virtualStartTime = Time.time;
    }

    bool HasMusic => musicSource != null && musicSource.clip != null;

    void Update()
    {
        // Keep the beat clock frozen while the audio is paused.
        if (PauseMenu.IsPaused) return;

        songPositionInSeconds = HasMusic ? ReadMusicClock() : Time.time - virtualStartTime - songOffsetSeconds;
        songPositionInBeats = songPositionInSeconds / BeatDuration;

        if (!BossMashManager.IsMashActive) HandleCalibrationKeys();
    }

    float ReadMusicClock()
    {
        if (musicSource.isPlaying)
        {
            // Use the audio sample cursor as the single source of truth. Integrating
            // frame time and smoothing it separately can make chart timing drift.
            float sampleTime = musicSource.timeSamples / (float)musicSource.clip.frequency;
            if (sampleTime + 1f < lastMusicTime) musicLoopCount++;
            lastMusicTime = sampleTime;
            lastRawMusicTime = sampleTime + musicLoopCount * musicSource.clip.length;
            hasMusicPosition = true;
        }
        else if (!hasMusicPosition)
        {
            lastRawMusicTime = musicSource.timeSamples / (float)musicSource.clip.frequency;
        }

        return lastRawMusicTime - songOffsetSeconds;
    }

    void HandleCalibrationKeys()
    {
        if (Input.GetKeyDown(testTapKey)) RecordCalibrationTap();

        bool down = Input.GetKeyDown(offsetDownKey);
        bool up = Input.GetKeyDown(offsetUpKey);
        if (down || up)
        {
            songOffsetSeconds += up ? 0.01f : -0.01f;
            tapErrors.Clear();
            Debug.Log($"[BeatManager] Song Offset Seconds = {songOffsetSeconds:F3}");
        }
    }

    void RecordCalibrationTap()
    {
        lastTestOffset = GetBeatOffset();
        lastTestGrade = GradeOffset(lastTestOffset);

        float errorSeconds = (songPositionInBeats - Mathf.Round(songPositionInBeats)) * BeatDuration;
        tapErrors.Add(errorSeconds);
        if (tapErrors.Count > calibrationTaps) tapErrors.RemoveAt(0);

        float avg = 0f;
        foreach (var e in tapErrors) avg += e;
        avg /= tapErrors.Count;

        Debug.Log($"[BeatManager] {lastTestGrade}  error {errorSeconds * 1000f:+0;-0} ms | avg of {tapErrors.Count} {avg * 1000f:+0;-0} ms " +
                  $"-> suggested Song Offset Seconds = {songOffsetSeconds + avg:F3} (current {songOffsetSeconds:F3})");
    }

    float GetBeatOffset()
    {
        float fractional = songPositionInBeats - Mathf.Floor(songPositionInBeats);
        return Mathf.Min(fractional, 1f - fractional);
    }

    BeatGrade GradeOffset(float offset)
    {
        if (offset <= perfectWindow) return BeatGrade.Perfect;
        if (offset <= goodWindow) return BeatGrade.Good;
        return BeatGrade.Miss;
    }
}
