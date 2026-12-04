using UnityEngine;

/// <summary>Uses a held wirecutter's trigger press and release to create or move wires.</summary>
public class WireCutters : MonoBehaviour
{
    public float pointerRadius = 0.09f;
    public float wireWidth = 0.006f;
    public Transform wirecutterTip;

    Item cutterItem;
    LineRenderer previewLine;
    WireIn pendingSource;
    WireConnection pendingConnection;
    bool triggerWasHeld;

    void OnDestroy()
    {
        if (previewLine != null && previewLine.material != null) Destroy(previewLine.material);
    }

    void OnDisable()
    {
        if (pendingConnection != null) CancelPull();
        SetAllIndicators(false, false);
        triggerWasHeld = false;
    }

    void Awake()
    {
        cutterItem = GetComponentInParent<Item>();
        if (wirecutterTip == null) wirecutterTip = FindNamedChild("Wirecutter");
        if (wirecutterTip == null)
        {
            wirecutterTip = transform;
            Debug.LogWarning("WireCutters could not find a child named 'Wirecutter'; using its own transform as the pointer.", this);
        }
        GameObject preview = new GameObject("Wire Pull Preview");
        preview.transform.SetParent(transform, false);
        previewLine = preview.AddComponent<LineRenderer>();
        previewLine.useWorldSpace = true;
        previewLine.positionCount = 2;
        previewLine.startWidth = wireWidth;
        previewLine.endWidth = wireWidth;
        previewLine.enabled = false;
    }

    void Update()
    {
        VRHandGrabber hand = cutterItem != null ? cutterItem.HeldBy : null;
        bool held = hand != null;
        bool triggerHeld = held && hand.TriggerHeld;
        Vector3 pointerPosition = wirecutterTip.position;

        if (!held)
        {
            if (pendingConnection != null) CancelPull();
            SetAllIndicators(false, false);
            triggerWasHeld = false;
            return;
        }

        if (pendingConnection == null)
        {
            SetAllIndicators(true, false);
            if (triggerHeld && !triggerWasHeld) BeginPull(pointerPosition);
        }
        else
        {
            SetAllIndicators(false, true);
            UpdatePreview(pointerPosition);
            if (!triggerHeld && triggerWasHeld) FinishPull(pointerPosition);
        }

        triggerWasHeld = triggerHeld;
    }

    void BeginPull(Vector3 pointerPosition)
    {
        WireOut occupiedOutput = FindNearestConnectedOutput(pointerPosition);
        if (occupiedOutput != null)
        {
            pendingConnection = occupiedOutput.Connection;
            if (pendingConnection == null) return;
            pendingSource = pendingConnection.Source;
            pendingConnection.DetachDestination();
        }
        else
        {
            pendingSource = FindNearestAvailableInput(pointerPosition);
            if (pendingSource == null) return;
            pendingConnection = WireConnection.Create(pendingSource);
            if (pendingConnection == null)
            {
                pendingSource = null;
                return;
            }
        }

        previewLine.startColor = pendingSource.wireTint;
        previewLine.endColor = pendingSource.wireTint;
        previewLine.startWidth = wireWidth;
        previewLine.endWidth = wireWidth;
        Shader shader = Shader.Find("Sprites/Default");
        if (previewLine.material == null && shader != null) previewLine.material = new Material(shader);
        previewLine.enabled = true;
    }

    void FinishPull(Vector3 pointerPosition)
    {
        WireOut destination = FindNearestAvailableOutput(pointerPosition);
        if (destination != null && pendingConnection.TrySetDestination(destination))
        {
            ClearPullState();
            return;
        }

        CancelPull();
    }

    void CancelPull()
    {
        if (pendingConnection != null) pendingConnection.DestroyConnection();
        ClearPullState();
    }

    void ClearPullState()
    {
        pendingConnection = null;
        pendingSource = null;
        previewLine.enabled = false;
    }

    void UpdatePreview(Vector3 pointerPosition)
    {
        if (pendingSource == null) return;
        previewLine.SetPosition(0, pendingSource.transform.TransformPoint(pendingSource.indicatorLocalOffset));
        previewLine.SetPosition(1, pointerPosition);
    }

    Transform FindNamedChild(string childName)
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
            if (children[i] != transform && children[i].name == childName) return children[i];
        return null;
    }

    void SetAllIndicators(bool showInputs, bool showOutputs)
    {
        for (int i = 0; i < WireEndpoint.ActiveEndpoints.Count; i++)
        {
            WireEndpoint endpoint = WireEndpoint.ActiveEndpoints[i];
            WireIn input = endpoint as WireIn;
            if (input != null)
            {
                input.SetIndicatorShown(showInputs && input.CanOutput);
                continue;
            }

            WireOut output = endpoint as WireOut;
            if (output != null)
                output.SetIndicatorShown(showOutputs ? output.CanReceive : showInputs && !output.CanReceive);
        }
    }

    WireIn FindNearestAvailableInput(Vector3 point)
    {
        WireIn nearest = null;
        float nearestDistance = pointerRadius * pointerRadius;
        for (int i = 0; i < WireEndpoint.ActiveEndpoints.Count; i++)
        {
            WireIn input = WireEndpoint.ActiveEndpoints[i] as WireIn;
            if (input == null || !input.CanOutput) continue;
            float distance = (input.transform.TransformPoint(input.indicatorLocalOffset) - point).sqrMagnitude;
            if (distance <= nearestDistance)
            {
                nearest = input;
                nearestDistance = distance;
            }
        }
        return nearest;
    }

    WireOut FindNearestAvailableOutput(Vector3 point)
    {
        WireOut nearest = null;
        float nearestDistance = pointerRadius * pointerRadius;
        for (int i = 0; i < WireEndpoint.ActiveEndpoints.Count; i++)
        {
            WireOut output = WireEndpoint.ActiveEndpoints[i] as WireOut;
            if (output == null || !output.CanReceive) continue;
            float distance = (output.transform.TransformPoint(output.indicatorLocalOffset) - point).sqrMagnitude;
            if (distance <= nearestDistance)
            {
                nearest = output;
                nearestDistance = distance;
            }
        }
        return nearest;
    }

    WireOut FindNearestConnectedOutput(Vector3 point)
    {
        WireOut nearest = null;
        float nearestDistance = pointerRadius * pointerRadius;
        for (int i = 0; i < WireEndpoint.ActiveEndpoints.Count; i++)
        {
            WireOut output = WireEndpoint.ActiveEndpoints[i] as WireOut;
            if (output == null || output.Connection == null) continue;
            float distance = (output.transform.TransformPoint(output.indicatorLocalOffset) - point).sqrMagnitude;
            if (distance <= nearestDistance)
            {
                nearest = output;
                nearestDistance = distance;
            }
        }
        return nearest;
    }
}
