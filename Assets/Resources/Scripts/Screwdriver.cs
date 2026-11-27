using UnityEngine;

/// <summary>Starts visible screw rotation while this held tool remains against a screw.</summary>
[RequireComponent(typeof(AudioSource))]
public class Screwdriver : MonoBehaviour
{
    public AudioClip screwingClip;
    public AudioClip unscrewingClip;
    public Transform driverTip;
    [Min(0f)] public float tipContactRadius = 0.015f;

    Item screwdriverItem;
    AudioSource audioSource;
    ScrewHoldInPlace[] screws;
    float nextScrewRefresh;

    void Awake()
    {
        screwdriverItem = GetComponentInParent<Item>();
        audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.loop = true;
        if (driverTip == null) driverTip = FindNamedChild("Driver");
        if (driverTip == null)
        {
            driverTip = transform;
            Debug.LogWarning("Screwdriver could not find a child named 'Driver'; using its own transform as the tip.", this);
        }
        RefreshScrews();
    }

    void Update()
    {
        if (Time.time >= nextScrewRefresh) RefreshScrews();

        VRHandGrabber hand = screwdriverItem != null ? screwdriverItem.HeldBy : null;
        bool isHeld = hand != null;
        bool triggerHeld = isHeld && hand.TriggerHeld;
        bool playingScrewing = false;
        bool playingUnscrewing = false;
        for (int i = 0; i < screws.Length; i++)
        {
            ScrewHoldInPlace screw = screws[i];
            if (screw == null) continue;
            bool touching = isHeld && CollidersOverlap(screw);
            screw.SetScrewdriverContact(touching, triggerHeld);
            playingScrewing |= touching && !triggerHeld && screw.IsBeingScrewed;
            playingUnscrewing |= touching && triggerHeld && screw.IsBeingUnscrewed;
        }

        SetLoopingClip(playingUnscrewing ? unscrewingClip : (playingScrewing ? screwingClip : null));
    }

    void RefreshScrews()
    {
        screws = FindObjectsOfType<ScrewHoldInPlace>();
        nextScrewRefresh = Time.time + 0.5f;
    }

    void SetLoopingClip(AudioClip clip)
    {
        if (audioSource.clip == clip) return;
        audioSource.Stop();
        audioSource.clip = clip;
        if (clip != null) audioSource.Play();
    }

    bool CollidersOverlap(ScrewHoldInPlace screw)
    {
        Collider[] screwColliders = screw.GetComponentsInChildren<Collider>();
        float contactRadius = Mathf.Max(0f, tipContactRadius);
        float contactRadiusSquared = contactRadius * contactRadius;
        for (int i = 0; i < screwColliders.Length; i++)
        {
            Collider screwCollider = screwColliders[i];
            if (screwCollider == null || !screwCollider.enabled) continue;
            Vector3 closestPoint = screwCollider.ClosestPoint(driverTip.position);
            if ((closestPoint - driverTip.position).sqrMagnitude <= contactRadiusSquared) return true;
        }
        return false;
    }

    Transform FindNamedChild(string childName)
    {
        Transform[] children = GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
            if (children[i] != transform && children[i].name == childName) return children[i];
        return null;
    }
}
