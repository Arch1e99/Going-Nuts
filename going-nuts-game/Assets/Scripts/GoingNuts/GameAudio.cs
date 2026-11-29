using System.Collections;
using UnityEngine;

// Going Nuts: background music (crossfading playlist) and sound effects hooked to game events.
// Put one in the scene (menu Going Nuts > Подключить звуки does it for you).
public class GameAudio : MonoBehaviour
{
    [Header("Музыка")]
    public AudioClip[] musicTracks;
    [Range(0f, 1f)] public float musicVolume = 0.45f;
    public float crossfadeTime = 3f;
    public bool shuffle = false;

    [Header("Звуки")]
    public AudioClip jump;
    public AudioClip coin;
    public AudioClip item;
    public AudioClip achievement;
    [Tooltip("Смерть от урона или от падения с большой высоты на платформу")]
    public AudioClip death;
    [Tooltip("Падение в пропасть (под остров)")]
    public AudioClip defeat;
    [Tooltip("Зацикленный звук ветра для восходящих потоков (вихрей)")]
    public AudioClip windLoop;
    [Range(0f, 1f)] public float windVolume = 0.25f;
    [Range(0f, 1f)] public float sfxVolume = 0.8f;
    [Range(0f, 1f)] public float jumpVolume = 0.5f;

    [Header("Ссылки (найдутся сами)")]
    public PlayerController player;
    public PlayerHealth playerHealth;

    private AudioSource[] _music;
    private AudioSource _sfx;
    private int _current;
    private int _trackIndex = -1;
    private float _musicDuck = 1f;
    private float _duckTarget = 1f;
    private bool _fading;

    void Awake()
    {
        _music = new AudioSource[2];
        for (int i = 0; i < 2; i++)
        {
            _music[i] = gameObject.AddComponent<AudioSource>();
            _music[i].playOnAwake = false;
            _music[i].loop = false;
            _music[i].spatialBlend = 0f;
            _music[i].volume = 0f;
        }
        _sfx = gameObject.AddComponent<AudioSource>();
        _sfx.playOnAwake = false;
        _sfx.spatialBlend = 0f;

        if (player == null) player = FindFirstObjectByType<PlayerController>();
        if (playerHealth == null && player != null) playerHealth = player.GetComponent<PlayerHealth>();
    }

    void OnEnable()
    {
        if (player != null) player.Jumped += OnJumped;
        if (playerHealth != null)
        {
            playerHealth.Died += OnDied;
            playerHealth.Respawned += OnRespawned;
        }
        Pickup.Collected += OnPickup;
        Checkpoint.Activated += OnCheckpoint;
        SummitGoal.Reached += OnSummit;
        BouncyMushroom.Bounced += OnBounce;
    }

    void OnDisable()
    {
        if (player != null) player.Jumped -= OnJumped;
        if (playerHealth != null)
        {
            playerHealth.Died -= OnDied;
            playerHealth.Respawned -= OnRespawned;
        }
        Pickup.Collected -= OnPickup;
        Checkpoint.Activated -= OnCheckpoint;
        SummitGoal.Reached -= OnSummit;
        BouncyMushroom.Bounced -= OnBounce;
    }

    void Start()
    {
        if (windLoop != null)
            foreach (Updraft u in FindObjectsByType<Updraft>(FindObjectsSortMode.None)) u.SetWindLoop(windLoop, windVolume);
        if (musicTracks != null && musicTracks.Length > 0) StartCoroutine(PlayNext(1.5f));
    }

    void Update()
    {
        _musicDuck = Mathf.MoveTowards(_musicDuck, _duckTarget, Time.unscaledDeltaTime * 1.5f);

        if (_music == null || musicTracks == null || musicTracks.Length == 0) return;
        AudioSource cur = _music[_current];
        if (!_fading)
        {
            cur.volume = musicVolume * _musicDuck;
            // start the next track a bit before this one ends
            if (cur.clip != null && cur.isPlaying && cur.time >= cur.clip.length - crossfadeTime)
                StartCoroutine(PlayNext(crossfadeTime));
            else if (cur.clip != null && !cur.isPlaying && Application.isFocused)
                StartCoroutine(PlayNext(crossfadeTime));
        }
    }

    private IEnumerator PlayNext(float fade)
    {
        _fading = true;
        if (shuffle && musicTracks.Length > 1)
        {
            int next;
            do { next = Random.Range(0, musicTracks.Length); } while (next == _trackIndex);
            _trackIndex = next;
        }
        else
        {
            _trackIndex = (_trackIndex + 1) % musicTracks.Length;
        }

        AudioSource from = _music[_current];
        _current = 1 - _current;
        AudioSource to = _music[_current];
        to.clip = musicTracks[_trackIndex];
        to.time = 0f;
        to.volume = 0f;
        if (to.clip != null) to.Play();

        float startFrom = from.volume;
        float t = 0f;
        while (t < fade)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / fade);
            to.volume = musicVolume * _musicDuck * k;
            from.volume = startFrom * (1f - k);
            yield return null;
        }
        from.Stop();
        from.volume = 0f;
        _fading = false;
    }

    // ---------- events ----------

    private void OnJumped() { Play(jump, jumpVolume, Random.Range(0.95f, 1.08f)); }

    private void OnBounce(BouncyMushroom m) { Play(jump, Mathf.Min(1f, jumpVolume * 1.6f), 0.7f); }

    private void OnPickup(Pickup p)
    {
        if (p is Coin || p is AcornPickup) Play(coin, sfxVolume, Random.Range(0.97f, 1.06f));
        else Play(item != null ? item : coin, sfxVolume, 1f);
    }

    private void OnCheckpoint(Checkpoint c) { Play(achievement, sfxVolume, 1f); }

    private void OnSummit() { Play(achievement, 1f, 0.9f); }

    private void OnDied()
    {
        _duckTarget = 0.25f;
        bool fellIntoAbyss = playerHealth != null && playerHealth.transform.position.y < playerHealth.fallDeathY + 1f;
        AudioClip clip = fellIntoAbyss ? (defeat != null ? defeat : death) : (death != null ? death : defeat);
        if (clip != null) Play(clip, sfxVolume, 1f);
        else Play(jump, jumpVolume, 0.5f);
    }

    private void OnRespawned() { _duckTarget = 1f; }

    public void Play(AudioClip clip, float volume, float pitch)
    {
        if (clip == null || _sfx == null) return;
        _sfx.pitch = pitch;
        _sfx.PlayOneShot(clip, volume);
    }
}
