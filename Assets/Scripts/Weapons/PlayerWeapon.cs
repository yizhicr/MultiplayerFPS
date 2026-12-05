using System.Collections;
using UnityEngine;
using Photon.Pun;

/// <summary>
/// Weapon system: loadout, firing, recoil, ammo + reloading, procedural sway and weapon
/// switching. The local owner fires and tells every other client about the selected weapon
/// and the shot effects through RPCs (see RpcSetWeapon / RpcShotFx).
/// </summary>
public class PlayerWeapon : MonoBehaviourPun
{
    [Header("Loadout")]
    public WeaponData[] loadout;
    public int startingIndex = 0;

    [Header("References")]
    public Transform weaponHolder;
    public Camera playerCamera;
    public PlayerController controller;

    [Header("Feel")]
    public float swayAmount = 0.022f;
    public float swayMax = 0.05f;
    public float bobAmount = 0.012f;
    public float bobSpeed = 9f;
    public float kickBack = 0.06f;
    public float aimFov = 52f;
    public float hipFov = 68f;
    public float spreadPerShot = 0.45f;
    public float spreadMax = 6f;
    public float spreadRecovery = 6f;

    public int CurrentIndex => _index;
    public WeaponData Current => (loadout != null && loadout.Length > 0) ? loadout[Mathf.Clamp(_index, 0, loadout.Length - 1)] : null;
    public int CurrentAmmo => (_mag != null && _index < _mag.Length) ? _mag[_index] : 0;
    public bool IsReloading => _reloading;
    public bool IsAiming { get; private set; }

    int _index;
    int[] _mag;
    GameObject _model;
    bool _reloading;
    float _nextFireTime;
    float _spread;
    float _aimBlend;
    float _reloadTimer;
    Vector3 _kick;
    Vector3 _sway;
    float _bobTime;
    GameObject _muzzleFlash;
    Light _muzzleLight;

    const string MuzzleName = "Muzzle";

    void Start()
    {
        if (loadout == null || loadout.Length == 0)
        {
            Debug.LogError("[PlayerWeapon] no loadout assigned");
            return;
        }

        _mag = new int[loadout.Length];
        for (int i = 0; i < loadout.Length; i++) _mag[i] = loadout[i].magazineSize;

        SetIndex(startingIndex, false);
        if (photonView.IsMine) OnBecameLocal();
    }

    /// <summary>Local player initialisation; also called if ownership is transferred after spawn.</summary>
    public void OnBecameLocal()
    {
        if (loadout == null || loadout.Length == 0) return;
        if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>(true);
        if (playerCamera != null) playerCamera.fieldOfView = hipFov;
        SetIndex(_index, false);
        HUD.NotifyWeaponChanged(Current, CurrentAmmo);
    }

    void Update()
    {
        if (!photonView.IsMine) return;

        HandleInput();
        UpdateVisuals(Time.deltaTime);
        _spread = Mathf.MoveTowards(_spread, 0f, spreadRecovery * Time.deltaTime);
    }

    void HandleInput()
    {
        if (PlayerSetup.Local == null) return;
        bool canAct = PlayerSetup.Local != null && !GetComponent<PlayerHealth>().IsDead;

        if (!canAct) return;

        // weapon switching: number keys and mouse wheel
        for (int i = 0; i < Mathf.Min(loadout.Length, 9); i++)
            if (Input.GetKeyDown(KeyCode.Alpha1 + i) && i != _index) SetIndex(i, true);

        float scroll = Input.mouseScrollDelta.y;
        if (Mathf.Abs(scroll) > 0.1f)
        {
            int dir = scroll > 0f ? -1 : 1;
            int next = (_index + dir + loadout.Length) % loadout.Length;
            SetIndex(next, true);
        }

        IsAiming = Input.GetMouseButton(1) && !_reloading;
        _aimBlend = Mathf.MoveTowards(_aimBlend, IsAiming ? 1f : 0f, Time.deltaTime * 8f);
        if (playerCamera != null) playerCamera.fieldOfView = Mathf.Lerp(hipFov, aimFov, _aimBlend);

        if (Input.GetKeyDown(KeyCode.R)) StartReload();

        var w = Current;
        if (w == null) return;

        bool trigger = w.automatic ? (Input.GetMouseButton(0) || Input.GetKey(KeyCode.F)) : (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.F));
        if (trigger && Time.time >= _nextFireTime && !_reloading) TryFire();
    }

    void TryFire()
    {
        var w = Current;
        if (w == null) return;

        if (CurrentAmmo <= 0)
        {
            _nextFireTime = Time.time + 0.25f;
            if (AudioService.Instance != null && w.emptyClip != null)
                AudioService.Instance.PlayAt(w.emptyClip, transform.position, 0.6f);
            HUD.NotifyAmmoChanged(CurrentAmmo, w.magazineSize, true);
            return;
        }

        _mag[_index]--;
        _nextFireTime = Time.time + 1f / Mathf.Max(0.01f, w.fireRate);

        // recoil: kick the view up, bloom the spread
        if (controller != null)
        {
            controller.AddRecoil(w.recoilUp * Random.Range(0.85f, 1.15f), Random.Range(-w.recoilSide, w.recoilSide));
        }
        _kick += new Vector3(0f, 0f, -w.recoilKick) + new Vector3(0.004f, Random.Range(-0.002f, 0.002f), 0f);
        _spread = Mathf.Min(spreadMax, _spread + spreadPerShot);

        Vector3 muzzle = GetMuzzlePosition();
        photonView.RPC(nameof(RpcShotFx), RpcTarget.Others, muzzle, playerCamera != null ? playerCamera.transform.forward : transform.forward);

        if (AudioService.Instance != null && w.shootClip != null)
            AudioService.Instance.PlayAt(w.shootClip, muzzle, 0.75f);

        ShowMuzzleFlash();

        Transform cam = playerCamera != null ? playerCamera.transform : transform;
        float baseSpread = w.spread + _spread;
        int pellets = Mathf.Max(1, w.pellets);

        int hitPlayer = 0;
        for (int p = 0; p < pellets; p++)
        {
            Vector3 dir = cam.forward;
            float spreadRad = baseSpread * Mathf.Deg2Rad;
            dir += cam.right * Random.Range(-spreadRad, spreadRad) + cam.up * Random.Range(-spreadRad, spreadRad);
            dir.Normalize();

            if (FireRay(cam.position, dir, w, muzzle)) hitPlayer++;
        }

        if (hitPlayer > 0) HUD.NotifyHitmarker(false);
        HUD.NotifyAmmoChanged(CurrentAmmo, w.magazineSize, CurrentAmmo == 0);

        if (CurrentAmmo == 0) StartReload();
    }

    bool FireRay(Vector3 origin, Vector3 dir, WeaponData w, Vector3 muzzle)
    {
        var hits = Physics.RaycastAll(origin, dir, w.range, ~0, QueryTriggerInteraction.Ignore);
        if (hits == null || hits.Length == 0)
        {
            WeaponFX.Tracer(muzzle, origin + dir * w.range, Color.yellow);
            return false;
        }

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (var hit in hits)
        {
            if (hit.collider == null) continue;
            if (hit.collider.transform.root == transform.root) continue;

            var health = hit.collider.GetComponentInParent<PlayerHealth>();
            if (health != null)
            {
                if (!health.IsDead)
                {
                    WeaponFX.Tracer(muzzle, hit.point, new Color(1f, 0.85f, 0.3f));
                    WeaponFX.Impact(hit.point, hit.normal, new Color(1f, 0.25f, 0.2f));
                    health.RequestDamage(w.damage, photonView.ViewID, hit.point);
                    return true;
                }
                continue;
            }

            WeaponFX.Tracer(muzzle, hit.point, new Color(1f, 0.95f, 0.7f));
            WeaponFX.Impact(hit.point, hit.normal, new Color(1f, 0.8f, 0.45f));
            if (AudioService.Instance != null)
                AudioService.Instance.PlayAt(null, hit.point, 0f);
            return false;
        }
        return false;
    }

    /// <summary>Resets every magazine and reselects the first weapon after a respawn.</summary>
    public void RefillAll()
    {
        if (_mag == null || loadout == null) return;
        for (int i = 0; i < _mag.Length && i < loadout.Length; i++) _mag[i] = loadout[i].magazineSize;
        _reloading = false;
        _spread = 0f;
        SetIndex(startingIndex, true);
        HUD.NotifyAmmoChanged(CurrentAmmo, Current != null ? Current.magazineSize : 0, false);
    }

    public void StartReload()
    {
        var w = Current;
        if (w == null || _reloading || _mag[_index] >= w.magazineSize) return;
        StartCoroutine(ReloadRoutine(w));
    }

    IEnumerator ReloadRoutine(WeaponData w)
    {
        _reloading = true;
        _reloadTimer = w.reloadTime;

        if (AudioService.Instance != null && w.reloadClip != null)
            AudioService.Instance.PlayAt(w.reloadClip, transform.position, 0.7f);

        // lower the weapon, wait, raise it again
        float t = 0f;
        while (t < 0.18f)
        {
            t += Time.deltaTime;
            _kick += Vector3.down * Time.deltaTime * 0.6f;
            yield return null;
        }

        float wait = Mathf.Max(0.1f, w.reloadTime - 0.3f);
        float e = 0f;
        while (e < wait && _reloading)
        {
            e += Time.deltaTime;
            yield return null;
        }

        if (!_reloading) yield break;

        _mag[_index] = w.magazineSize;
        _reloading = false;
        HUD.NotifyAmmoChanged(CurrentAmmo, w.magazineSize, false);
        HUD.NotifyReloaded();
    }

    public void SetIndex(int index, bool announce)
    {
        if (loadout == null || loadout.Length == 0) return;
        index = Mathf.Clamp(index, 0, loadout.Length - 1);

        _index = index;
        _spread = 0f;
        _nextFireTime = 0f;
        StopAllCoroutines();
        _reloading = false;

        BuildModel();

        if (photonView.IsMine)
        {
            HUD.NotifyWeaponChanged(Current, CurrentAmmo);
            if (announce)
                photonView.RPC(nameof(RpcSetWeapon), RpcTarget.Others, index);
        }
    }

    /// <summary>Called from PlayerNetwork so late joiners see the correct weapon.</summary>
    public void SetRemoteWeapon(byte index)
    {
        if (photonView.IsMine) return;
        if (index == _index && _model != null) return;
        _index = Mathf.Clamp(index, 0, Mathf.Max(0, loadout.Length - 1));
        BuildModel();
    }

    void BuildModel()
    {
        if (_model != null) Destroy(_model);
        _muzzleFlash = null;
        _muzzleLight = null;
        if (weaponHolder == null) return;

        var w = Current;
        if (w == null || w.modelPrefab == null) return;

        _model = Instantiate(w.modelPrefab, weaponHolder);
        _model.name = w.displayName;
        _model.transform.localPosition = w.localPosition;
        _model.transform.localRotation = Quaternion.Euler(w.localEuler);
        _model.transform.localScale = Vector3.one * w.modelScale;

        StripColliders(_model);
        _muzzleFlash = BuildMuzzleFlash(_model);
    }

    static void StripColliders(GameObject go)
    {
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
    }

    GameObject BuildMuzzleFlash(GameObject model)
    {
        var flash = new GameObject("MuzzleFlash");
        flash.transform.SetParent(model.transform, false);
        flash.transform.localPosition = new Vector3(0f, 0.03f, 0.35f);

        var light = flash.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.75f, 0.35f);
        light.range = 6f;
        light.intensity = 0f;
        _muzzleLight = light;

        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.name = "Bulb";
        sphere.transform.SetParent(flash.transform, false);
        sphere.transform.localScale = Vector3.one * 0.06f;
        Destroy(sphere.GetComponent<Collider>());
        var r = sphere.GetComponent<Renderer>();
        r.material = WeaponFX.EmissiveMaterial(new Color(1f, 0.7f, 0.3f));
        r.enabled = false;

        flash.SetActive(false);
        return flash;
    }

    void ShowMuzzleFlash()
    {
        if (_muzzleFlash == null) return;
        StopCoroutine(nameof(MuzzleFlashRoutine));
        StartCoroutine(nameof(MuzzleFlashRoutine));
    }

    IEnumerator MuzzleFlashRoutine()
    {
        if (_muzzleFlash == null) yield break;
        _muzzleFlash.SetActive(true);
        var bulb = _muzzleFlash.transform.Find("Bulb");
        if (bulb != null) bulb.GetComponent<Renderer>().enabled = true;
        if (_muzzleLight != null) _muzzleLight.intensity = 2.2f;
        yield return new WaitForSeconds(0.045f);
        if (_muzzleLight != null) _muzzleLight.intensity = 0f;
        if (bulb != null) bulb.GetComponent<Renderer>().enabled = false;
        if (_muzzleFlash != null) _muzzleFlash.SetActive(false);
    }

    Vector3 GetMuzzlePosition()
    {
        if (_model != null) return _model.transform.position + _model.transform.forward * 0.4f;
        return transform.position + Vector3.up * 1.5f;
    }

    void UpdateVisuals(float dt)
    {
        if (_model == null) return;
        var w = Current;
        if (w == null) return;

        // recursive spring for the recoil kick
        _kick = Vector3.Lerp(_kick, Vector3.zero, 1f - Mathf.Exp(-12f * dt));

        // procedural sway from mouse motion
        float mx = Input.GetAxisRaw("Mouse X");
        float my = Input.GetAxisRaw("Mouse Y");
        Vector3 targetSway = new Vector3(Mathf.Clamp(-mx * swayAmount, -swayMax, swayMax),
                                         Mathf.Clamp(-my * swayAmount, -swayMax, swayMax), 0f);
        _sway = Vector3.Lerp(_sway, targetSway, 1f - Mathf.Exp(-10f * dt));

        // head bob while moving
        float speed = controller != null ? controller.Velocity.magnitude : 0f;
        float moveBlend = Mathf.Clamp01(speed / 6f);
        _bobTime += dt * bobSpeed * (0.4f + moveBlend);
        Vector3 bob = new Vector3(Mathf.Cos(_bobTime) * bobAmount * moveBlend,
                                  Mathf.Abs(Mathf.Sin(_bobTime)) * bobAmount * moveBlend, 0f);

        Vector3 hipPos = w.localPosition + new Vector3(0.0f, 0f, 0f);
        Vector3 aimPos = new Vector3(0.0f, -0.14f, 0.36f);

        Vector3 pos = Vector3.Lerp(hipPos, aimPos, _aimBlend) + _kick + _sway * (1f - _aimBlend * 0.7f) + bob;
        _model.transform.localPosition = Vector3.Lerp(_model.transform.localPosition, pos, 1f - Mathf.Exp(-18f * dt));
        _model.transform.localRotation = Quaternion.Slerp(
            _model.transform.localRotation,
            Quaternion.Euler(w.localEuler + new Vector3(-_kick.z * 220f, _sway.x * 220f, _sway.y * 180f)),
            1f - Mathf.Exp(-18f * dt));

        if (_reloading) _model.transform.localRotation *= Quaternion.Euler(-25f, 0f, 12f);
    }

    public void SetWeaponVisible(bool visible)
    {
        if (_model != null) _model.SetActive(visible);
    }

    [PunRPC]
    void RpcSetWeapon(int index)
    {
        if (photonView.IsMine) return;
        _index = Mathf.Clamp(index, 0, Mathf.Max(0, loadout.Length - 1));
        BuildModel();
    }

    [PunRPC]
    void RpcShotFx(Vector3 muzzle, Vector3 forward)
    {
        if (photonView.IsMine) return;
        var w = Current;
        WeaponFX.Tracer(muzzle, muzzle + forward * 30f, new Color(1f, 0.85f, 0.4f));
        if (AudioService.Instance != null && w != null && w.shootClip != null)
            AudioService.Instance.PlayAt(w.shootClip, muzzle, 0.55f);
    }
}
