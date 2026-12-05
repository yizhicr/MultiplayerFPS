using UnityEngine;
using Photon.Pun;

/// <summary>
/// Rotates a world space widget (name tag / health bar) so it always faces the local camera.
/// </summary>
public class Billboard : MonoBehaviour
{
    public bool lockY = true;

    Camera _cam;

    void LateUpdate()
    {
        if (_cam == null)
        {
            var local = PlayerSetup.Local;
            _cam = local != null ? local.playerCamera : Camera.main;
        }
        if (_cam == null) return;

        Vector3 dir = transform.position - _cam.transform.position;
        if (lockY) dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
    }
}
