using UnityEngine;

/// <summary>
/// Data driven description of one weapon (damage, rate of fire, recoil, ammo, model, sfx).
/// One asset per weapon so the loadout can be extended without touching code.
/// </summary>
[CreateAssetMenu(fileName = "NewWeapon", menuName = "MultiplayerFPS/Weapon Data")]
public class WeaponData : ScriptableObject
{
    [Header("Identity")]
    public string displayName = "Assault Rifle";
    public GameObject modelPrefab;

    [Header("Ballistics")]
    public float damage = 22f;
    [Tooltip("Rounds per second")]
    public float fireRate = 10f;
    public int pellets = 1;
    [Tooltip("Base bullet spread in degrees")]
    public float spread = 0.9f;
    public float range = 150f;
    public bool automatic = true;

    [Header("Recoil")]
    public float recoilUp = 1.3f;
    public float recoilSide = 0.45f;
    public float recoilKick = 0.025f;
    public float recoilRecovery = 9f;

    [Header("Ammo")]
    public int magazineSize = 30;
    public float reloadTime = 1.9f;

    [Header("Audio")]
    public AudioClip shootClip;
    public AudioClip reloadClip;
    public AudioClip emptyClip;

    [Header("Held pose (parented to the camera)")]
    public Vector3 localPosition = new Vector3(0.28f, -0.24f, 0.55f);
    public Vector3 localEuler = new Vector3(0f, 90f, 0f);
    public float modelScale = 1f;
}
