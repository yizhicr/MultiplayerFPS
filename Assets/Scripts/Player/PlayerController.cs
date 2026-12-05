using UnityEngine;
using Photon.Pun;

/// <summary>
/// First person movement: walking, sprinting, crouching, jumping and mouse look.
/// Only the local owner drives this component; remote copies are moved by <see cref="PlayerNetwork"/>.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviourPun
{
    [Header("Speeds")]
    public float walkSpeed = 5.6f;
    public float sprintSpeed = 8.2f;
    public float crouchSpeed = 2.8f;
    public float acceleration = 14f;

    [Header("Jump / gravity")]
    public float jumpHeight = 1.35f;
    public float gravity = -22f;
    public float coyoteTime = 0.12f;

    [Header("Look")]
    public float mouseSensitivity = 2.1f;
    public float maxPitch = 85f;
    public Transform cameraHolder;

    [Header("Crouch")]
    public float standHeight = 1.8f;
    public float crouchHeight = 1.15f;

    [Header("Audio")]
    public AudioClip[] footstepClips;
    public float stepDistance = 2.2f;

    // state readable by other systems
    public float Pitch { get; private set; }
    public float Yaw => transform.eulerAngles.y;
    public bool IsGrounded { get; private set; }
    public bool IsCrouching { get; private set; }
    public bool IsSprinting { get; private set; }
    public Vector3 Velocity => new Vector3(_horizontalVelocity.x, _verticalVelocity, _horizontalVelocity.z);
    public float VerticalSpeed => _verticalVelocity;

    CharacterController _cc;
    Vector3 _horizontalVelocity;
    float _verticalVelocity;
    float _lastGroundedTime;
    float _stepAccum;
    bool _jumpQueued;
    bool _crouchHeld;

    // procedural recoil that weapons push into the view
    float _recoilPitch;
    float _recoilYaw;

    public bool InputEnabled { get; set; } = true;

    void Awake()
    {
        _cc = GetComponent<CharacterController>();
        _cc.height = standHeight;
        _cc.center = new Vector3(0f, standHeight * 0.5f, 0f);
    }

    void Start()
    {
        if (!photonView.IsMine)
        {
            enabled = false;
            return;
        }
        OnBecameLocal();
    }

    /// <summary>Called when this copy becomes the player we control (also after ownership transfer).</summary>
    public void OnBecameLocal()
    {
        Pitch = 0f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        _horizontalVelocity = Vector3.zero;
        _verticalVelocity = 0f;
    }

    void Update()
    {
        if (!photonView.IsMine) return;

        float dt = Time.deltaTime;
        Look(dt);
        GroundCheck();

        if (InputEnabled)
        {
            if (Input.GetKeyDown(KeyCode.Space) && (IsGrounded || Time.time - _lastGroundedTime < coyoteTime))
                _jumpQueued = true;
            _crouchHeld = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
        }
        else
        {
            _jumpQueued = false;
            _crouchHeld = false;
        }

        HandleCrouch(dt);
        Move(dt);
        Footsteps(dt);
    }

    void Look(float dt)
    {
        if (!InputEnabled)
        {
            _recoilPitch = Mathf.Lerp(_recoilPitch, 0f, dt * 9f);
            _recoilYaw = Mathf.Lerp(_recoilYaw, 0f, dt * 9f);
            ApplyLook();
            return;
        }

        float mx = Input.GetAxisRaw("Mouse X") * mouseSensitivity;
        float my = Input.GetAxisRaw("Mouse Y") * mouseSensitivity;

        transform.Rotate(0f, mx, 0f, Space.Self);

        Pitch = Mathf.Clamp(Pitch - my, -maxPitch, maxPitch);

        _recoilPitch = Mathf.Lerp(_recoilPitch, 0f, dt * 9f);
        _recoilYaw = Mathf.Lerp(_recoilYaw, 0f, dt * 9f);

        ApplyLook();
    }

    void ApplyLook()
    {
        if (cameraHolder == null) return;
        cameraHolder.localRotation = Quaternion.Euler(
            -Mathf.Clamp(Pitch + _recoilPitch, -maxPitch - 5f, maxPitch + 5f),
            _recoilYaw,
            0f);
    }

    /// <summary>Kick the view. Positive pitch value moves the view up.</summary>
    public void AddRecoil(float up, float side)
    {
        _recoilPitch -= up;
        _recoilYaw += side;
    }

    void GroundCheck()
    {
        IsGrounded = _cc.isGrounded;
        if (IsGrounded) _lastGroundedTime = Time.time;
    }

    void HandleCrouch(float dt)
    {
        bool want = _crouchHeld;
        if (want && !IsCrouching)
        {
            IsCrouching = true;
            _cc.height = crouchHeight;
            _cc.center = new Vector3(0f, crouchHeight * 0.5f, 0f);
            if (cameraHolder) cameraHolder.localPosition = new Vector3(0f, crouchHeight - 0.15f, 0f);
        }
        else if (!want && IsCrouching)
        {
            // only stand up when there is room above
            if (Physics.Raycast(transform.position + Vector3.up * 0.2f, Vector3.up, out RaycastHit hit, standHeight - 0.2f))
                return;
            IsCrouching = false;
            _cc.height = standHeight;
            _cc.center = new Vector3(0f, standHeight * 0.5f, 0f);
            if (cameraHolder) cameraHolder.localPosition = new Vector3(0f, 1.62f, 0f);
        }
    }

    void Move(float dt)
    {
        float ix = InputEnabled ? Input.GetAxisRaw("Horizontal") : 0f;
        float iz = InputEnabled ? Input.GetAxisRaw("Vertical") : 0f;
        Vector3 input = new Vector3(ix, 0f, iz);
        if (input.sqrMagnitude > 1f) input.Normalize();

        IsSprinting = InputEnabled && Input.GetKey(KeyCode.LeftShift) && iz > 0.1f && !IsCrouching;

        float targetSpeed = IsCrouching ? crouchSpeed : (IsSprinting ? sprintSpeed : walkSpeed);
        Vector3 wish = transform.TransformDirection(input) * targetSpeed;

        _horizontalVelocity = Vector3.Lerp(_horizontalVelocity, wish, 1f - Mathf.Exp(-acceleration * dt));

        if (IsGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
        if (_jumpQueued && IsGrounded)
        {
            _verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
            _jumpQueued = false;
        }
        _jumpQueued = false;

        _verticalVelocity += gravity * dt;
        _verticalVelocity = Mathf.Max(_verticalVelocity, -45f);

        Vector3 motion = _horizontalVelocity * dt + Vector3.up * (_verticalVelocity * dt);
        _cc.Move(motion);

        // keep the body upright
        var e = transform.eulerAngles;
        transform.rotation = Quaternion.Euler(0f, e.y, 0f);
    }

    void Footsteps(float dt)
    {
        if (!IsGrounded) return;
        float speed = _horizontalVelocity.magnitude;
        if (speed < 0.6f) return;

        _stepAccum += speed * dt;
        float interval = IsCrouching ? stepDistance * 1.6f : (IsSprinting ? stepDistance * 0.75f : stepDistance);
        if (_stepAccum < interval) return;
        _stepAccum = 0f;

        if (footstepClips != null && footstepClips.Length > 0)
        {
            var clip = footstepClips[Random.Range(0, footstepClips.Length)];
            if (clip != null && AudioService.Instance != null)
                AudioService.Instance.PlayAt(clip, transform.position, 0.35f);
        }

        if (photonView.IsMine)
            photonView.RPC(nameof(RpcFootstep), RpcTarget.Others, transform.position);
    }

    [PunRPC]
    void RpcFootstep(Vector3 position)
    {
        if (photonView.IsMine) return;
        if (footstepClips != null && footstepClips.Length > 0 && AudioService.Instance != null)
            AudioService.Instance.PlayAt(footstepClips[Random.Range(0, footstepClips.Length)], position, 0.3f);
    }

    public void SetInputEnabled(bool enabledNow)
    {
        InputEnabled = enabledNow;
        if (!enabledNow) _horizontalVelocity = Vector3.zero;
    }

    public void Teleport(Vector3 position, Quaternion rotation)
    {
        _cc.enabled = false;
        transform.position = position;
        transform.rotation = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
        _cc.enabled = true;
        _horizontalVelocity = Vector3.zero;
        _verticalVelocity = 0f;
    }
}
