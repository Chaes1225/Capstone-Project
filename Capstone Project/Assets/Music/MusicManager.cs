using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Background music for the whole game. Every scene gets its own track and it fades smoothly between scenes.
///
///   MainScene      -> gentle, welcoming melody
///   PLAZA HUB      -> cheerful, bouncy plaza tune
///   Tirador        -> lively carnival oom-pah
///   Tumbang Preso  -> playful, sneaky tune
///   Jolen Revised  -> folk-style tune
///
/// NO SETUP NEEDED: the music object is created automatically when the game starts and survives scene changes.
/// The tunes are composed by code (no audio files). To use your own music for a scene, put this script on an
/// object in the first scene (MainScene) and add an entry in "Scene Music": type the scene name and drag in a clip.
/// An entry with no clip keeps the built-in tune for that scene. Scenes that are not listed and not built in
/// keep playing whatever music is already on.
/// </summary>
public class MusicManager : MonoBehaviour
{
    [Serializable]
    public class SceneMusic
    {
        [Tooltip("Exact scene name, for example: Tirador")]
        public string sceneName;
        [Tooltip("Your own music for this scene. Empty = use the built-in tune.")]
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.35f;
    }

    public static MusicManager Instance { get; private set; }

    [Header("Music")]
    [Range(0f, 1f)] public float masterVolume = 1f;
    [Tooltip("Seconds to fade between two tracks.")]
    public float fadeSeconds = 1.5f;
    [Tooltip("Music volume while the game is paused (Time.timeScale = 0), as a share of normal.")]
    [Range(0f, 1f)] public float pausedVolume = 0.35f;
    [Tooltip("Per-scene overrides. Add one entry per scene you want your own music for.")]
    public SceneMusic[] sceneMusic;

    private const int SampleRate = 22050;
    private const int Bars = 8;
    private const int StepsPerBar = 8;

    private enum Style { Gentle, Bouncy, Carnival, Sneaky, Folk }
    private enum Inst { Pluck, Bass, Pad, Stab, Kick, Hat }

    private class TrackDef
    {
        public string key;
        public int bpm;
        public int tonic;           // MIDI note of the key
        public int[] scale;         // semitones of the scale
        public int[] chordOffset;   // chord roots, semitones above the tonic
        public bool[] chordMinor;
        public Style style;
        public int seed;
        public float volume;
    }

    private struct Note
    {
        public int start;
        public float dur;
        public float freq;
        public float amp;
        public Inst inst;
        public int salt;
    }

    private static readonly int[] Major = { 0, 2, 4, 5, 7, 9, 11 };
    private static readonly int[] Minor = { 0, 2, 3, 5, 7, 8, 10 };
    private static readonly int[] Mixo = { 0, 2, 4, 5, 7, 9, 10 };

    private static readonly Dictionary<string, TrackDef> Defaults = new Dictionary<string, TrackDef>
    {
        { "main", new TrackDef { key = "main", bpm = 84, tonic = 60, scale = Major, style = Style.Gentle, seed = 11, volume = 0.35f,
            chordOffset = new[] { 0, 9, 5, 7 }, chordMinor = new[] { false, true, false, false } } },
        { "hub", new TrackDef { key = "hub", bpm = 104, tonic = 55, scale = Major, style = Style.Bouncy, seed = 23, volume = 0.35f,
            chordOffset = new[] { 0, 9, 5, 7 }, chordMinor = new[] { false, true, false, false } } },
        { "tirador", new TrackDef { key = "tirador", bpm = 122, tonic = 53, scale = Major, style = Style.Carnival, seed = 37, volume = 0.32f,
            chordOffset = new[] { 0, 9, 5, 7 }, chordMinor = new[] { false, true, false, false } } },
        { "tumbang", new TrackDef { key = "tumbang", bpm = 112, tonic = 57, scale = Minor, style = Style.Sneaky, seed = 41, volume = 0.33f,
            chordOffset = new[] { 0, 8, 3, 10 }, chordMinor = new[] { true, false, false, false } } },
        { "jolen", new TrackDef { key = "jolen", bpm = 100, tonic = 50, scale = Mixo, style = Style.Folk, seed = 53, volume = 0.35f,
            chordOffset = new[] { 0, 10, 5, 0 }, chordMinor = new[] { false, false, false, false } } },
    };

    private AudioSource[] sources;
    private float[] level;        // fade level of each source, 0..1
    private float[] target;       // where the fade is heading
    private float[] trackVolume;  // volume of the track on each source
    private int current = -1;
    private string currentKey;
    private int requestId;
    private float pauseFactor = 1f;
    private readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

    // ---------- Startup ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        Ensure();
    }

    public static MusicManager Ensure()
    {
        if (Instance != null) return Instance;

        MusicManager existing = FindObjectOfType<MusicManager>();
        if (existing != null) return existing;

        GameObject host = new GameObject("MusicManager");
        return host.AddComponent<MusicManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            // A scene copy carries the clips you set in the Inspector: hand them to the one that is already playing.
            Instance.sceneMusic = sceneMusic;
            Instance.masterVolume = masterVolume;
            Instance.fadeSeconds = fadeSeconds;
            Instance.pausedVolume = pausedVolume;
            Instance.currentKey = null;
            Destroy(gameObject);
            Instance.PlayForScene(SceneManager.GetActiveScene().name);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        sources = new AudioSource[2];
        level = new float[2];
        target = new float[2];
        trackVolume = new float[2];
        for (int i = 0; i < 2; i++)
        {
            sources[i] = gameObject.AddComponent<AudioSource>();
            sources[i].playOnAwake = false;
            sources[i].loop = true;
            sources[i].spatialBlend = 0f;
            sources[i].volume = 0f;
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
        PlayForScene(SceneManager.GetActiveScene().name);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Additive) return;
        PlayForScene(scene.name);
    }

    // ---------- Public ----------

    /// <summary>Change the music volume from code, for example from a settings slider (0 to 1).</summary>
    public static void SetVolume(float value)
    {
        Ensure().masterVolume = Mathf.Clamp01(value);
    }

    // ---------- Choosing the track ----------

    private static string Normalize(string s)
    {
        return string.IsNullOrEmpty(s) ? "" : s.Replace(" ", "").Replace("_", "").ToLowerInvariant();
    }

    private static string DefaultKeyFor(string sceneName)
    {
        string n = Normalize(sceneName);
        if (n.Contains("plaza") || n.Contains("hub")) return "hub";
        if (n.Contains("tirador")) return "tirador";
        if (n.Contains("tumbang")) return "tumbang";
        if (n.Contains("jolen")) return "jolen";
        if (n.Contains("main")) return "main";
        return null;
    }

    private SceneMusic FindEntry(string sceneName)
    {
        if (sceneMusic == null) return null;
        string n = Normalize(sceneName);
        for (int i = 0; i < sceneMusic.Length; i++)
        {
            if (sceneMusic[i] != null && Normalize(sceneMusic[i].sceneName) == n) return sceneMusic[i];
        }
        return null;
    }

    private void PlayForScene(string sceneName)
    {
        SceneMusic entry = FindEntry(sceneName);

        if (entry != null && entry.clip != null)
        {
            string customKey = "custom:" + Normalize(sceneName);
            if (customKey == currentKey) return;
            currentKey = customKey;
            requestId++;
            CrossfadeTo(entry.clip, entry.volume);
            return;
        }

        string key = DefaultKeyFor(sceneName);
        if (key == null) return;              // unknown scene: keep whatever is playing
        if (key == currentKey) return;        // same tune as the last scene: do not restart it

        currentKey = key;
        TrackDef def = Defaults[key];
        float volume = entry != null ? entry.volume : def.volume;

        requestId++;
        int myRequest = requestId;

        AudioClip cached;
        if (cache.TryGetValue(key, out cached))
        {
            CrossfadeTo(cached, volume);
        }
        else
        {
            StartCoroutine(GenerateAndPlay(def, volume, myRequest));
        }
    }

    // ---------- Fading ----------

    private void CrossfadeTo(AudioClip clip, float volume)
    {
        int next = current < 0 ? 0 : (current + 1) % 2;

        for (int i = 0; i < 2; i++)
        {
            if (i != next) target[i] = 0f;
        }

        sources[next].Stop();
        sources[next].clip = clip;
        sources[next].loop = true;
        level[next] = 0f;
        target[next] = 1f;
        trackVolume[next] = volume;
        sources[next].volume = 0f;
        sources[next].Play();

        current = next;
    }

    private void Update()
    {
        if (sources == null) return;

        float dt = Time.unscaledDeltaTime;
        float fade = Mathf.Max(0.05f, fadeSeconds);

        bool paused = Time.timeScale <= 0.01f;
        pauseFactor = Mathf.MoveTowards(pauseFactor, paused ? pausedVolume : 1f, dt * 2f);

        for (int i = 0; i < 2; i++)
        {
            level[i] = Mathf.MoveTowards(level[i], target[i], dt / fade);
            sources[i].volume = level[i] * trackVolume[i] * masterVolume * pauseFactor;

            if (target[i] <= 0f && level[i] <= 0.001f && sources[i].isPlaying)
            {
                sources[i].Stop();
            }
        }
    }

    // ---------- Composing ----------

    private IEnumerator GenerateAndPlay(TrackDef def, float volume, int myRequest)
    {
        int stepSamples = Mathf.RoundToInt(SampleRate * 60f / def.bpm / 2f);
        int total = Bars * StepsPerBar * stepSamples;

        List<Note> notes = BuildNotes(def, stepSamples);
        float[] buffer = new float[total];

        for (int i = 0; i < notes.Count; i++)
        {
            RenderNote(buffer, total, notes[i]);
            if ((i + 1) % 4 == 0) yield return null;   // spread the work over frames so the game does not stutter
        }

        float peak = 0.0001f;
        for (int i = 0; i < total; i++) peak = Mathf.Max(peak, Mathf.Abs(buffer[i]));
        float gain = 0.85f / peak;
        for (int i = 0; i < total; i++) buffer[i] = Mathf.Clamp(buffer[i] * gain, -1f, 1f);

        AudioClip clip = AudioClip.Create("BGM " + def.key, total, 1, SampleRate, false);
        clip.SetData(buffer, 0);
        cache[def.key] = clip;

        // Only play if the player is still in a scene that wants this tune.
        if (myRequest == requestId) CrossfadeTo(clip, volume);
    }

    private static float MidiToFreq(int midi)
    {
        return 440f * Mathf.Pow(2f, (midi - 69) / 12f);
    }

    private static List<Note> BuildNotes(TrackDef d, int stepSamples)
    {
        List<Note> notes = new List<Note>();
        System.Random rng = new System.Random(d.seed);
        float stepSec = stepSamples / (float)SampleRate;
        int chordCount = d.chordOffset.Length;

        // Notes the melody can use: two octaves of the scale, starting one octave above the tonic.
        List<int> scaleNotes = new List<int>();
        for (int oct = 0; oct < 2; oct++)
            for (int s = 0; s < d.scale.Length; s++)
                scaleNotes.Add(d.tonic + 12 + oct * 12 + d.scale[s]);

        // Rhythm templates for the melody: (start step, length in steps)
        int[][] templates =
        {
            new[] { 0, 3, 3, 1, 4, 2, 6, 2 },
            new[] { 0, 2, 2, 2, 4, 4 },
            new[] { 0, 1, 1, 1, 2, 2, 4, 2, 6, 1, 7, 1 },
            new[] { 0, 4, 4, 2, 6, 2 },
            new[] { 2, 2, 4, 2, 6, 2 },
        };

        int[] allowed;
        switch (d.style)
        {
            case Style.Gentle: allowed = new[] { 1, 3, 3 }; break;
            case Style.Bouncy: allowed = new[] { 0, 2, 2 }; break;
            case Style.Carnival: allowed = new[] { 0, 2, 2, 4 }; break;
            case Style.Sneaky: allowed = new[] { 4, 2, 4, 0 }; break;
            default: allowed = new[] { 0, 1, 3 }; break;
        }

        int lastIdx = 2;

        for (int bar = 0; bar < Bars; bar++)
        {
            int ci = bar % chordCount;
            int chordRoot = d.tonic + d.chordOffset[ci];
            int third = d.chordMinor[ci] ? 3 : 4;
            int barStart = bar * StepsPerBar * stepSamples;

            int[] triad = { 0, third, 7 };

            // Pad: soft held chord
            if (d.style == Style.Gentle || d.style == Style.Sneaky || d.style == Style.Folk)
            {
                float padAmp = d.style == Style.Gentle ? 0.14f : 0.09f;
                for (int j = 0; j < 3; j++)
                    notes.Add(new Note { start = barStart, dur = StepsPerBar * stepSec, freq = MidiToFreq(chordRoot + triad[j]), amp = padAmp, inst = Inst.Pad });
            }

            int bassRoot = d.tonic - 12 + d.chordOffset[ci];
            int bassFifth = bassRoot + 7;

            // Bass and rhythm section
            switch (d.style)
            {
                case Style.Gentle:
                    AddBass(notes, barStart, stepSamples, stepSec, 0, 4, bassRoot, 0.45f);
                    AddBass(notes, barStart, stepSamples, stepSec, 4, 4, bassFifth, 0.4f);
                    break;
                case Style.Bouncy:
                    AddBass(notes, barStart, stepSamples, stepSec, 0, 2, bassRoot, 0.5f);
                    AddBass(notes, barStart, stepSamples, stepSec, 3, 1, bassRoot, 0.4f);
                    AddBass(notes, barStart, stepSamples, stepSec, 4, 2, bassFifth, 0.5f);
                    AddBass(notes, barStart, stepSamples, stepSec, 6, 1, bassRoot, 0.4f);
                    AddDrum(notes, barStart, stepSamples, 0, Inst.Kick, 0.55f);
                    AddDrum(notes, barStart, stepSamples, 4, Inst.Kick, 0.5f);
                    for (int s = 1; s < StepsPerBar; s += 2) AddDrum(notes, barStart, stepSamples, s, Inst.Hat, 0.16f);
                    break;
                case Style.Carnival:
                    AddBass(notes, barStart, stepSamples, stepSec, 0, 2, bassRoot, 0.55f);
                    AddBass(notes, barStart, stepSamples, stepSec, 4, 2, bassFifth, 0.5f);
                    AddStab(notes, barStart, stepSamples, stepSec, 2, chordRoot, triad);
                    AddStab(notes, barStart, stepSamples, stepSec, 6, chordRoot, triad);
                    AddDrum(notes, barStart, stepSamples, 0, Inst.Kick, 0.5f);
                    AddDrum(notes, barStart, stepSamples, 4, Inst.Kick, 0.45f);
                    AddDrum(notes, barStart, stepSamples, 2, Inst.Hat, 0.2f);
                    AddDrum(notes, barStart, stepSamples, 6, Inst.Hat, 0.2f);
                    break;
                case Style.Sneaky:
                    AddBass(notes, barStart, stepSamples, stepSec, 0, 1, bassRoot, 0.5f);
                    AddBass(notes, barStart, stepSamples, stepSec, 3, 1, bassRoot, 0.45f);
                    AddBass(notes, barStart, stepSamples, stepSec, 6, 1, bassFifth, 0.45f);
                    AddDrum(notes, barStart, stepSamples, 0, Inst.Kick, 0.45f);
                    AddDrum(notes, barStart, stepSamples, 3, Inst.Hat, 0.16f);
                    AddDrum(notes, barStart, stepSamples, 7, Inst.Hat, 0.16f);
                    break;
                default: // Folk
                    AddBass(notes, barStart, stepSamples, stepSec, 0, 3, bassRoot, 0.5f);
                    AddBass(notes, barStart, stepSamples, stepSec, 4, 3, bassFifth, 0.45f);
                    AddDrum(notes, barStart, stepSamples, 2, Inst.Hat, 0.14f);
                    AddDrum(notes, barStart, stepSamples, 6, Inst.Hat, 0.14f);
                    break;
            }

            // Melody
            int[] tpl = templates[allowed[rng.Next(allowed.Length)]];
            for (int k = 0; k < tpl.Length; k += 2)
            {
                int startStep = tpl[k];
                int lenSteps = tpl[k + 1];

                bool useChordTone = (k == 0) || rng.NextDouble() < 0.3;
                if (useChordTone)
                {
                    lastIdx = NearestChordTone(scaleNotes, lastIdx, chordRoot, triad, rng);
                }
                else
                {
                    int[] moves = { -2, -1, -1, 1, 1, 2 };
                    lastIdx = Mathf.Clamp(lastIdx + moves[rng.Next(moves.Length)], 0, scaleNotes.Count - 1);
                }

                // Very last note of the loop settles on the tonic so the loop point sounds natural.
                bool lastNote = bar == Bars - 1 && k == tpl.Length - 2;
                int midi = lastNote ? d.tonic + 12 : scaleNotes[lastIdx];

                notes.Add(new Note
                {
                    start = barStart + startStep * stepSamples,
                    dur = lenSteps * stepSec,
                    freq = MidiToFreq(midi),
                    amp = 0.5f,
                    inst = Inst.Pluck,
                });
            }
        }

        return notes;
    }

    private static int NearestChordTone(List<int> scaleNotes, int from, int chordRoot, int[] triad, System.Random rng)
    {
        List<int> candidates = new List<int>();
        for (int i = Mathf.Max(0, from - 3); i <= Mathf.Min(scaleNotes.Count - 1, from + 3); i++)
        {
            int pc = ((scaleNotes[i] - chordRoot) % 12 + 12) % 12;
            if (pc == triad[0] || pc == triad[1] || pc == triad[2]) candidates.Add(i);
        }
        if (candidates.Count == 0) return from;
        return candidates[rng.Next(candidates.Count)];
    }

    private static void AddBass(List<Note> notes, int barStart, int stepSamples, float stepSec, int step, int lenSteps, int midi, float amp)
    {
        notes.Add(new Note
        {
            start = barStart + step * stepSamples,
            dur = lenSteps * stepSec * 0.9f,
            freq = MidiToFreq(midi),
            amp = amp,
            inst = Inst.Bass,
        });
    }

    private static void AddStab(List<Note> notes, int barStart, int stepSamples, float stepSec, int step, int chordRoot, int[] triad)
    {
        for (int j = 0; j < 3; j++)
        {
            notes.Add(new Note
            {
                start = barStart + step * stepSamples,
                dur = stepSec,
                freq = MidiToFreq(chordRoot + triad[j]),
                amp = 0.17f,
                inst = Inst.Stab,
            });
        }
    }

    private static void AddDrum(List<Note> notes, int barStart, int stepSamples, int step, Inst inst, float amp)
    {
        notes.Add(new Note
        {
            start = barStart + step * stepSamples,
            dur = 0.1f,
            freq = 0f,
            amp = amp,
            inst = inst,
            salt = barStart + step * 31,
        });
    }

    private static float Noise(int n)
    {
        n = (n << 13) ^ n;
        return 1f - ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 1073741824f;
    }

    private static void RenderNote(float[] buffer, int total, Note n)
    {
        float tail;
        switch (n.inst)
        {
            case Inst.Pluck: tail = 1.2f; break;
            case Inst.Bass: tail = 0.15f; break;
            case Inst.Pad: tail = 0.6f; break;
            case Inst.Stab: tail = 0.35f; break;
            case Inst.Kick: tail = 0.3f; break;
            default: tail = 0.1f; break;
        }

        int length = Mathf.CeilToInt((n.dur + tail) * SampleRate);
        float w = 2f * Mathf.PI * n.freq;

        for (int k = 0; k < length; k++)
        {
            float t = k / (float)SampleRate;
            float s;

            switch (n.inst)
            {
                case Inst.Pluck:
                    {
                        float env = Mathf.Min(1f, t / 0.003f) * Mathf.Exp(-t * 5.5f);
                        s = (Mathf.Sin(w * t) + 0.3f * Mathf.Sin(2f * w * t) * Mathf.Exp(-t * 4f) + 0.1f * Mathf.Sin(4f * w * t) * Mathf.Exp(-t * 9f)) * env;
                        break;
                    }
                case Inst.Bass:
                    {
                        float env = Mathf.Min(1f, t / 0.006f) * Mathf.Exp(-t * 2.2f);
                        if (t > n.dur) env *= Mathf.Exp(-(t - n.dur) * 30f);
                        s = (Mathf.Sin(w * t) + 0.3f * Mathf.Sin(2f * w * t)) * env;
                        break;
                    }
                case Inst.Pad:
                    {
                        float env = Mathf.Min(1f, t / 0.25f);
                        if (t > n.dur) env *= Mathf.Exp(-(t - n.dur) * 6f);
                        s = (Mathf.Sin(w * t) + 0.5f * Mathf.Sin(w * 1.004f * t)) * 0.5f * env;
                        break;
                    }
                case Inst.Stab:
                    {
                        float env = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * 12f);
                        s = (Mathf.Sin(w * t) + 0.5f * Mathf.Sin(2f * w * t) + 0.25f * Mathf.Sin(3f * w * t)) * env;
                        break;
                    }
                case Inst.Kick:
                    {
                        float phase = 2f * Mathf.PI * (50f * t + (100f / 30f) * (1f - Mathf.Exp(-30f * t)));
                        s = Mathf.Sin(phase) * Mathf.Exp(-t * 14f);
                        break;
                    }
                default: // Hat
                    {
                        s = (Noise(k + n.salt) - Noise(k - 1 + n.salt)) * 0.5f * Mathf.Exp(-t * 70f);
                        break;
                    }
            }

            int index = (n.start + k) % total;   // wraps around, so the loop has no gap or click
            buffer[index] += s * n.amp;
        }
    }
}