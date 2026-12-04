using UnityEngine;
using UnityEngine.Events;

/// <summary>A wire destination that accepts one connection and reports matching IDs.</summary>
public class WireOut : WireEndpoint
{
    public UnityEvent onSuccess = new UnityEvent();
    public UnityEvent onSuccessDisconnect = new UnityEvent();
    public AudioSource audioSource;
    public AudioClip correctConnectionClip;
    public AudioClip incorrectConnectionClip;
    public AudioClip disconnectClip;
    public ParticleSystem connectionParticles;

    public WireConnection Connection { get; private set; }
    public bool IsSuccessfulConnection { get; private set; }
    public bool CanReceive { get { return Connection == null; } }

    void Awake()
    {
        if (audioSource == null) audioSource = GetComponent<AudioSource>();
        if (audioSource == null) audioSource = GetComponentInParent<AudioSource>();
        if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
    }

    public bool TrySetConnection(WireConnection connection, bool invokeSuccess = true)
    {
        if (Connection != null && Connection != connection) return false;
        bool newlyConnected = Connection == null && connection != null;
        Connection = connection;
        IsSuccessfulConnection = connection != null && connection.Source != null &&
                                string.Equals(connection.Source.ID, ID, System.StringComparison.Ordinal);
        if (newlyConnected)
        {
            PlayConnectionEffects(IsSuccessfulConnection ? correctConnectionClip : incorrectConnectionClip);
            if (invokeSuccess && IsSuccessfulConnection && onSuccess != null) onSuccess.Invoke();
        }
        return true;
    }

    public void ClearConnection(WireConnection connection)
    {
        if (Connection != connection) return;
        bool wasSuccessful = IsSuccessfulConnection;
        Connection = null;
        IsSuccessfulConnection = false;
        PlayConnectionEffects(disconnectClip);
        if (wasSuccessful && onSuccessDisconnect != null) onSuccessDisconnect.Invoke();
    }

    void PlayConnectionEffects(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
        if (connectionParticles != null) connectionParticles.Play();
    }
}
