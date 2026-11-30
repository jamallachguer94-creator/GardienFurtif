using UnityEngine;

/// <summary>
/// Plays a short spatial impact sound when a loose tabletop object hits
/// the floor or another object after being knocked off a table.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public sealed class TabletopImpactAudio : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float volume = 0.68f;
    [SerializeField, Min(1f)] private float maxDistance = 15f;
    [SerializeField, Min(0.1f)] private float minimumImpactSpeed = 0.85f;
    [SerializeField, Min(0.05f)] private float repeatDelay = 0.22f;

    private static AudioClip sharedImpactClip;

    private AudioSource source;
    private float nextImpactTime;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        if (source == null)
            source = gameObject.AddComponent<AudioSource>();

        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = 0.8f;
        source.maxDistance = maxDistance;

        if (sharedImpactClip == null)
            sharedImpactClip = CreateImpactClip();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision == null ||
            collision.contactCount == 0 ||
            source == null ||
            sharedImpactClip == null ||
            Time.time < nextImpactTime)
            return;

        float impactSpeed = collision.relativeVelocity.magnitude;
        if (impactSpeed < minimumImpactSpeed)
            return;

        nextImpactTime = Time.time + repeatDelay;

        ContactPoint contact = collision.GetContact(0);
        source.pitch = Random.Range(0.88f, 1.16f);
        float impactVolume = volume * Mathf.Clamp01(impactSpeed / 5.5f);
        source.PlayOneShot(sharedImpactClip, impactVolume);

        NoiseEmitter.BroadcastNoise(
            contact.point,
            Mathf.Lerp(3f, 9f, Mathf.Clamp01(impactSpeed / 7f)));
    }

    private static AudioClip CreateImpactClip()
    {
        const int sampleRate = 22050;
        const float duration = 0.34f;
        int sampleCount = Mathf.CeilToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];
        System.Random random = new System.Random(7139);

        for (int i = 0; i < sampleCount; i++)
        {
            float time = i / (float)sampleRate;
            float woodEnvelope = Mathf.Exp(-time * 24f);
            float woodTone = Mathf.Sin(2f * Mathf.PI * 145f * time) * 0.42f;
            float clinkEnvelope = Mathf.Exp(-time * 36f);
            float clinkTone = Mathf.Sin(2f * Mathf.PI * 760f * time) * 0.12f;
            float texture = ((float)random.NextDouble() * 2f - 1f) *
                            Mathf.Exp(-time * 42f) * 0.12f;

            float attack = Mathf.Clamp01(time / 0.0025f);
            float fade = Mathf.Clamp01((duration - time) / 0.035f);
            samples[i] = Mathf.Clamp(
                (woodTone * woodEnvelope + clinkTone * clinkEnvelope + texture) *
                attack * fade,
                -0.85f,
                0.85f);
        }

        AudioClip clip = AudioClip.Create(
            "GardienFurtif_TabletopObjectImpact",
            sampleCount,
            1,
            sampleRate,
            false);

        if (clip == null || !clip.SetData(samples, 0))
        {
            if (clip != null)
                Destroy(clip);
            return null;
        }

        return clip;
    }
}
