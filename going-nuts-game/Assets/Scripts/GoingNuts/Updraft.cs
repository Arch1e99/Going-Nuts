using UnityEngine;

// Going Nuts: a column of rising, swirling air. The player is pushed up (and slightly spun around)
// while inside it, so they can glide into it and gain height for a long glide.
[RequireComponent(typeof(Collider))]
public class Updraft : MonoBehaviour
{
    public float maxUpSpeed = 7f;
    public float liftAcceleration = 35f;
    [Tooltip("Насколько вихрь закручивает белку вокруг оси (м/с²). 0 — не закручивает.")]
    public float swirl = 3f;

    [Header("Звук ветра (подставляется из GN_Audio)")]
    public float windMinDistance = 5f;
    public float windMaxDistance = 40f;

    private AudioSource _wind;

    void Start()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    // called by GameAudio when a wind loop clip is set
    public void SetWindLoop(AudioClip clip, float volume)
    {
        if (clip == null) return;
        if (_wind == null) _wind = gameObject.AddComponent<AudioSource>();
        _wind.clip = clip;
        _wind.loop = true;
        _wind.volume = volume;
        _wind.spatialBlend = 1f;
        _wind.rolloffMode = AudioRolloffMode.Linear;
        _wind.minDistance = windMinDistance;
        _wind.maxDistance = windMaxDistance;
        _wind.playOnAwake = false;
        _wind.Play();
    }

    void OnTriggerStay(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        Rigidbody rb = other.attachedRigidbody;
        if (rb == null) return;
        Vector3 v = rb.linearVelocity;
        if (v.y < maxUpSpeed) v.y = Mathf.Min(maxUpSpeed, v.y + liftAcceleration * Time.fixedDeltaTime);

        if (swirl > 0f)
        {
            Vector3 fromAxis = rb.position - transform.position;
            fromAxis.y = 0f;
            if (fromAxis.sqrMagnitude > 0.01f)
            {
                Vector3 tangent = Vector3.Cross(Vector3.up, fromAxis.normalized);
                v += tangent * swirl * Time.fixedDeltaTime;
            }
        }
        rb.linearVelocity = v;
    }
}
