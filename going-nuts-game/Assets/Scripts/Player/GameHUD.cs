using System.Collections;
using System.Text;
using UnityEngine;

public class GameHUD : MonoBehaviour
{
    public bool showHud = true;
    public bool showControls = true;

    private static GameHUD _instance;

    private PlayerController _controller;
    private PlayerHealth _health;
    private PlayerStats _stats;
    private Inventory _inventory;
    private PlayerInteractor _interactor;

    private string _message;
    private Coroutine _messageRoutine;
    private GUIStyle _centerStyle;

    void Awake()
    {
        _instance = this;
        _controller = GetComponent<PlayerController>();
        _health = GetComponent<PlayerHealth>();
        _stats = GetComponent<PlayerStats>();
        _inventory = GetComponent<Inventory>();
        _interactor = GetComponent<PlayerInteractor>();
    }

    void OnDestroy()
    {
        if (_instance == this) _instance = null;
    }

    public static void Message(string text, float duration = 2f)
    {
        if (_instance != null) _instance.ShowMessage(text, duration);
    }

    public void ShowMessage(string text, float duration)
    {
        if (_messageRoutine != null) StopCoroutine(_messageRoutine);
        _messageRoutine = StartCoroutine(MessageRoutine(text, duration));
    }

    private IEnumerator MessageRoutine(string text, float duration)
    {
        _message = text;
        yield return new WaitForSeconds(duration);
        _message = null;
        _messageRoutine = null;
    }

    void OnGUI()
    {
        if (!showHud) return;

        if (_centerStyle == null)
        {
            _centerStyle = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 16 };
        }

        GUILayout.BeginArea(new Rect(10, 160, 260, 300), GUI.skin.box);
        if (_health != null) GUILayout.Label("Zdrowie: " + _health.CurrentHealth + " / " + _health.maxHealth + (_health.IsInvulnerable ? " (nietykalny)" : ""));
        if (_stats != null)
        {
            GUILayout.Label("Punkty: " + _stats.Score);
            GUILayout.Label("Obrazenia: " + _stats.AttackDamage);
            if (_stats.SpeedBoostRemaining > 0f) GUILayout.Label("Przyspieszenie: " + _stats.SpeedBoostRemaining.ToString("0.0") + " s");
        }
        if (_controller != null)
        {
            GUILayout.Label("Predkosc chodu: " + _controller.CurrentWalkSpeed.ToString("0.0") + "  Skok: " + _controller.CurrentJumpForce.ToString("0.0"));
        }
        if (_inventory != null) GUILayout.Label(BuildInventoryText());
        GUILayout.EndArea();

        string prompt = _interactor != null ? _interactor.CurrentPrompt : null;
        if (!string.IsNullOrEmpty(prompt))
        {
            GUI.Box(new Rect(Screen.width * 0.5f - 150f, Screen.height * 0.65f, 300f, 34f), prompt, _centerStyle);
        }

        if (!string.IsNullOrEmpty(_message))
        {
            GUI.Box(new Rect(Screen.width * 0.5f - 200f, 40f, 400f, 40f), _message, _centerStyle);
        }

        if (showControls)
        {
            GUI.Label(new Rect(10, Screen.height - 30, Screen.width - 20, 24),
                "LPM/Enter - atak | E - interakcja | 1/2 - wybor przedmiotu | F - uzyj/zaloz | WASD, Spacja, Shift, Q, C, Ctrl");
        }
    }

    private string BuildInventoryText()
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("Ekwipunek (").Append(_inventory.Entries.Count).Append("/").Append(_inventory.capacity).Append("):");

        if (_inventory.Entries.Count == 0) sb.Append("\n  (pusty)");

        for (int i = 0; i < _inventory.Entries.Count; i++)
        {
            InventoryEntry entry = _inventory.Entries[i];
            sb.Append("\n").Append(i == _inventory.SelectedIndex ? "> " : "   ");
            sb.Append(entry.item.itemName).Append(" (").Append(entry.item.Description).Append(")");
            if (entry.equipped) sb.Append(" [zalozone]");
        }

        return sb.ToString();
    }
}
