using System.Collections.Generic;
using UnityEngine;

/// <summary>Common scene registration and interaction marker for wire endpoints.</summary>
public abstract class WireEndpoint : MonoBehaviour
{
    public static readonly List<WireEndpoint> ActiveEndpoints = new List<WireEndpoint>();

    public string ID = "default";
    public Color indicatorColor = new Color(1f, 1f, 1f, 0.28f);
    [Min(0.005f)] public float indicatorRadius = 0.06f;
    public Vector3 indicatorLocalOffset;

    GameObject indicatorObject;
    Renderer indicatorRenderer;
    Material indicatorMaterial;
    float indicatorAlpha;
    bool indicatorShown;

    protected virtual void OnEnable()
    {
        if (!ActiveEndpoints.Contains(this)) ActiveEndpoints.Add(this);
    }

    protected virtual void OnDisable()
    {
        ActiveEndpoints.Remove(this);
        SetIndicatorShown(false);
        if (indicatorRenderer != null) indicatorRenderer.enabled = false;
    }

    protected virtual void OnDestroy()
    {
        ActiveEndpoints.Remove(this);
        if (indicatorMaterial != null) Destroy(indicatorMaterial);
        if (indicatorObject != null) Destroy(indicatorObject);
    }

    public void SetIndicatorShown(bool shown)
    {
        indicatorShown = shown;
        if (shown) EnsureIndicator();
    }

    public bool IsPointerOver(Vector3 pointerPosition)
    {
        float radius = Mathf.Max(indicatorRadius, 0.005f) * 1.5f;
        return (transform.TransformPoint(indicatorLocalOffset) - pointerPosition).sqrMagnitude <= radius * radius;
    }

    void Update()
    {
        if (indicatorRenderer == null) return;
        float targetAlpha = indicatorShown ? indicatorColor.a : 0f;
        indicatorAlpha = Mathf.MoveTowards(indicatorAlpha, targetAlpha, Time.deltaTime * 3f);
        Color color = indicatorColor;
        color.a = indicatorAlpha;
        indicatorMaterial.color = color;
        indicatorObject.transform.localPosition = indicatorLocalOffset;
        indicatorObject.transform.localRotation = Quaternion.identity;
        indicatorObject.transform.localScale = Vector3.one * Mathf.Max(indicatorRadius, 0.005f) * 2f;
        if (indicatorAlpha <= 0f && !indicatorShown) indicatorRenderer.enabled = false;
        else indicatorRenderer.enabled = true;
    }

    void EnsureIndicator()
    {
        if (indicatorObject != null) return;
        indicatorObject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        indicatorObject.name = name + " Wire Point";
        indicatorObject.transform.SetParent(transform, false);
        indicatorObject.transform.localPosition = indicatorLocalOffset;
        indicatorObject.transform.localScale = Vector3.one * Mathf.Max(indicatorRadius, 0.005f) * 2f;
        Collider sphereCollider = indicatorObject.GetComponent<Collider>();
        if (sphereCollider != null) Destroy(sphereCollider);
        indicatorRenderer = indicatorObject.GetComponent<Renderer>();
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader != null)
        {
            indicatorMaterial = new Material(shader);
            indicatorRenderer.material = indicatorMaterial;
        }
        else
        {
            indicatorMaterial = indicatorRenderer.material;
        }
        indicatorRenderer.enabled = false;
        indicatorObject.transform.position = transform.TransformPoint(indicatorLocalOffset);
        indicatorObject.transform.rotation = transform.rotation;
    }
}
