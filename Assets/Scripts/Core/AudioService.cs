using UnityEngine;

/// <summary>
/// Small 3D audio pool so gun shots, footsteps and impacts do not need one AudioSource each.
/// Created lazily, no scene wiring required.
/// </summary>
public class AudioService : MonoBehaviour
{
    public static AudioService Instance { get; private set; }

    [SerializeField] int poolSize = 12;
    AudioSource[] _sources;
    int _next;

    public static AudioService Ensure()
    {
        if (Instance != null) return Instance;
        var go = new GameObject("~AudioService");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<AudioService>();
        return Instance;
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        _sources = new AudioSource[poolSize];
        for (int i = 0; i < poolSize; i++)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.spatialBlend = 0.85f;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 2f;
            s.maxDistance = 60f;
            _sources[i] = s;
        }
    }

    public void PlayAt(AudioClip clip, Vector3 position, float volume = 1f, float pitchJitter = 0.06f)
    {
        if (clip == null || _sources == null || _sources.Length == 0) return;
        var s = _sources[_next];
        _next = (_next + 1) % _sources.Length;
        s.transform.position = position;
        s.clip = clip;
        s.volume = volume;
        s.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
        s.Play();
    }

    public void Play2D(AudioClip clip, float volume = 1f)
    {
        if (clip == null || _sources == null || _sources.Length == 0) return;
        var s = _sources[_next];
        _next = (_next + 1) % _sources.Length;
        s.transform.position = Vector3.zero;
        s.spatialBlend = 0f;
        s.clip = clip;
        s.volume = volume;
        s.pitch = 1f + Random.Range(-0.04f, 0.04f);
        s.Play();
        s.spatialBlend = 0.85f;
    }
}
