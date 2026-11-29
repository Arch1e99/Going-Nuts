#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;

// Going Nuts: developer mode for testing the level. Works only in the Editor and in development builds,
// creates itself on play, nothing to set up in the scene.
//   F1  noclip on/off: fly through everything (WASD where you look, Space up, Ctrl down, Shift faster)
//   F2  list of checkpoints to teleport to (click one)
//   F3 / F4  teleport to the previous / next checkpoint by height
[DefaultExecutionOrder(1000)]   // runs after PlayerController, so noclip has the last word on velocity
public class DevMode : MonoBehaviour
{
    const float FlySpeed = 12f;
    const float FastMultiplier = 3.5f;

    struct Spot
    {
        public string name;
        public Vector3 pos;
    }

    PlayerController _player;
    Rigidbody _rb;
    CapsuleCollider _capsule;
    PlayerHealth _health;
    HeightTracker _tracker;
    bool _noclip;
    bool _showList;
    int _spotIndex = -1;
    Vector2 _scroll;
    readonly List<Spot> _spots = new List<Spot>();
    CursorLockMode _savedLock;
    bool _savedVisible;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (FindAnyObjectByType<DevMode>() != null) return;
        GameObject go = new GameObject("GN_DevMode");
        DontDestroyOnLoad(go);
        go.AddComponent<DevMode>();
    }

    bool FindPlayer()
    {
        if (_player != null) return true;
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) return false;
        _player = p.GetComponent<PlayerController>();
        _rb = p.GetComponent<Rigidbody>();
        _capsule = p.GetComponent<CapsuleCollider>();
        _health = p.GetComponent<PlayerHealth>();
        _tracker = p.GetComponent<HeightTracker>();
        return _player != null && _rb != null;
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || !FindPlayer()) return;

        if (kb.f1Key.wasPressedThisFrame) SetNoclip(!_noclip);
        if (kb.f2Key.wasPressedThisFrame) ToggleList();
        if (kb.f3Key.wasPressedThisFrame) StepSpot(-1);
        if (kb.f4Key.wasPressedThisFrame) StepSpot(1);
    }

    void FixedUpdate()
    {
        if (!_noclip || !FindPlayer()) return;
        Keyboard kb = Keyboard.current;
        Vector3 v = Vector3.zero;
        if (kb != null)
        {
            Transform cam = Camera.main != null ? Camera.main.transform : _player.transform;
            Vector3 fwd = cam.forward, right = cam.right;
            if (kb.wKey.isPressed) v += fwd;
            if (kb.sKey.isPressed) v -= fwd;
            if (kb.dKey.isPressed) v += right;
            if (kb.aKey.isPressed) v -= right;
            if (kb.spaceKey.isPressed) v += Vector3.up;
            if (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed) v += Vector3.down;
            if (v.sqrMagnitude > 1f) v.Normalize();
            v *= FlySpeed * (kb.leftShiftKey.isPressed ? FastMultiplier : 1f);
        }
        _rb.useGravity = false;
        _rb.linearVelocity = v;
    }

    void SetNoclip(bool on)
    {
        _noclip = on;
        if (_capsule != null) _capsule.isTrigger = on;   // passes through walls, still collects acorns
        if (_health != null) _health.enabled = !on;      // no fall death while flying under the level
        _rb.useGravity = !on;
        _rb.linearVelocity = Vector3.zero;
        if (!on) ResetFall();
    }

    // HeightTracker remembers the highest point of a fall; clear it so landing after noclip or a teleport does no damage
    void ResetFall()
    {
        if (_tracker == null) return;
        FieldInfo peak = typeof(HeightTracker).GetField("_peakY", BindingFlags.NonPublic | BindingFlags.Instance);
        if (peak != null) peak.SetValue(_tracker, _player.transform.position.y);
    }

    void CollectSpots()
    {
        _spots.Clear();
        foreach (Checkpoint c in FindObjectsByType<Checkpoint>(FindObjectsSortMode.None))
            _spots.Add(new Spot { name = c.zoneName, pos = c.transform.position });
        foreach (SummitGoal g in FindObjectsByType<SummitGoal>(FindObjectsSortMode.None))
            _spots.Add(new Spot { name = "Цель: " + g.name, pos = g.transform.position + g.transform.forward * 0.8f });
        _spots.Sort((a, b) => a.pos.y.CompareTo(b.pos.y));
    }

    void StepSpot(int dir)
    {
        CollectSpots();
        if (_spots.Count == 0) return;
        if (_spotIndex < 0)
        {
            // start from the spot nearest to the current height
            float y = _player.transform.position.y;
            _spotIndex = 0;
            for (int i = 0; i < _spots.Count; i++) if (_spots[i].pos.y <= y + 0.5f) _spotIndex = i;
            if (dir < 0) _spotIndex++;
        }
        _spotIndex = Mathf.Clamp(_spotIndex + dir, 0, _spots.Count - 1);
        TeleportTo(_spots[_spotIndex]);
    }

    void TeleportTo(Spot s)
    {
        Vector3 pos = s.pos + Vector3.up * 1.5f;
        _player.Teleport(pos);
        if (_noclip) _rb.useGravity = false;
        if (_health != null) _health.SetSpawnPoint(pos);
        ResetFall();
    }

    void ToggleList()
    {
        _showList = !_showList;
        if (_showList)
        {
            CollectSpots();
            _savedLock = Cursor.lockState;
            _savedVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else
        {
            Cursor.lockState = _savedLock;
            Cursor.visible = _savedVisible;
        }
    }

    void OnGUI()
    {
        GUIStyle hint = new GUIStyle(GUI.skin.label) { fontSize = 13 };
        string line = (_noclip ? "<b>NOCLIP</b>  WASD, Space вверх, Ctrl вниз, Shift быстрее  |  " : "") + "F1 noclip  F2 точки  F3/F4 пред./след. чекпоинт";
        hint.richText = true;
        GUI.Label(new Rect(Screen.width * 0.5f - 300f, 6f, 600f, 22f), line, hint);

        if (!_showList) return;
        float w = 320f, h = Mathf.Min(60f + _spots.Count * 28f, Screen.height - 80f);
        GUILayout.BeginArea(new Rect(Screen.width - w - 16f, 40f, w, h), GUI.skin.box);
        GUILayout.Label("Телепорт (F2 закрыть)");
        _scroll = GUILayout.BeginScrollView(_scroll);
        for (int i = _spots.Count - 1; i >= 0; i--)
        {
            Spot s = _spots[i];
            if (GUILayout.Button(s.name + "   (" + s.pos.y.ToString("0") + " м)"))
            {
                _spotIndex = i;
                TeleportTo(s);
                ToggleList();
            }
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
}
#endif
