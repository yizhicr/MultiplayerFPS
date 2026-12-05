using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using Photon.Realtime;

/// <summary>
/// Runs inside a map scene. The master client spawns every player as a Photon room object and
/// hands ownership to that player, so clients that join later still receive every existing
/// player (PUN replays room objects on scene load; plain Instantiate is not replayed).
/// Also owns spawn selection, kill/death stats and the map rotation bonus feature.
/// </summary>
public class MatchManager : MonoBehaviourPunCallbacks
{
    public static MatchManager Instance { get; private set; }

    [Header("Spawn")]
    public Transform[] spawnPoints;
    public string playerPrefabName = "Player";
    public float spawnDelay = 0.8f;

    [Header("Rules")]
    public int killsToWin = 30;
    public float mapRotationSeconds = 240f;

    readonly Dictionary<int, GameObject> _spawned = new Dictionary<int, GameObject>();
    int _nextSpawn;

    void Awake() { Instance = this; }

    void Start()
    {
        if (!PhotonNetwork.InRoom)
        {
            Debug.LogWarning("[MatchManager] not in a room - open the Menu scene to play multiplayer.");
            return;
        }
        if (PhotonNetwork.IsMasterClient) StartCoroutine(SpawnEveryoneRoutine());
    }

    void Update()
    {
        if (PhotonNetwork.InRoom && PhotonNetwork.IsMasterClient && Input.GetKeyDown(KeyCode.M))
        {
            int next = (RoomManager.MapIndex + 1) % Mathf.Max(1, RoomManager.Instance.mapScenes.Length);
            RoomManager.Instance.LoadMap(next);
        }
    }

    IEnumerator SpawnEveryoneRoutine()
    {
        yield return new WaitForSeconds(spawnDelay);
        if (!PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient) yield break;
        foreach (var p in PhotonNetwork.PlayerList) SpawnFor(p);
    }

    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        if (!PhotonNetwork.InRoom || !PhotonNetwork.IsMasterClient) return;
        SpawnFor(newPlayer);
    }

    void SpawnFor(Player player)
    {
        if (player == null) return;
        if (_spawned.TryGetValue(player.ActorNumber, out GameObject existing) && existing != null) return;

        Vector3 pos = GetSpawnPointFor(player.ActorNumber);
        Quaternion rot = GetSpawnRotationFor(player.ActorNumber);
        GameObject go = PhotonNetwork.InstantiateRoomObject(playerPrefabName, pos, rot, 0);
        if (go == null) return;

        var view = go.GetComponent<PhotonView>();
        if (view != null && view.Owner != player) view.TransferOwnership(player);

        _spawned[player.ActorNumber] = go;
    }

    Vector3 GetSpawnPointFor(int actorNumber)
    {
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            int index = Mathf.Max(0, actorNumber - 1) % spawnPoints.Length;
            return spawnPoints[index].position;
        }
        return new Vector3(Random.Range(-8f, 8f), 2f, Random.Range(-8f, 8f));
    }

    Quaternion GetSpawnRotationFor(int actorNumber)
    {
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            int index = Mathf.Max(0, actorNumber - 1) % spawnPoints.Length;
            return spawnPoints[index].rotation;
        }
        return Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
    }

    /// <summary>Respawn point: the spawn farthest away from the other living players.</summary>
    public Transform GetRespawnTransform()
    {
        if (spawnPoints == null || spawnPoints.Length == 0) return null;

        var others = FindObjectsByType<PlayerSetup>(FindObjectsSortMode.None);
        Transform best = spawnPoints[0];
        float bestScore = -1f;

        foreach (var sp in spawnPoints)
        {
            if (sp == null) continue;
            float nearest = 999f;
            foreach (var ps in others)
            {
                if (ps == null || ps.photonView.IsMine) continue;
                if (ps.GetComponent<PlayerHealth>() is PlayerHealth ph && ph.IsDead) continue;
                float d = Vector3.Distance(sp.position, ps.transform.position);
                if (d < nearest) nearest = d;
            }
            if (nearest > bestScore) { bestScore = nearest; best = sp; }
        }
        return best;
    }

    public Vector3 GetSpawnPoint()
    {
        var sp = GetRespawnTransform();
        if (sp != null) return sp.position;
        return new Vector3(Random.Range(-8f, 8f), 2f, Random.Range(-8f, 8f));
    }

    // ---------------------------------------------------------------- stats

    public static int GetKills(Player p)
    {
        if (p == null || p.CustomProperties == null) return 0;
        return p.CustomProperties.TryGetValue("k", out object v) ? (int)v : 0;
    }

    public static int GetDeaths(Player p)
    {
        if (p == null || p.CustomProperties == null) return 0;
        return p.CustomProperties.TryGetValue("d", out object v) ? (int)v : 0;
    }

    public void RegisterKill(Player owner)
    {
        if (owner == null) return;
        int k = GetKills(owner) + 1;
        owner.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { "k", k } });
        HUD.NotifyScore(k, GetDeaths(owner));
    }

    public void RegisterDeath(PlayerHealth health, Player owner)
    {
        if (owner == null) return;
        int d = GetDeaths(owner) + 1;
        owner.SetCustomProperties(new ExitGames.Client.Photon.Hashtable { { "d", d } });
        HUD.NotifyScore(GetKills(owner), d);
    }
}
