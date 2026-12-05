using UnityEngine;

/// <summary>
/// Lightweight, allocation friendly shot effects (tracers, impacts, muzzle light) built from
/// primitives so the project needs no extra VFX assets.
/// </summary>
public static class WeaponFX
{
    static Material _emissiveTemplate;
    static Material _additiveTemplate;

    public static Material EmissiveMaterial(Color color)
    {
        var shader = Shader.Find("Unlit/Color");
        if (shader == null) shader = Shader.Find("Standard");
        var m = new Material(shader);
        m.color = color * 2f;
        return m;
    }

    static Material AdditiveTemplate()
    {
        if (_additiveTemplate == null)
        {
            var shader = Shader.Find("Legacy Shaders/Particles/Additive");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            _additiveTemplate = new Material(shader);
        }
        return _additiveTemplate;
    }

    public static void Tracer(Vector3 from, Vector3 to, Color color)
    {
        var go = new GameObject("~Tracer");
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.SetPosition(0, from);
        lr.SetPosition(1, to);
        lr.startWidth = 0.022f;
        lr.endWidth = 0.008f;
        lr.numCapVertices = 2;
        var mat = new Material(AdditiveTemplate());
        mat.color = color;
        lr.material = mat;
        lr.startColor = color;
        lr.endColor = new Color(color.r, color.g, color.b, 0.1f);
        var fade = go.AddComponent<FadeAndDie>();
        fade.Setup(0.07f, lr, mat);
    }

    public static void Impact(Vector3 point, Vector3 normal, Color color)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "~Impact";
        Object.Destroy(go.GetComponent<Collider>());
        go.transform.position = point + normal * 0.02f;
        go.transform.localScale = Vector3.one * 0.09f;
        var r = go.GetComponent<Renderer>();
        var mat = new Material(AdditiveTemplate());
        mat.color = color;
        r.material = mat;
        var fade = go.AddComponent<FadeAndDie>();
        fade.Setup(0.18f, null, mat);
        fade.grow = 2.2f;
    }

    /// <summary>Small helper that fades a material out and destroys its GameObject.</summary>
    public class FadeAndDie : MonoBehaviour
    {
        float _life;
        float _t;
        LineRenderer _line;
        Material _mat;
        public float grow = 1f;
        Vector3 _startScale;

        public void Setup(float life, LineRenderer line, Material mat)
        {
            _life = life;
            _line = line;
            _mat = mat;
            _startScale = transform.localScale;
        }

        void Update()
        {
            _t += Time.deltaTime;
            float k = Mathf.Clamp01(_t / Mathf.Max(0.001f, _life));
            if (_mat != null)
            {
                var c = _mat.color;
                c.a = 1f - k;
                _mat.color = c;
            }
            if (_line != null)
            {
                _line.startWidth = Mathf.Lerp(0.022f, 0f, k);
                _line.endWidth = Mathf.Lerp(0.008f, 0f, k);
            }
            transform.localScale = _startScale * (1f + (grow - 1f) * k);
            if (_t >= _life) Destroy(gameObject);
        }
    }
}
