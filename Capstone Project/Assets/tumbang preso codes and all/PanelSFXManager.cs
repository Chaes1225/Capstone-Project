using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class PanelSFXManager : MonoBehaviour
{
    [System.Serializable]
    public class PanelSoundEntry
    {
        [Tooltip("I-drag dito ang UI Panel (hal. WinPanel, LosePanel, 2PWinPanel).")]
        public GameObject panel;

        [Tooltip("I-drag dito ang SFX para sa panel sa kaliwa.")]
        public AudioClip sfx;

        [HideInInspector]
        public bool wasActive;
    }

    [Header("Panel & SFX List (Kaliwa: Panel | Kanan: SFX)")]
    public List<PanelSoundEntry> panelSounds = new List<PanelSoundEntry>();

    [Header("Audio Settings")]
    [Range(0f, 1f)]
    public float volume = 1f;
    [Tooltip("Tutunog pa rin kahit naka-pause ang laro (Time.timeScale = 0).")]
    public bool ignoreListenerPause = true;
    [Tooltip("Optional: Pwede mag-drag ng AudioSource, o hayaang blangko para kusang gumawa.")]
    public AudioSource audioSource;

    void Awake()
    {
        EnsureAudioSource();
    }

    void Start()
    {
        // I-record muna ang initial state ng mga panel para hindi sabay-sabay tumunog sa pag-load ng scene
        for (int i = 0; i < panelSounds.Count; i++)
        {
            if (panelSounds[i] != null && panelSounds[i].panel != null)
            {
                panelSounds[i].wasActive = panelSounds[i].panel.activeInHierarchy;
            }
        }
    }

    void LateUpdate()
    {
        for (int i = 0; i < panelSounds.Count; i++)
        {
            PanelSoundEntry entry = panelSounds[i];
            if (entry == null || entry.panel == null) continue;

            bool isNowActive = entry.panel.activeInHierarchy;

            // Kapag kakabukas lang ng panel (mula inactive -> active), patugtugin ang katabing SFX
            if (isNowActive && !entry.wasActive)
            {
                PlayClip(entry.sfx);
            }

            entry.wasActive = isNowActive;
        }
    }

    public void PlayClip(AudioClip clip)
    {
        if (clip == null) return;

        EnsureAudioSource();
        audioSource.PlayOneShot(clip, volume);
    }

    void EnsureAudioSource()
    {
        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null)
                audioSource = gameObject.AddComponent<AudioSource>();
        }

        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;
        audioSource.ignoreListenerPause = ignoreListenerPause;
    }
}

#if UNITY_EDITOR
[CustomPropertyDrawer(typeof(PanelSFXManager.PanelSoundEntry))]
public class PanelSoundEntryDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        position = EditorGUI.PrefixLabel(position, GUIUtility.GetControlID(FocusType.Passive), label);

        int savedIndent = EditorGUI.indentLevel;
        EditorGUI.indentLevel = 0;

        float spacing = 6f;
        float halfWidth = (position.width - spacing) * 0.5f;

        Rect panelRect = new Rect(position.x, position.y, halfWidth, position.height);
        Rect sfxRect = new Rect(position.x + halfWidth + spacing, position.y, halfWidth, position.height);

        EditorGUI.PropertyField(panelRect, property.FindPropertyRelative("panel"), GUIContent.none);
        EditorGUI.PropertyField(sfxRect, property.FindPropertyRelative("sfx"), GUIContent.none);

        EditorGUI.indentLevel = savedIndent;
        EditorGUI.EndProperty();
    }
}
#endif