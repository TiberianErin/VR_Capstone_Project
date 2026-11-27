using UnityEngine;

/// <summary>A wire source with a color ID and an independent rendered wire tint.</summary>
public class WireIn : WireEndpoint
{
    public Color wireTint = Color.white;

    public WireConnection Connection { get; private set; }
    public bool CanOutput { get { return Connection == null; } }

    public bool TrySetConnection(WireConnection connection)
    {
        if (Connection != null && Connection != connection) return false;
        Connection = connection;
        return true;
    }

    public void ClearConnection(WireConnection connection)
    {
        if (Connection == connection) Connection = null;
    }
}
