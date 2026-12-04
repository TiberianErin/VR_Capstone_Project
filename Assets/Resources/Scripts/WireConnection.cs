using UnityEngine;

/// <summary>Rendered connection shared by a WireIn and its currently selected WireOut.</summary>
public class WireConnection : MonoBehaviour
{
    public WireIn Source { get; private set; }
    public WireOut Destination { get; private set; }

    LineRenderer line;

    void OnDestroy()
    {
        if (line != null && line.material != null) Destroy(line.material);
    }

    public static WireConnection Create(WireIn source)
    {
        if (source == null || !source.CanOutput) return null;
        GameObject wireObject = new GameObject("Wire Connection");
        WireConnection connection = wireObject.AddComponent<WireConnection>();
        if (!connection.InitializeSource(source))
        {
            Destroy(wireObject);
            return null;
        }
        return connection;
    }

    bool InitializeSource(WireIn source)
    {
        if (source == null || !source.TrySetConnection(this)) return false;
        Source = source;
        line = gameObject.AddComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.startWidth = 0.006f;
        line.endWidth = 0.006f;
        line.startColor = source.wireTint;
        line.endColor = source.wireTint;
        Shader shader = Shader.Find("Sprites/Default");
        if (shader != null) line.material = new Material(shader);
        line.enabled = false;
        return true;
    }

    public bool TrySetDestination(WireOut destination, bool invokeSuccess = true)
    {
        if (Source == null || destination == null || !destination.TrySetConnection(this, invokeSuccess)) return false;
        if (Destination != null && Destination != destination) Destination.ClearConnection(this);
        Destination = destination;
        line.enabled = true;
        return true;
    }

    public void DetachDestination()
    {
        if (Destination != null) Destination.ClearConnection(this);
        Destination = null;
        if (line != null) line.enabled = false;
    }

    public void DestroyConnection()
    {
        DetachDestination();
        if (Source != null) Source.ClearConnection(this);
        Destroy(gameObject);
    }

    void LateUpdate()
    {
        if (line == null || Source == null || Destination == null) return;
        line.SetPosition(0, Source.transform.TransformPoint(Source.indicatorLocalOffset));
        line.SetPosition(1, Destination.transform.TransformPoint(Destination.indicatorLocalOffset));
    }
}
