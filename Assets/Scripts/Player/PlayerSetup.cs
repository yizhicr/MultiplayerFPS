using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;
using Photon.Realtime;

/// <summary>
/// Per-player configuration: turns the same prefab into a fully enabled local player or a
/// remote puppet, colours the body per client and builds the overhead name tag / health bar.
/// Handles the case where a spawner (master client) creates the player and then hands its
/// ownership over to the actual player.
/// </summary>
public class PlayerSetup : MonoBehaviourPun
{
    public static PlayerSetup Local { get; private set; }

    [Header("References (set on the prefab)")]
    public Renderer bodyRenderer;
    public GameObject bodyRoot;
    public Camera playerCamera;
    public AudioListener audioListener;
    public Transform head;

    [Header("Presentation")]
    public float nameTagHeight = 2.15f;

    Image _healthFill;
    Text _nameText;
    Canvas _overhead;

    PlayerHealth _health;
    PlayerController _controller;
    PlayerWeapon _weapon;
    bool _wasMine;
    Player _lastOwner;

    public string PlayerName => photonView.Owner != null ? photonView.Owner.NickName : "Player";

    void Awake()
    {
        _health = GetComponent<PlayerHealth>();
        _controller = GetComponent<PlayerController>();
        _weapon = GetComponent<PlayerWeapon>();
        _wasMine = photonView.IsMine;
    }

    void Start()
    {
        Configure();
        RebuildOverhead();
    }

    void Update()
    {
        // the spawner briefly owns every character it creates, so only trust ownership when it
        // really is this client (a spawned-then-transferred puppet is not "us")
        if (photonView.IsMine && photonView.Owner != null && photonView.Owner.IsLocal) Local = this;

        if (photonView.Owner != _lastOwner)
        {
            _lastOwner = photonView.Owner;
            ApplyColor();
            RebuildOverhead();
        }

        if (photonView.IsMine != _wasMine)
        {
            _wasMine = photonView.IsMine;
            Configure();
            ApplyColor();
            RebuildOverhead();
        }

        if (_healthFill == null || _health == null) return;
        float t = Mathf.Clamp01(_health.currentHealth / _health.maxHealth);
        _healthFill.fillAmount = t;
        _healthFill.color = Color.Lerp(new Color(0.95f, 0.2f, 0.2f), new Color(0.3f, 0.95f, 0.4f), t);

        if (!photonView.IsMine)
        {
            // hide a dead teammate on this client too (health comes over the network)
            bool alive = _health.currentHealth > 0.01f;
            if (bodyRenderer != null) bodyRenderer.enabled = alive;
            if (_overhead != null) _overhead.gameObject.SetActive(alive);
        }
    }

    void ApplyColor()
    {
        if (bodyRenderer == null || photonView.Owner == null) return;
        int id = photonView.Owner.ActorNumber;
        Color c = Color.HSVToRGB(Mathf.Repeat(id * 0.145f + 0.02f, 1f), 0.62f, 0.95f);
        bodyRenderer.material.color = c;
    }

    void Configure()
    {
        bool mine = photonView.IsMine;

        if (playerCamera != null) playerCamera.gameObject.SetActive(mine);
        if (audioListener != null) audioListener.enabled = mine;

        var cc = GetComponent<CharacterController>();
        if (cc != null) cc.enabled = mine;

        if (_controller != null) _controller.enabled = mine;
        if (_weapon != null) _weapon.enabled = mine;

        if (bodyRenderer != null) bodyRenderer.enabled = !mine;

        if (mine)
        {
            if (photonView.Owner != null && photonView.Owner.IsLocal) Local = this;
            if (_controller != null) _controller.OnBecameLocal();
            if (_weapon != null) _weapon.OnBecameLocal();
            var chat = GetComponent<PlayerChat>();
            if (chat != null) chat.ClaimLocal();
        }
        else if (Local == this)
        {
            Local = null;
        }
    }

    void RebuildOverhead()
    {
        if (_overhead != null) { Destroy(_overhead.gameObject); _overhead = null; }
        if (photonView.IsMine) return;

        _overhead = UIFactory.Canvas("Overhead", transform, 10, true);
        var rt = (RectTransform)_overhead.transform;
        rt.sizeDelta = new Vector2(220f, 70f);
        rt.localScale = Vector3.one * 0.0045f;
        rt.localPosition = new Vector3(0f, nameTagHeight, 0f);
        rt.localRotation = Quaternion.identity;
        _overhead.gameObject.AddComponent<Billboard>();

        var bg = UIFactory.Panel(rt, new Color(0f, 0f, 0f, 0.55f), "Back");
        UIFactory.Place(bg.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(160f, 18f));

        var fill = UIFactory.Panel(rt, new Color(0.3f, 0.95f, 0.4f, 1f), "Fill");
        UIFactory.Place(fill.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(-78f, 8f), new Vector2(156f, 14f));
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 1f;
        _healthFill = fill;

        // 3D text reads better than a world space canvas at long range
        var nameGo = new GameObject("NameTag");
        nameGo.transform.SetParent(transform, false);
        nameGo.transform.localPosition = new Vector3(0f, nameTagHeight + 0.35f, 0f);
        var tm = nameGo.AddComponent<TextMesh>();
        tm.text = PlayerName;
        tm.fontSize = 64;
        tm.characterSize = 0.06f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = Color.white;
        tm.fontStyle = FontStyle.Bold;
        tm.richText = false;
        var meshFont = Font.CreateDynamicFontFromOSFont("Arial", 64);
        if (meshFont != null) tm.font = meshFont;
        var mr = nameGo.GetComponent<MeshRenderer>();
        if (tm.font != null) mr.sharedMaterial = tm.font.material;
        nameGo.AddComponent<Billboard>().lockY = false;
    }

    public void SetVisible(bool visible)
    {
        if (bodyRenderer != null) bodyRenderer.enabled = visible && !photonView.IsMine;
        if (_overhead != null) _overhead.gameObject.SetActive(visible);
        if (_weapon != null) _weapon.SetWeaponVisible(visible);
    }
}
