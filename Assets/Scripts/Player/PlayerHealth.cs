using System.Collections;
using UnityEngine;
using Photon.Pun;
using Photon.Realtime;

/// <summary>
/// Photon health system. The owner of a player is authoritative for its health:
/// other clients request damage through a targeted RPC, then the owner broadcasts
/// the new value by serialization and the death/respawn events by RPC.
/// </summary>
public class PlayerHealth : MonoBehaviourPun
{
    [Header("Health")]
    public float maxHealth = 100f;
    public float currentHealth = 100f;
    public float respawnDelay = 3f;

    [Header("Audio")]
    public AudioClip hurtClip;
    public AudioClip deathClip;
    public AudioClip respawnClip;

    public bool IsDead { get; private set; }
    [Header("Spawn protection")]
    public float spawnProtectionSeconds = 1.5f;
    float _protectedUntil;
    public bool IsLocal => photonView.IsMine;

    public System.Action<float, float> HealthChanged;

    PlayerController _controller;
    PlayerSetup _setup;

    void Awake()
    {
        _controller = GetComponent<PlayerController>();
        _setup = GetComponent<PlayerSetup>();
        currentHealth = maxHealth;
    }

    public void ApplyRemoteHealth(float value)
    {
        if (photonView.IsMine) return;
        currentHealth = Mathf.Clamp(value, 0f, maxHealth);
        HealthChanged?.Invoke(currentHealth, maxHealth);
    }

    /// <summary>Entry point used by the shooter: routed to the owner of this player.</summary>
    public void RequestDamage(float damage, int attackerViewId, Vector3 hitPoint)
    {
        if (IsDead) return;
        photonView.RPC(nameof(RpcTakeDamage), photonView.Owner, damage, attackerViewId, hitPoint);
    }

    [PunRPC]
    void RpcTakeDamage(float damage, int attackerViewId, Vector3 hitPoint)
    {
        if (!photonView.IsMine || IsDead) return;
        if (Time.time < _protectedUntil) return;

        currentHealth -= damage;
        HealthChanged?.Invoke(Mathf.Max(0f, currentHealth), maxHealth);
        HUD.NotifyLocalDamage(Mathf.Max(0f, currentHealth) / maxHealth, hitPoint);

        if (AudioService.Instance != null && hurtClip != null)
            AudioService.Instance.Play2D(hurtClip, 0.6f);

        if (currentHealth <= 0f)
            Die(attackerViewId);
    }

    void Die(int attackerViewId)
    {
        IsDead = true;
        currentHealth = 0f;

        photonView.RPC(nameof(RpcOnDeath), RpcTarget.All, attackerViewId);

        // credit the killer (owner of the killer applies it to its own statistics)
        PhotonView killer = PhotonView.Find(attackerViewId);
        if (killer != null && killer.Owner != null)
            killer.RPC(nameof(RpcAwardKill), killer.Owner);

        if (MatchManager.Instance != null)
            MatchManager.Instance.RegisterDeath(this, PhotonNetwork.LocalPlayer);

        StartCoroutine(RespawnRoutine());
    }

    [PunRPC]
    void RpcOnDeath(int attackerViewId)
    {
        if (_setup != null) _setup.SetVisible(false);
        if (photonView.IsMine)
        {
            if (_controller != null) _controller.SetInputEnabled(false);
            string killerName = "an enemy";
            PhotonView killer = PhotonView.Find(attackerViewId);
            if (killer != null && killer.Owner != null) killerName = killer.Owner.NickName;
            HUD.NotifyLocalDeath(killerName, respawnDelay);
            if (AudioService.Instance != null && deathClip != null) AudioService.Instance.Play2D(deathClip, 0.8f);
        }
        else
        {
            HUD.AddKillFeed(ResolveKillerName(attackerViewId), photonView.Owner != null ? photonView.Owner.NickName : "player");
        }
    }

    static string ResolveKillerName(int viewId)
    {
        PhotonView v = PhotonView.Find(viewId);
        return v != null && v.Owner != null ? v.Owner.NickName : "enemy";
    }

    [PunRPC]
    void RpcAwardKill()
    {
        if (!photonView.IsMine) return;
        if (MatchManager.Instance != null) MatchManager.Instance.RegisterKill(PhotonNetwork.LocalPlayer);
        HUD.NotifyHitmarker(true);
    }

    IEnumerator RespawnRoutine()
    {
        yield return new WaitForSeconds(respawnDelay);
        if (!photonView.IsMine) yield break;

        Transform spawn = MatchManager.Instance != null ? MatchManager.Instance.GetRespawnTransform() : null;
        Vector3 pos = spawn != null ? spawn.position : Vector3.up * 2f;
        Quaternion rot = spawn != null ? spawn.rotation : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);

        if (_controller != null) _controller.Teleport(pos, rot);
        else transform.SetPositionAndRotation(pos, rot);

        currentHealth = maxHealth;
        IsDead = false;
        _protectedUntil = Time.time + spawnProtectionSeconds;

        var weapon = GetComponent<PlayerWeapon>();
        if (weapon != null) weapon.RefillAll();

        photonView.RPC(nameof(RpcRespawn), RpcTarget.All, pos, rot);
        HealthChanged?.Invoke(currentHealth, maxHealth);
        HUD.NotifyRespawned();

        if (AudioService.Instance != null && respawnClip != null)
            AudioService.Instance.PlayAt(respawnClip, pos, 0.7f);
    }

    [PunRPC]
    void RpcRespawn(Vector3 position, Quaternion rotation)
    {
        if (_controller != null)
        {
            if (!photonView.IsMine) transform.SetPositionAndRotation(position, rotation);
        }
        else transform.SetPositionAndRotation(position, rotation);

        if (_setup != null) _setup.SetVisible(true);
        if (photonView.IsMine && _controller != null) _controller.SetInputEnabled(true);

        currentHealth = maxHealth;
        IsDead = false;
        HealthChanged?.Invoke(currentHealth, maxHealth);
    }
}
