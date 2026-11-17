using UnityEngine;

// Son du rotor généré par le code (aucun fichier audio) : des "wop-wop" réguliers
// (passage des pales) sur un bruit de souffle et un léger sifflement de turbine.
// Le son est spatialisé (placé au niveau du rotor) et monte un peu dans les aigus avec la vitesse.
[RequireComponent(typeof(AudioSource))]
public class HelicopterAudio : MonoBehaviour
{
    [Header("Références")]
    [SerializeField] private HelicopterFlight flight;

    [Header("Son du rotor")]
    [Tooltip("Nombre de passages de pales par seconde (le \"wop-wop\").")]
    [SerializeField] private float bladePassFrequency = 11f;
    [SerializeField, Range(0f, 1f)] private float volume = 0.55f;
    [SerializeField] private float pitchAtRest = 1f;
    [SerializeField] private float pitchAtFullSpeed = 1.15f;

    private const int SampleRate = 44100;
    private const float ClipLength = 2f;
    private const float CrossFadeLength = 0.1f;

    private AudioSource source;

    private void Start()
    {
        source = GetComponent<AudioSource>();
        source.clip = CreateRotorClip();
        source.loop = true;
        source.playOnAwake = false;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 4f;
        source.maxDistance = 60f;
        source.volume = volume;
        source.pitch = pitchAtRest;
        source.Play();
    }

    private void Update()
    {
        if (flight == null)
        {
            return;
        }
        float targetPitch = Mathf.Lerp(pitchAtRest, pitchAtFullSpeed, flight.Speed01);
        source.pitch = Mathf.MoveTowards(source.pitch, targetPitch, Time.deltaTime * 0.3f);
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
        {
            data[i] = data[i] / peak * 0.9f;
        }

        AudioClip clip = AudioClip.Create("RotorHelicoptere", length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
