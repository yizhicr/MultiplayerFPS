using UnityEngine;
using Photon.Pun;
using Photon.Realtime;

/// <summary>
/// Network state of one player: position, yaw, view pitch, selected weapon and health.
/// Position/rotation are smoothed on remote clients; gameplay RPCs are handled by the
/// other player components (health, weapon, chat).
/// </summary>
public class PlayerNetwork : MonoBehaviourPun, IPunObservable
{
    [Header("Smoothing")]
    public float positionLerp = 14f;
    public float rotationLerp = 16f;

    Vector3 _targetPosition;
    float _targetYaw;
    float _targetPitch;
    byte _targetWeapon;
    byte _targetHealth = 100;

    PlayerController _controller;
    PlayerWeapon _weapon;
    PlayerHealth _health;
    PlayerSetup _setup;

    public float RemotePitch { get; private set; }
    public int RemoteWeaponIndex => _targetWeapon;
    public float RemoteHealth => _targetHealth;

    void Awake()
    {
        _controller = GetComponent<PlayerController>();
        _weapon = GetComponent<PlayerWeapon>();
        _health = GetComponent<PlayerHealth>();
        _setup = GetComponent<PlayerSetup>();
        _targetPosition = transform.position;
        _targetYaw = transform.eulerAngles.y;
    }

    void Update()
    {
        if (photonView.IsMine) return;

        float dt = Time.deltaTime;
        transform.position = Vector3.Lerp(transform.position, _targetPosition, 1f - Mathf.Exp(-positionLerp * dt));
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, _targetYaw, 0f), 1f - Mathf.Exp(-rotationLerp * dt));
        RemotePitch = Mathf.Lerp(RemotePitch, _targetPitch, 1f - Mathf.Exp(-rotationLerp * dt));

        if (_health != null) _health.ApplyRemoteHealth(_targetHealth);
        if (_weapon != null) _weapon.SetRemoteWeapon(_targetWeapon);
    }

    public void OnPhotonSerializeView(PhotonStream stream, PhotonMessageInfo info)
    {
        if (stream.IsWriting)
        {
            stream.SendNext(transform.position);
            stream.SendNext(transform.eulerAngles.y);
            stream.SendNext(_controller != null ? _controller.Pitch : 0f);
            stream.SendNext((byte)(_weapon != null ? _weapon.CurrentIndex : 0));
            stream.SendNext((byte)(_health != null ? Mathf.Clamp(_health.currentHealth, 0f, 255f) : 100f));
        }
        else
        {
            _targetPosition = (Vector3)stream.ReceiveNext();
            _targetYaw = (float)stream.ReceiveNext();
            _targetPitch = (float)stream.ReceiveNext();
            _targetWeapon = (byte)stream.ReceiveNext();
            _targetHealth = (byte)stream.ReceiveNext();
        }
    }
}
