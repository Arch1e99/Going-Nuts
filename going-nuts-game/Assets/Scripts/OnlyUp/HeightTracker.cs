using UnityEngine;

[RequireComponent(typeof(PlayerController), typeof(PlayerHealth))]
public class HeightTracker : MonoBehaviour
{
    public float groundLevel = 0f;
    public float summitHeight = 100f;

    [Header("Upadek")]
    public float safeFallHeight = 9f;
    public float metersPerDamage = 6f;
    public float bigFallHeight = 20f;

    [Header("HUD")]
    public bool showHud = true;

    public float CurrentHeight => transform.position.y - groundLevel;
    public float MaxHeight { get; private set; }
    public string CurrentZone { get; private set; } = "Start";
    public bool Finished { get; private set; }
    public float ElapsedTime => (Finished ? _finishTime : Time.time) - _startTime;

    private PlayerController _controller;
    private PlayerHealth _health;
    private float _startTime;
    private float _finishTime;
    private float _peakY;
    private bool _wasGrounded = true;
    private GUIStyle _bigStyle;
    private Texture2D _barTexture;

    void Awake()
    {
        _controller = GetComponent<PlayerController>();
        _health = GetComponent<PlayerHealth>();
    }

    void OnEnable()
    {
        _health.Respawned += ResetFall;
    }

    void OnDisable()
    {
        _health.Respawned -= ResetFall;
    }

    void Start()
    {
        _startTime = Time.time;
        _peakY = transform.position.y;
    }

    void Update()
    {
        if (_health.IsDead) return;

        float y = transform.position.y;
        MaxHeight = Mathf.Max(MaxHeight, CurrentHeight);

        bool grounded = _controller.IsGrounded;
        if (!grounded)
        {
            _peakY = _controller.IsGliding ? y : Mathf.Max(_peakY, y);
        }
        else
        {
            if (!_wasGrounded) OnLanded(_peakY - y);
            _peakY = y;
        }
        _wasGrounded = grounded;
    }

    private void OnLanded(float drop)
    {
        if (drop > bigFallHeight) GameHUD.Message("Spadles z " + drop.ToString("0") + " m!", 2.5f);
        if (drop <= safeFallHeight) return;

        int damage = 1 + Mathf.FloorToInt((drop - safeFallHeight) / metersPerDamage);
        _health.TakeFallDamage(damage);
    }

    private void ResetFall()
    {
        _peakY = transform.position.y;
        _wasGrounded = true;
    }

    public void SetZone(string zoneName)
    {
        CurrentZone = zoneName;
    }

    public void ReachSummit()
    {
        if (Finished) return;
        Finished = true;
        _finishTime = Time.time;
    }

    void OnGUI()
    {
        if (!showHud) return;

        if (_bigStyle == null)
        {
            _bigStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _barTexture = Texture2D.whiteTexture;
        }

        float width = 260f;
        Rect area = new Rect(Screen.width - width - 10f, 10f, width, 150f);
        GUILayout.BeginArea(area, GUI.skin.box);
        GUILayout.Label("Wysokosc: " + Mathf.Max(0f, CurrentHeight).ToString("0.0") + " m");
        GUILayout.Label("Rekord: " + MaxHeight.ToString("0.0") + " m   Cel: " + summitHeight.ToString("0") + " m");
        GUILayout.Label("Strefa: " + CurrentZone);
        int seconds = Mathf.FloorToInt(ElapsedTime);
        GUILayout.Label("Czas: " + (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00"));
        GUILayout.EndArea();

        Rect bar = new Rect(area.x + 8f, area.yMax - 22f, width - 16f, 12f);
        Color previous = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.5f);
        GUI.DrawTexture(bar, _barTexture);
        GUI.color = new Color(1f, 0.8f, 0.2f, 0.9f);
        float progress = Mathf.Clamp01(MaxHeight / Mathf.Max(1f, summitHeight));
        GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * progress, bar.height), _barTexture);
        GUI.color = new Color(0.3f, 1f, 0.4f, 1f);
        float current = Mathf.Clamp01(CurrentHeight / Mathf.Max(1f, summitHeight));
        GUI.DrawTexture(new Rect(bar.x + bar.width * current - 1f, bar.y - 3f, 3f, bar.height + 6f), _barTexture);
        GUI.color = previous;

        if (Finished)
        {
            GUI.Label(new Rect(0f, Screen.height * 0.25f, Screen.width, 40f), "SZCZYT ZDOBYTY! Czas: " + (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00"), _bigStyle);
        }
    }
}
