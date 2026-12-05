using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;
using Photon.Realtime;

/// <summary>
/// Connection screen + room list (lab 6 video 05 connection screen, lab 7 video 12 room list).
/// Builds its whole uGUI hierarchy from code.
/// </summary>
public class MenuUI : MonoBehaviour
{
    public static MenuUI Instance { get; private set; }

    Canvas _canvas;
    Text _status;
    Text _title;
    Text _hint;
    InputField _nickname;
    InputField _roomName;
    RectTransform _roomListContent;
    readonly List<GameObject> _roomEntries = new List<GameObject>();

    void Awake()
    {
        Instance = this;
        AudioService.Ensure();
        if (RoomManager.Instance == null)
        {
            var go = new GameObject("RoomManager");
            go.AddComponent<RoomManager>();
        }
    }

    void Start()
    {
        BuildUI();
        var rm = RoomManager.Instance;
        rm.StateChanged += Refresh;
        rm.RoomListChanged += RebuildRoomList;
        rm.JoinFailedEvent += OnJoinFailed;
        if (rm.State == RoomManager.NetState.Offline) rm.Connect();
        ReadAutoArgs();
        Refresh();
    }

    bool _autoHost;
    bool _autoJoin;
    bool _autoDone;
    string _autoRoom = "AutoRoom";

    void OnJoinFailed()
    {
        if (_autoJoin && !_autoDone && !PhotonNetwork.InRoom) RoomManager.Instance.JoinRandomRoom();
    }

    // lets two built clients be launched straight into a match for testing:
    //   MultiplayerFPS.exe -host     creates "AutoRoom"
    //   MultiplayerFPS.exe -join     joins "AutoRoom"
    void ReadAutoArgs()
    {
        var args = System.Environment.GetCommandLineArgs();
        _autoHost = System.Array.IndexOf(args, "-host") >= 0;
        _autoJoin = System.Array.IndexOf(args, "-join") >= 0;
        int roomArg = System.Array.IndexOf(args, "-room");
        if (roomArg >= 0 && roomArg + 1 < args.Length) _autoRoom = args[roomArg + 1];
        if (!_autoHost && !_autoJoin) return;
        string nick = _autoHost ? "Host" : "Client";
        RoomManager.Instance.SetNickname(nick);
        if (_nickname != null) _nickname.text = nick;
    }

    void OnDestroy()
    {
        if (RoomManager.Instance == null) return;
        RoomManager.Instance.StateChanged -= Refresh;
        RoomManager.Instance.RoomListChanged -= RebuildRoomList;
        RoomManager.Instance.JoinFailedEvent -= OnJoinFailed;
    }

    void BuildUI()
    {
        _canvas = UIFactory.Canvas("MenuCanvas", null, 100);

        var bg = UIFactory.Panel(_canvas.transform, new Color(0.045f, 0.06f, 0.085f, 0.72f), "Background");
        UIFactory.Stretch(bg.rectTransform);

        var top = UIFactory.Panel(_canvas.transform, new Color(0.08f, 0.11f, 0.16f, 1f), "TopBar");
        UIFactory.Place(top.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1920f, 90f));

        _title = UIFactory.Label(_canvas.transform, "MULTIPLAYER FPS", 64, new Color(0.85f, 0.93f, 1f), TextAnchor.MiddleLeft, "Title");
        UIFactory.Place(_title.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90f, -30f), new Vector2(900f, 80f));
        _title.fontStyle = FontStyle.Bold;

        var sub = UIFactory.Label(_canvas.transform, "ECE3200  Assignment 3   ·   Unity + Photon PUN 2", 24,
            new Color(0.55f, 0.68f, 0.8f), TextAnchor.MiddleLeft, "Sub");
        UIFactory.Place(sub.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(94f, -95f), new Vector2(900f, 32f));

        // ---------------- left: connection settings
        var left = UIFactory.Panel(_canvas.transform, new Color(0.09f, 0.115f, 0.16f, 0.95f), "LeftPanel");
        UIFactory.Place(left.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(90f, -30f), new Vector2(560f, 560f));

        var lp = left.transform;
        var nickLabel = UIFactory.Label(lp, "NICKNAME", 20, new Color(0.6f, 0.75f, 0.9f), TextAnchor.MiddleLeft, "NickLabel");
        UIFactory.Place(nickLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -28f), new Vector2(400f, 26f));

        _nickname = UIFactory.Input(lp, "your name", "", "Nickname");
        UIFactory.Place(((RectTransform)_nickname.transform), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -58f), new Vector2(504f, 54f));

        var roomLabel = UIFactory.Label(lp, "ROOM NAME", 20, new Color(0.6f, 0.75f, 0.9f), TextAnchor.MiddleLeft, "RoomLabel");
        UIFactory.Place(roomLabel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -132f), new Vector2(400f, 26f));

        _roomName = UIFactory.Input(lp, "room to create", "Arena", "RoomName");
        UIFactory.Place(((RectTransform)_roomName.transform), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -162f), new Vector2(504f, 54f));

        var create = UIFactory.Button(lp, "CREATE ROOM", 24, OnCreate, "Create");
        UIFactory.Place(((RectTransform)create.transform), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -238f), new Vector2(240f, 56f));

        var random = UIFactory.Button(lp, "QUICK MATCH", 24, OnQuickMatch, "Random");
        UIFactory.Place(((RectTransform)random.transform), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(292f, -238f), new Vector2(240f, 56f));

        var refresh = UIFactory.Button(lp, "REFRESH ROOMS", 20, OnRefresh, "Refresh");
        UIFactory.Place(((RectTransform)refresh.transform), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -310f), new Vector2(240f, 46f));

        var offline = UIFactory.Button(lp, "OFFLINE TEST (1P)", 20, OnOffline, "Offline");
        UIFactory.Place(((RectTransform)offline.transform), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(292f, -310f), new Vector2(240f, 46f));

        _status = UIFactory.Label(lp, "", 22, new Color(0.7f, 0.9f, 0.75f), TextAnchor.UpperLeft, "Status");
        UIFactory.Place(_status.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -380f), new Vector2(504f, 90f));

        var quit = UIFactory.Button(lp, "QUIT", 18, () => RoomManager.Instance.QuitGame(), "Quit");
        UIFactory.Place(((RectTransform)quit.transform), new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(28f, 28f), new Vector2(140f, 42f));

        // ---------------- right: room list
        var right = UIFactory.Panel(_canvas.transform, new Color(0.09f, 0.115f, 0.16f, 0.95f), "RightPanel");
        UIFactory.Place(right.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-90f, -30f), new Vector2(620f, 560f));

        var rp = right.transform;
        var roomsTitle = UIFactory.Label(rp, "ROOMS", 24, new Color(0.75f, 0.88f, 1f), TextAnchor.MiddleLeft, "RoomsTitle");
        UIFactory.Place(roomsTitle.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(300f, 30f));
        roomsTitle.fontStyle = FontStyle.Bold;

        var scrollGo = UIFactory.Rect("RoomScroll", rp);
        UIFactory.Place(scrollGo, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -70f), new Vector2(580f, 460f));
        var scroll = scrollGo.gameObject.AddComponent<ScrollRect>();

        var viewport = UIFactory.Rect("Viewport", scrollGo);
        UIFactory.Stretch(viewport);
        viewport.gameObject.AddComponent<RectMask2D>();
        var vpImg = viewport.gameObject.AddComponent<Image>();
        vpImg.color = new Color(0f, 0f, 0f, 0.15f);
        vpImg.raycastTarget = false;

        _roomListContent = UIFactory.Rect("Content", viewport);
        _roomListContent.anchorMin = new Vector2(0f, 1f);
        _roomListContent.anchorMax = new Vector2(1f, 1f);
        _roomListContent.pivot = new Vector2(0.5f, 1f);
        _roomListContent.sizeDelta = new Vector2(0f, 0f);
        var vlg = _roomListContent.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 8f;
        vlg.padding = new RectOffset(8, 8, 8, 8);
        vlg.childForceExpandHeight = false;
        vlg.childControlHeight = true;
        vlg.childControlWidth = true;
        vlg.childForceExpandWidth = true;
        var fitter = _roomListContent.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewport;
        scroll.content = _roomListContent;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        _hint = UIFactory.Label(_canvas.transform,
            "WASD move  ·  Space jump  ·  Shift sprint  ·  Ctrl crouch  ·  LMB shoot  ·  RMB aim  ·  R reload  ·  1/2/3 or wheel switch  ·  Tab scoreboard  ·  T chat  ·  Esc unlock mouse",
            18, new Color(0.5f, 0.62f, 0.72f), TextAnchor.MiddleCenter, "Hint");
        UIFactory.Place(_hint.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(1700f, 30f));

        _nickname.onEndEdit.AddListener(v => RoomManager.Instance.SetNickname(v));
        _nickname.text = RoomManager.Instance != null ? RoomManager.Instance.PlayerName : "Player";
    }

    void Refresh()
    {
        var rm = RoomManager.Instance;
        if (rm == null) return;
        if (_status != null) _status.text = rm.StatusText + "\n" + DescribeState(rm.State);
        if (_status != null) _status.color = rm.State == RoomManager.NetState.Failed ? new Color(1f, 0.55f, 0.45f) : new Color(0.7f, 0.9f, 0.75f);

        if (!_autoDone && rm.State == RoomManager.NetState.InLobby && (_autoHost || _autoJoin))
        {
            _autoDone = true;
            if (_autoHost) rm.CreateRoom(_autoRoom);
            else rm.JoinRoom(_autoRoom);
        }
    }

    static string DescribeState(RoomManager.NetState s)
    {
        switch (s)
        {
            case RoomManager.NetState.Connecting: return "connecting to the Photon master server...";
            case RoomManager.NetState.Connected: return "connected, joining the lobby...";
            case RoomManager.NetState.InLobby: return "pick a room on the right or create your own.";
            case RoomManager.NetState.InRoom: return "loading match...";
            case RoomManager.NetState.Failed: return "check your AppId in PhotonServerSettings.";
            default: return "press CREATE ROOM to connect.";
        }
    }

    void RebuildRoomList()
    {
        if (_roomListContent == null) return;
        foreach (var go in _roomEntries) if (go != null) Destroy(go);
        _roomEntries.Clear();

        var rm = RoomManager.Instance;
        if (rm == null) return;
        if (rm.Rooms.Count == 0)
        {
            var empty = UIFactory.Label(_roomListContent, "no rooms yet — create one!", 20, new Color(0.55f, 0.65f, 0.75f), TextAnchor.MiddleCenter, "Empty");
            var le = empty.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 60f;
            _roomEntries.Add(empty.gameObject);
            return;
        }

        foreach (var room in rm.Rooms)
        {
            string mapName = "Map1";
            if (room.CustomProperties != null && room.CustomProperties.TryGetValue("m", out object m))
                mapName = "Map" + ((int)m + 1);
            string label = room.Name + "   (" + room.PlayerCount + "/" + room.MaxPlayers + ")   " + mapName;
            string roomName = room.Name;
            var btn = UIFactory.Button(_roomListContent, label, 22, () => RoomManager.Instance.JoinRoom(roomName), "Room_" + room.Name);
            var le = btn.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = 58f;
            _roomEntries.Add(btn.gameObject);
        }
    }

    void OnCreate()
    {
        var rm = RoomManager.Instance;
        rm.SetNickname(_nickname.text);
        if (rm.State == RoomManager.NetState.Offline || rm.State == RoomManager.NetState.Failed) rm.Connect();
        rm.CreateRoom(_roomName.text);
    }

    void OnQuickMatch()
    {
        var rm = RoomManager.Instance;
        rm.SetNickname(_nickname.text);
        if (rm.State == RoomManager.NetState.Offline || rm.State == RoomManager.NetState.Failed) rm.Connect();
        rm.JoinRandomRoom();
    }

    void OnRefresh()
    {
        if (PhotonNetwork.InLobby) PhotonNetwork.JoinLobby();
    }

    void OnOffline()
    {
        RoomManager.Instance.SetNickname(_nickname.text);
        RoomManager.Instance.StartOfflineTest();
    }
}
