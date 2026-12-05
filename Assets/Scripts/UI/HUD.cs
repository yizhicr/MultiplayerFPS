using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using Photon.Pun;
using Photon.Realtime;

/// <summary>
/// In-game HUD built entirely from code: crosshair, health, ammo, score feed, scoreboard,
/// hit markers, damage feedback, death overlay and text chat.
/// </summary>
public class HUD : MonoBehaviour
{
    public static HUD Instance { get; private set; }

    Canvas _canvas;
    Text _healthText;
    Text _ammoText;
    Text _weaponText;
    Text _scoreText;
    Text _reloadText;
    Text _centerText;
    Image _healthFill;
    Image _hitmarker;
    Image _vignette;
    GameObject _deathOverlay;
    Text _deathText;
    GameObject _scoreboard;
    RectTransform _scoreboardContent;
    InputField _chatInput;
    Text _chatLog;
    Text _debugText;
    float _debugTimer;
    Text _chatHint;
    RectTransform _killFeed;

    readonly List<KillFeedEntry> _feed = new List<KillFeedEntry>();
    readonly List<ChatEntry> _chat = new List<ChatEntry>();
    bool _chatOpen;
    float _hitmarkerTimer;
    float _vignetteTimer;
    float _deathTimer;

    class KillFeedEntry { public Text Text; public float Time; }
    class ChatEntry { public string Line; public float Time; }

    void Awake()
    {
        Instance = this;
        AudioService.Ensure();
        if (EventSystem.current == null)
        {
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            DontDestroyOnLoad(es);
        }
    }

    void Start()
    {
        BuildUI();
    }

    void Update()
    {
        UpdateLocalPlayer();
        UpdateTimers();
        HandleChatInput();
        HandleScoreboard();
    }

    // ---------------------------------------------------------------- build

    void BuildUI()
    {
        _canvas = UIFactory.Canvas("HUD", null, 50);
        var root = _canvas.transform;

        // crosshair
        var cross = UIFactory.Rect("Crosshair", root);
        UIFactory.Place(cross, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
        for (int i = 0; i < 4; i++) CrosshairArm(cross, i);
        Dot(cross);

        // hit marker
        _hitmarker = UIFactory.Panel(root, new Color(1f, 0.35f, 0.3f, 0.9f), "Hitmarker");
        UIFactory.Place(_hitmarker.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26f, 26f));
        _hitmarker.color = new Color(1f, 0.35f, 0.3f, 0f);

        // damage vignette
        _vignette = UIFactory.Panel(root, new Color(0.7f, 0.02f, 0.02f, 0f), "Vignette");
        UIFactory.Stretch(_vignette.rectTransform);

        // health (bottom left)
        var hpPanel = UIFactory.Panel(root, new Color(0.02f, 0.03f, 0.05f, 0.62f), "HealthPanel");
        UIFactory.Place(hpPanel.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 40f), new Vector2(420f, 96f));

        var hpBack = UIFactory.Panel(hpPanel.transform, new Color(1f, 1f, 1f, 0.12f), "BarBack");
        UIFactory.Place(hpBack.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 16f), new Vector2(384f, 18f));

        _healthFill = UIFactory.Panel(hpPanel.transform, new Color(0.35f, 0.95f, 0.45f), "BarFill");
        UIFactory.Place(_healthFill.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 16f), new Vector2(384f, 18f));

        _healthText = UIFactory.Label(hpPanel.transform, "100", 40, Color.white, TextAnchor.MiddleLeft, "HP");
        UIFactory.Place(_healthText.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(18f, 34f), new Vector2(200f, 50f));
        _healthText.fontStyle = FontStyle.Bold;

        // ammo (bottom right)
        var ammoPanel = UIFactory.Panel(root, new Color(0.02f, 0.03f, 0.05f, 0.62f), "AmmoPanel");
        UIFactory.Place(ammoPanel.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-40f, 40f), new Vector2(380f, 96f));

        _ammoText = UIFactory.Label(ammoPanel.transform, "30 / 30", 44, Color.white, TextAnchor.MiddleRight, "Ammo");
        UIFactory.Place(_ammoText.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-18f, 12f), new Vector2(340f, 56f));
        _ammoText.fontStyle = FontStyle.Bold;

        _weaponText = UIFactory.Label(ammoPanel.transform, "RIFLE", 22, new Color(0.65f, 0.8f, 0.95f), TextAnchor.UpperRight, "Weapon");
        UIFactory.Place(_weaponText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -10f), new Vector2(340f, 28f));

        _reloadText = UIFactory.Label(root, "RELOADING", 30, new Color(1f, 0.8f, 0.35f), TextAnchor.MiddleCenter, "Reloading");
        UIFactory.Place(_reloadText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -90f), new Vector2(400f, 40f));
        _reloadText.enabled = false;

        // score / room info (top right)
        _scoreText = UIFactory.Label(root, "", 24, new Color(0.85f, 0.92f, 1f), TextAnchor.UpperRight, "Score");
        UIFactory.Place(_scoreText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -30f), new Vector2(520f, 80f));

        // kill feed
        _killFeed = UIFactory.Rect("KillFeed", root);
        UIFactory.Place(_killFeed, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -110f), new Vector2(560f, 220f));

        // center message (death / respawn)
        _centerText = UIFactory.Label(root, "", 30, new Color(1f, 0.9f, 0.6f), TextAnchor.MiddleCenter, "Center");
        UIFactory.Place(_centerText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -160f), new Vector2(1200f, 60f));

        // chat
        _chatLog = UIFactory.Label(root, "", 20, new Color(0.9f, 0.95f, 1f), TextAnchor.LowerLeft, "ChatLog");
        UIFactory.Place(_chatLog.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 150f), new Vector2(760f, 200f));
        _chatLog.supportRichText = true;

        _chatHint = UIFactory.Label(root, "", 18, new Color(0.6f, 0.75f, 0.85f), TextAnchor.LowerLeft, "ChatHint");
        UIFactory.Place(_chatHint.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 352f), new Vector2(600f, 24f));

        _chatInput = UIFactory.Input(root, "say something and press Enter", "", "ChatInput");
        UIFactory.Place(((RectTransform)_chatInput.transform), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, 110f), new Vector2(700f, 44f));
        _chatInput.gameObject.SetActive(false);
        _chatInput.onSubmit.AddListener(_ => SubmitChat());
        _chatInput.onEndEdit.AddListener(_ => { if (_chatOpen) SubmitChat(); });

        _debugText = UIFactory.Label(root, "", 22, new Color(1f, 0.75f, 0.3f), TextAnchor.MiddleCenter, "Debug");
        UIFactory.Place(_debugText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -230f), new Vector2(900f, 30f));

        // death overlay
        _deathOverlay = UIFactory.Rect("DeathOverlay", root).gameObject;
        UIFactory.Stretch((RectTransform)_deathOverlay.transform);
        var deathBg = UIFactory.Panel(_deathOverlay.transform, new Color(0.35f, 0f, 0f, 0.55f), "Bg");
        UIFactory.Stretch(deathBg.rectTransform);
        _deathText = UIFactory.Label(_deathOverlay.transform, "", 52, Color.white, TextAnchor.MiddleCenter, "DeathText");
        UIFactory.Stretch(_deathText.rectTransform);
        _deathOverlay.SetActive(false);

        // scoreboard
        _scoreboard = UIFactory.Rect("Scoreboard", root).gameObject;
        UIFactory.Place((RectTransform)_scoreboard.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 560f));
        var sbBg = UIFactory.Panel(_scoreboard.transform, new Color(0.02f, 0.03f, 0.05f, 0.9f), "Bg");
        UIFactory.Stretch(sbBg.rectTransform);
        var sbTitle = UIFactory.Label(_scoreboard.transform, "SCOREBOARD", 30, new Color(0.8f, 0.9f, 1f), TextAnchor.UpperCenter, "Title");
        UIFactory.Place(sbTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -18f), new Vector2(600f, 40f));
        _scoreboardContent = UIFactory.Rect("Content", _scoreboard.transform);
        UIFactory.Place(_scoreboardContent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(840f, 440f));
        var leave = UIFactory.Button(_scoreboard.transform, "LEAVE MATCH", 22, () => RoomManager.Instance.LeaveRoom(), "Leave");
        UIFactory.Place(((RectTransform)leave.transform), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(260f, 46f));
        _scoreboard.SetActive(false);
    }

    void CrosshairArm(RectTransform parent, int index)
    {
        var img = UIFactory.Panel(parent, new Color(1f, 1f, 1f, 0.85f), "Arm" + index);
        var rt = img.rectTransform;
        rt.sizeDelta = (index % 2 == 0) ? new Vector2(2f, 12f) : new Vector2(12f, 2f);
        Vector2 dir = index switch
        {
            0 => new Vector2(0f, 12f),
            1 => new Vector2(0f, -12f),
            2 => new Vector2(-12f, 0f),
            _ => new Vector2(12f, 0f)
        };
        rt.anchoredPosition = dir;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
    }

    void Dot(RectTransform parent)
    {
        var dot = UIFactory.Panel(parent, new Color(1f, 1f, 1f, 0.95f), "Dot");
        var rt = dot.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(3f, 3f);
        rt.anchoredPosition = Vector2.zero;
    }

    // ---------------------------------------------------------------- per frame

    void UpdateLocalPlayer()
    {
        var setup = PlayerSetup.Local;
        var health = setup != null ? setup.GetComponent<PlayerHealth>() : null;
        var weapon = setup != null ? setup.GetComponent<PlayerWeapon>() : null;

        if (health != null && _healthText != null)
        {
            _healthText.text = Mathf.CeilToInt(health.currentHealth).ToString();
            if (_healthFill != null)
            {
                float t = Mathf.Clamp01(health.currentHealth / health.maxHealth);
                _healthFill.rectTransform.sizeDelta = new Vector2(384f * t, 18f);
                _healthFill.color = Color.Lerp(new Color(0.95f, 0.2f, 0.2f), new Color(0.35f, 0.95f, 0.45f), t);
            }
        }

        if (weapon != null && weapon.Current != null)
        {
            if (_weaponText != null) _weaponText.text = weapon.Current.displayName.ToUpperInvariant();
            if (_ammoText != null) _ammoText.text = weapon.CurrentAmmo + " / " + weapon.Current.magazineSize;
            if (_reloadText != null) _reloadText.enabled = weapon.IsReloading;
        }

        if (_scoreText != null && RoomManager.Instance != null && PhotonNetwork.InRoom)
        {
            var me = PhotonNetwork.LocalPlayer;
            _scoreText.text = PhotonNetwork.CurrentRoom.Name + "   " + PhotonNetwork.CurrentRoom.PlayerCount + "/" + PhotonNetwork.CurrentRoom.MaxPlayers + "\n" +
                              "K " + MatchManager.GetKills(me) + "   D " + MatchManager.GetDeaths(me) + "   " + RoomManager.Instance.Ping + " ms";
        }
    }

    void UpdateTimers()
    {
        if (_hitmarkerTimer > 0f)
        {
            _hitmarkerTimer -= Time.deltaTime;
            float a = Mathf.Clamp01(_hitmarkerTimer / 0.15f);
            if (_hitmarker != null) _hitmarker.color = new Color(1f, 0.35f, 0.3f, a);
        }
        else if (_hitmarker != null) _hitmarker.color = new Color(1f, 0.35f, 0.3f, 0f);

        if (_vignetteTimer > 0f)
        {
            _vignetteTimer -= Time.deltaTime;
            if (_vignette != null) _vignette.color = new Color(0.7f, 0.02f, 0.02f, Mathf.Clamp01(_vignetteTimer * 0.8f));
        }

        if (_debugTimer > 0f)
        {
            _debugTimer -= Time.deltaTime;
            if (_debugTimer <= 0f && _debugText != null) _debugText.text = "";
        }

        if (_deathTimer > 0f)
        {
            _deathTimer -= Time.deltaTime;
            if (_deathText != null) _deathText.text = "You were killed by " + _lastKiller + "\nrespawning in " + Mathf.CeilToInt(Mathf.Max(0f, _deathTimer)) + "s";
            if (_deathTimer <= 0f && _deathOverlay != null) _deathOverlay.SetActive(false);
        }

        for (int i = _feed.Count - 1; i >= 0; i--)
        {
            if (Time.time - _feed[i].Time > 6f)
            {
                if (_feed[i].Text != null) Destroy(_feed[i].Text.gameObject);
                _feed.RemoveAt(i);
            }
        }
        LayoutFeed();

        for (int i = _chat.Count - 1; i >= 0; i--)
            if (Time.time - _chat[i].Time > 14f) _chat.RemoveAt(i);
        if (_chatLog != null)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var c in _chat) sb.AppendLine(c.Line);
            _chatLog.text = sb.ToString();
        }
    }

    string _lastKiller = "an enemy";

    void LayoutFeed()
    {
        for (int i = 0; i < _feed.Count; i++)
        {
            var t = _feed[i].Text;
            if (t == null) continue;
            t.rectTransform.anchorMin = new Vector2(1f, 1f);
            t.rectTransform.anchorMax = new Vector2(1f, 1f);
            t.rectTransform.pivot = new Vector2(1f, 1f);
            t.rectTransform.anchoredPosition = new Vector2(0f, -i * 30f);
            t.rectTransform.sizeDelta = new Vector2(560f, 28f);
        }
    }

    // ---------------------------------------------------------------- chat

    void HandleChatInput()
    {
        if (_chatOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) CloseChat(false);
            return;
        }

        if (_chatHint != null)
        {
            bool alive = PlayerSetup.Local != null && !PlayerSetup.Local.GetComponent<PlayerHealth>().IsDead;
            _chatHint.text = alive ? "press T to chat" : "";
        }

        if (Input.GetKeyDown(KeyCode.T)) OpenChat();
    }

    void OpenChat()
    {
        var setup = PlayerSetup.Local;
        if (setup == null) return;
        _chatOpen = true;
        _chatInput.gameObject.SetActive(true);
        _chatInput.text = "";
        _chatInput.ActivateInputField();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        var pc = setup.GetComponent<PlayerController>();
        if (pc != null) pc.SetInputEnabled(false);
    }

    void SubmitChat()
    {
        if (!_chatOpen) return;
        string msg = _chatInput.text;
        CloseChat(true);
        if (!string.IsNullOrWhiteSpace(msg) && PlayerChat.Local != null) PlayerChat.Local.Send(msg);
    }

    void CloseChat(bool submitted)
    {
        _chatOpen = false;
        if (_chatInput != null)
        {
            _chatInput.DeactivateInputField();
            _chatInput.gameObject.SetActive(false);
        }
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        var setup = PlayerSetup.Local;
        if (setup != null)
        {
            var pc = setup.GetComponent<PlayerController>();
            var health = setup.GetComponent<PlayerHealth>();
            if (pc != null) pc.SetInputEnabled(health != null && !health.IsDead);
        }
    }

    // ---------------------------------------------------------------- scoreboard

    void HandleScoreboard()
    {
        if (_scoreboard == null) return;

        bool show = Input.GetKey(KeyCode.Tab);
        if (_scoreboard.activeSelf != show)
        {
            _scoreboard.SetActive(show);
            if (show) { RebuildScoreboard(); Cursor.lockState = CursorLockMode.None; }
            else if (!_chatOpen) Cursor.lockState = CursorLockMode.Locked;
        }
    }

    void RebuildScoreboard()
    {
        if (_scoreboardContent == null || !PhotonNetwork.InRoom) return;
        for (int i = _scoreboardContent.childCount - 1; i >= 0; i--)
            Destroy(_scoreboardContent.GetChild(i).gameObject);

        var players = new List<Player>(PhotonNetwork.PlayerList);
        players.Sort((a, b) => MatchManager.GetKills(b).CompareTo(MatchManager.GetKills(a)));

        int row = 0;
        foreach (var p in players)
        {
            string line = p.NickName.PadRight(22) + MatchManager.GetKills(p).ToString().PadLeft(4) + "        " + MatchManager.GetDeaths(p).ToString().PadLeft(4);
            if (p.IsLocal) line += "      (you)";
            var t = UIFactory.Label(_scoreboardContent, line, 24, p.IsLocal ? new Color(0.6f, 1f, 0.7f) : Color.white, TextAnchor.MiddleLeft, "Row" + row);
            UIFactory.Place(t.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -row * 40f), new Vector2(820f, 34f));
            row++;
        }
    }

    // ---------------------------------------------------------------- static notifications

    public static void NotifyDebug(string message)
    {
        if (Instance == null) return;
        Instance._debugText.text = message;
        Instance._debugTimer = 4f;
    }

    public static void NotifyAmmoChanged(int ammo, int max, bool empty)
    {
        if (Instance == null) return;
    }

    public static void NotifyWeaponChanged(WeaponData weapon, int ammo)
    {
        if (Instance == null || weapon == null) return;
        if (Instance._weaponText != null) Instance._weaponText.text = weapon.displayName.ToUpperInvariant();
    }

    public static void NotifyHitmarker(bool kill)
    {
        if (Instance == null) return;
        Instance._hitmarkerTimer = 0.15f;
        if (Instance._hitmarker != null)
            Instance._hitmarker.color = kill ? new Color(1f, 0.2f, 0.2f, 1f) : new Color(1f, 0.9f, 0.9f, 1f);
    }

    public static void NotifyLocalDamage(float healthRatio, Vector3 hitPoint)
    {
        if (Instance == null) return;
        Instance._vignetteTimer = 0.6f * (1.15f - healthRatio);
    }

    public static void NotifyLocalDeath(string killer, float respawnIn)
    {
        if (Instance == null) return;
        Instance._lastKiller = killer;
        Instance._deathTimer = respawnIn;
        if (Instance._deathOverlay != null) Instance._deathOverlay.SetActive(true);
    }

    public static void NotifyRespawned()
    {
        if (Instance == null) return;
        Instance._deathTimer = 0f;
        if (Instance._deathOverlay != null) Instance._deathOverlay.SetActive(false);
        Instance.ShowCenter("Respawned");
    }

    public static void NotifyReloaded()
    {
        if (Instance == null) return;
        Instance.ShowCenter("Reloaded");
    }

    public static void NotifyScore(int kills, int deaths)
    {
    }

    public static void AddKillFeed(string killer, string victim)
    {
        if (Instance == null) return;
        var t = UIFactory.Label(Instance._killFeed, killer + "  >>  " + victim, 22, new Color(1f, 0.92f, 0.8f), TextAnchor.MiddleRight, "Feed");
        Instance._feed.Add(new KillFeedEntry { Text = t, Time = Time.time });
        if (Instance._feed.Count > 5)
        {
            var old = Instance._feed[0];
            if (old.Text != null) Destroy(old.Text.gameObject);
            Instance._feed.RemoveAt(0);
        }
    }

    public static void AddChat(string sender, string message)
    {
        if (Instance == null) return;
        Instance._chat.Add(new ChatEntry { Line = "<color=#8fd0ff>" + sender + ":</color> " + message, Time = Time.time });
        if (Instance._chat.Count > 7) Instance._chat.RemoveAt(0);
    }

    void ShowCenter(string message)
    {
        if (_centerText == null) return;
        StopAllCoroutines();
        _centerText.text = message;
        _centerText.color = new Color(1f, 0.9f, 0.6f, 1f);
        StartCoroutine(nameof(CenterRoutine));
    }

    System.Collections.IEnumerator CenterRoutine()
    {
        yield return new WaitForSeconds(1.2f);
        float t = 0f;
        while (t < 0.6f)
        {
            t += Time.deltaTime;
            if (_centerText != null) _centerText.color = new Color(1f, 0.9f, 0.6f, 1f - t / 0.6f);
            yield return null;
        }
        if (_centerText != null) _centerText.text = "";
    }
}
