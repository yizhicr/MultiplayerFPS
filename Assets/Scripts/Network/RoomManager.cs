using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using Photon.Pun;
using Photon.Realtime;

/// <summary>
/// Photon PUN callbacks + room management (labs 6-8): connect to the master server, join the
/// lobby, create/join/leave rooms, and load the selected map for everyone in the room.
/// Persists across scenes so the map scenes can always reach the network state.
/// </summary>
public class RoomManager : MonoBehaviourPunCallbacks
{
    public static RoomManager Instance { get; private set; }

    public enum NetState { Offline, Connecting, Connected, InLobby, InRoom, Failed }

    [Header("Scenes")]
    public string[] mapScenes = { "Map1", "Map2" };
    public string menuScene = "Menu";

    [Header("Room")]
    public int maxPlayers = 8;
    public string roomPropertyMapKey = "m";

    public static int MapIndex { get; set; }
    public NetState State { get; private set; } = NetState.Offline;
    public string StatusText { get; private set; } = "Not connected";
    public string PlayerName { get; private set; } = "Player";
    public bool OfflineTest { get; private set; }

    public event System.Action StateChanged;
    public event System.Action JoinFailedEvent;
    public event System.Action RoomListChanged;

    string _lastRoomName;
    readonly List<RoomInfo> _rooms = new List<RoomInfo>();
    public IReadOnlyList<RoomInfo> Rooms => _rooms;

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        PlayerName = PlayerPrefs.GetString("fps.nickname", "Player" + Random.Range(100, 999));
    }

    void SetState(NetState s, string status)
    {
        State = s;
        StatusText = status;
        StateChanged?.Invoke();
    }

    public void SetNickname(string nick)
    {
        if (string.IsNullOrWhiteSpace(nick)) return;
        PlayerName = nick.Trim();
        PlayerPrefs.SetString("fps.nickname", PlayerName);
        PhotonNetwork.NickName = PlayerName;
    }

    // ---------------------------------------------------------------- connecting

    public void Connect()
    {
        if (OfflineTest) return;
        if (PhotonNetwork.IsConnectedAndReady) { PhotonNetwork.JoinLobby(); return; }

        PhotonNetwork.NickName = PlayerName;
        PhotonNetwork.AutomaticallySyncScene = false;
        PhotonNetwork.SendRate = 30;
        PhotonNetwork.SerializationRate = 20;
        SetState(NetState.Connecting, "Connecting to Photon...");
        PhotonNetwork.ConnectUsingSettings();
    }

    public override void OnConnectedToMaster()
    {
        SetState(NetState.Connected, "Connected to master server, joining lobby...");
        PhotonNetwork.JoinLobby();
    }

    public override void OnJoinedLobby()
    {
        SetState(NetState.InLobby, "In lobby");
    }

    public override void OnDisconnected(DisconnectCause cause)
    {
        SetState(NetState.Failed, "Disconnected: " + cause);
    }

    public override void OnJoinRoomFailed(short returnCode, string message)
    {
        SetState(NetState.InLobby, "Join failed: " + message);
        JoinFailedEvent?.Invoke();
    }

    public override void OnCreateRoomFailed(short returnCode, string message)
    {
        SetState(NetState.InLobby, "Create failed: " + message);
        // the room name may be left over from a previous session that was killed: join it instead
        if (!PhotonNetwork.InRoom && !string.IsNullOrEmpty(_lastRoomName)) PhotonNetwork.JoinRoom(_lastRoomName);
    }

    public override void OnRoomListUpdate(List<RoomInfo> roomList)
    {
        foreach (var r in roomList)
        {
            int idx = _rooms.FindIndex(x => x.Name == r.Name);
            if (r.RemovedFromList)
            {
                if (idx >= 0) _rooms.RemoveAt(idx);
            }
            else if (idx >= 0) _rooms[idx] = r;
            else _rooms.Add(r);
        }
        RoomListChanged?.Invoke();
    }

    // ---------------------------------------------------------------- rooms

    public void CreateRoom(string roomName)
    {
        if (!PhotonNetwork.IsConnectedAndReady)
        {
            SetState(NetState.Failed, "Not connected yet - wait for the lobby.");
            return;
        }
        if (string.IsNullOrWhiteSpace(roomName)) roomName = PlayerName + "'s room";

        var props = new ExitGames.Client.Photon.Hashtable { { roomPropertyMapKey, 0 } };
        var options = new RoomOptions
        {
            MaxPlayers = (byte)Mathf.Clamp(maxPlayers, 2, 20),
            IsVisible = true,
            IsOpen = true,
            CustomRoomProperties = props,
            CustomRoomPropertiesForLobby = new[] { roomPropertyMapKey }
        };
        _lastRoomName = roomName;
        SetState(NetState.InLobby, "Creating room " + roomName + "...");
        PhotonNetwork.CreateRoom(roomName, options);
    }

    public void JoinRoom(string roomName)
    {
        if (!PhotonNetwork.IsConnectedAndReady) return;
        SetState(NetState.InLobby, "Joining " + roomName + "...");
        PhotonNetwork.JoinRoom(roomName);
    }

    public void JoinRandomRoom()
    {
        if (!PhotonNetwork.IsConnectedAndReady) return;
        SetState(NetState.InLobby, "Finding a room...");
        PhotonNetwork.JoinRandomRoom();
    }

    public override void OnJoinRandomFailed(short returnCode, string message)
    {
        CreateRoom(PlayerName + "'s room");
    }

    public override void OnJoinedRoom()
    {
        MapIndex = 0;
        if (PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(roomPropertyMapKey, out object v))
            MapIndex = Mathf.Clamp((int)v, 0, mapScenes.Length - 1);

        SetState(NetState.InRoom, "In room " + PhotonNetwork.CurrentRoom.Name);
        LoadMap(MapIndex);
    }

    public override void OnLeftRoom()
    {
        SetState(NetState.InLobby, "Left the room");
        SceneManager.LoadScene(menuScene);
    }

    public void LeaveRoom()
    {
        if (PhotonNetwork.InRoom) PhotonNetwork.LeaveRoom();
        else SceneManager.LoadScene(menuScene);
    }

    public void LoadMap(int index)
    {
        index = Mathf.Clamp(index, 0, mapScenes.Length - 1);
        MapIndex = index;
        if (PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient)
            PhotonNetwork.CurrentRoom.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { roomPropertyMapKey, index } });
        PhotonNetwork.LoadLevel(mapScenes[index]);
    }

    // keep every client on the same map when the master switches
    public override void OnRoomPropertiesUpdate(ExitGames.Client.Photon.Hashtable propertiesThatChanged)
    {
        if (!propertiesThatChanged.ContainsKey(roomPropertyMapKey)) return;
        int target = Mathf.Clamp((int)propertiesThatChanged[roomPropertyMapKey], 0, mapScenes.Length - 1);
        if (target != MapIndex) PhotonNetwork.LoadLevel(mapScenes[target]);
    }

    // ---------------------------------------------------------------- offline testing

    public void StartOfflineTest()
    {
        OfflineTest = true;
        PhotonNetwork.OfflineMode = true;
        PhotonNetwork.NickName = PlayerName;
        MapIndex = 0;
        SetState(NetState.InRoom, "Offline test mode");
        SceneManager.LoadScene(mapScenes[0]);
    }

    public void QuitGame()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    public int Ping => PhotonNetwork.InRoom ? PhotonNetwork.GetPing() : 0;
}
