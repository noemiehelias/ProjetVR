using UnityEngine;

// Son de rotor spatial pour la scène humaine : généré par code (aucun fichier audio),
// joué uniquement quand le joueur est à portée. Tous les réglages audio
// (volume, pitch, distances, Spatial Blend, rolloff) se font sur l'Audio Source.
[RequireComponent(typeof(AudioSource))]
public class HelicopterProximityAudio : MonoBehaviour
{
    [Header("Son du rotor")]
    [Tooltip("Nombre de passages de pales par seconde (le \"wop-wop\").")]
    [SerializeField] private float bladePassFrequency = 11f;

    [Header("Proximité")]
    [Tooltip("Optionnel : sinon la caméra principale est utilisée.")]
    [SerializeField] private Transform listener;
    [Tooltip("Si coché, le son est coupé au-delà de la Max Distance de l'Audio Source.")]
    [SerializeField] private bool pauseWhenOutOfRange = true;

    private const int SampleRate = 44100;
    private const float ClipLength = 2f;
    private const float CrossFadeLength = 0.1f;

    private AudioSource source;

    private void Start()
    {
        source = GetComponent<AudioSource>();

        // Seuls réglages imposés par le script (nécessaires au fonctionnement)
        source.clip = CreateRotorClip();
        source.loop = true;
        source.playOnAwake = false;

        // Tout le reste (volume, pitch, spatialBlend, rolloff, distances,
        // spatialize, doppler) vient de l'Inspector.

        if (listener == null && Camera.main != null)
            listener = Camera.main.transform;

        if (!pauseWhenOutOfRange || listener == null)
            source.Play();
    }

    private void Update()
    {
        if (!pauseWhenOutOfRange || listener == null)
            return;

        float max = source.maxDistance;
        float sqrDist = (listener.position - transform.position).sqrMagnitude;
        bool inRange = sqrDist <= max * max;

        if (inRange && !source.isPlaying) source.Play();
        else if (!inRange && source.isPlaying) source.Pause();
    }

    private AudioClip CreateRotorClip()
    {
        int length = Mathf.RoundToInt(SampleRate * ClipLength);
        int fade = Mathf.RoundToInt(SampleRate * CrossFadeLength);

        // Fréquences arrondies pour un nombre entier de cycles dans la boucle (pas de "clic").
        float pulseFrequency = Mathf.Round(bladePassFrequency * ClipLength) / ClipLength;
        const float thumpFrequency = 55f;
        const float turbineFrequency = 180f;

        float[] raw = new float[length + fade];
        System.Random random = new System.Random(1234);
        float lowPass1 = 0f;
        float lowPass2 = 0f;
        float alpha = 1f - Mathf.Exp(-2f * Mathf.PI * 450f / SampleRate);

        for (int i = 0; i < raw.Length; i++)
        {
            float t = (float)i / SampleRate;
            float white = (float)random.NextDouble() * 2f - 1f;
            lowPass1 += alpha * (white - lowPass1);
            lowPass2 += alpha * (lowPass1 - lowPass2);

            float phase = t * pulseFrequency % 1f;
            float pulse = Mathf.Exp(-phase * 8f);

            float whoosh = lowPass2 * 3f * (0.35f + 1.3f * pulse);
            float thump = Mathf.Sin(2f * Mathf.PI * thumpFrequency * t) * pulse * 0.6f;
            float turbine = 0.05f * Mathf.Sin(2f * Mathf.PI * turbineFrequency * t)
                            + 0.025f * Mathf.Sin(2f * Mathf.PI * turbineFrequency * 2f * t);
            raw[i] = whoosh + thump + turbine;
        }

        // Fondu enchaîné entre la fin et le début pour une boucle continue.
        float[] data = new float[length];
        float peak = 0.0001f;
        for (int i = 0; i < length; i++)
        {
            float sample = raw[i];
            if (i < fade)
            {
                float w = (float)i / fade;
                sample = raw[i] * w + raw[length + i] * (1f - w);
            }
            data[i] = sample;
            peak = Mathf.Max(peak, Mathf.Abs(sample));
        }
        for (int i = 0; i < length; i++)
            data[i] = data[i] / peak * 0.9f;

        AudioClip clip = AudioClip.Create("RotorHelicoptereProximite", length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}