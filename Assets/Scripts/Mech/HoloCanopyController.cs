using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace MechVR
{

    public class HoloCanopyController : MonoBehaviour
    {
        [Header("Triggers & Feedback")]
        [SerializeField] private MechControlGrip leftGrip;
        [SerializeField] private MechControlGrip rightGrip;
        [SerializeField] private MechPlatformFeedback platformFeedback;
        [SerializeField] private MechBhapticsFeedback bhapticsFeedback;

        [Header("UI & Panels")]
        [SerializeField] private TextMeshPro statusHudText;
        [SerializeField] private List<Renderer> shutterPanels = new List<Renderer>();
        [SerializeField] private List<float> panelOpenDelays = new List<float>();

        [Header("Animation Timing")]
        [Tooltip("Total duration of the cockpit startup and holo-canopy reveal animation in seconds.")]
        [SerializeField, Min(0.2f)] private float totalTransitionDuration = 1.5f;
        [Range(0.1f, 0.7f)]
        [SerializeField] private float syncStageRatio = 0.3f;

        [Header("Cyberpunk Colors")]
        [SerializeField] private Color closedColor = new Color(0.04f, 0.05f, 0.08f);
        [SerializeField] private Color syncFlashColor = new Color(1.0f, 0.14f, 0.65f);
        [SerializeField] private Color monitorOnlineColor = new Color(0.08f, 0.94f, 1.0f);

        private bool _isActivated;
        private bool _isActivating;

        public bool IsActivated => _isActivated;
        public bool IsActivating => _isActivating;

        private void Start()
        {
            if (statusHudText != null)
            {
                statusHudText.text = "КАБИНА ГЕРМЕТИЗИРОВАНА\n<size=65%>ВОЗЬМИТЕ ОБЕ РУКОЯТКИ ДЛЯ СВЯЗИ</size>";
                statusHudText.color = syncFlashColor;
            }

            foreach (var r in shutterPanels)
            {
                if (r != null)
                {
                    r.material.color = closedColor;
                    r.material.EnableKeyword("_EMISSION");
                    r.material.SetColor("_EmissionColor", closedColor * 0.25f);
                }
            }
        }

        private void Update()
        {
            if (_isActivated || _isActivating) return;

            bool bothGrabbed = leftGrip != null && rightGrip != null && leftGrip.IsGrabbed && rightGrip.IsGrabbed;
            bool keyTrigger = UnityEngine.InputSystem.Keyboard.current != null &&
                              (UnityEngine.InputSystem.Keyboard.current.fKey.wasPressedThisFrame ||
                               UnityEngine.InputSystem.Keyboard.current.enterKey.wasPressedThisFrame);

            if (bothGrabbed || keyTrigger)
            {
                TriggerActivation();
            }
        }

        public void TriggerActivation()
        {
            if (_isActivated || _isActivating) return;
            StartCoroutine(ActivationSequence());
        }

        private IEnumerator ActivationSequence()
        {
            _isActivating = true;

            float total = Mathf.Max(0.2f, totalTransitionDuration);
            float syncDuration = total * syncStageRatio;
            float revealDuration = total * (1f - syncStageRatio);

            if (statusHudText != null)
            {
                statusHudText.text = "ИНИЦИАЛИЗАЦИЯ НЕЙРОСВЯЗИ...\n<size=80%>КАЛИБРОВКА ГОЛО-КАБИНЫ</size>";
                statusHudText.color = syncFlashColor;
            }

            if (platformFeedback != null)
            {
                platformFeedback.AddImpulse(-4.5f, 0f, 0.7f);
            }

            if (bhapticsFeedback != null)
            {
                bhapticsFeedback.PlayNeuralLinkSync();
            }

            MechSoundManager.Play2D(MechSfx.CanopyBoot, 0.85f, 0.03f);

            yield return new WaitForSeconds(syncDuration);

            if (statusHudText != null)
            {
                statusHudText.text = "НЕЙРОСВЯЗЬ: 100%\n<size=70%>ГОЛО-ДИСПЛЕИ АКТИВНЫ</size>";
                statusHudText.color = monitorOnlineColor;
            }

            if (platformFeedback != null)
            {
                platformFeedback.AddImpulse(3.5f, 0f, -0.5f);
            }

            float maxDelay = 0f;
            for (int i = 0; i < panelOpenDelays.Count; i++)
            {
                if (panelOpenDelays[i] > maxDelay) maxDelay = panelOpenDelays[i];
            }

            float flashDur = revealDuration * 0.16f;
            float dissolveDur = revealDuration * 0.24f;
            float waveSpan = Mathf.Max(0f, revealDuration - flashDur - dissolveDur);

            for (int i = 0; i < shutterPanels.Count; i++)
            {
                if (shutterPanels[i] != null)
                {
                    float rawDelay = i < panelOpenDelays.Count ? panelOpenDelays[i] : 0f;
                    float scaledDelay = maxDelay > 0.001f ? (rawDelay / maxDelay) * waveSpan : 0f;
                    bool playSfx = (i % 4 == 0);
                    StartCoroutine(FlashAndOpenPanel(shutterPanels[i], scaledDelay, flashDur, dissolveDur, playSfx));
                }
            }

            yield return new WaitForSeconds(revealDuration);

            MechSoundManager.StartReactorAmbience();

            if (statusHudText != null)
            {
                statusHudText.text = "СТРАЙКЕР-09 В СЕТИ";
                statusHudText.color = new Color(monitorOnlineColor.r, monitorOnlineColor.g, monitorOnlineColor.b, 0.55f);
                statusHudText.transform.localPosition += new Vector3(0f, 0.35f, 0f);
                statusHudText.fontSize *= 0.60f;
                StartCoroutine(FadeOutBootHudAfterDelay(2.2f, 0.8f));
            }

            _isActivating = false;
            _isActivated = true;
        }

        private IEnumerator FadeOutBootHudAfterDelay(float holdSeconds, float fadeSeconds)
        {
            yield return new WaitForSeconds(holdSeconds);
            if (statusHudText == null) yield break;
            Color startCol = statusHudText.color;
            float t = 0f;
            float dur = Mathf.Max(0.1f, fadeSeconds);
            while (t < dur && statusHudText != null)
            {
                t += Time.deltaTime;
                float a = Mathf.Lerp(startCol.a, 0f, Mathf.Clamp01(t / dur));
                statusHudText.color = new Color(startCol.r, startCol.g, startCol.b, a);
                yield return null;
            }
            if (statusHudText != null) statusHudText.gameObject.SetActive(false);
        }

        private IEnumerator FlashAndOpenPanel(Renderer panelRenderer, float delay, float flashDuration, float dissolveDuration, bool playSfx)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);

            if (playSfx)
            {
                MechSoundManager.Play2D(MechSfx.CanopyPanelOpen, 0.38f, 0.14f);
            }

            var mat = panelRenderer.material;
            mat.color = monitorOnlineColor;
            mat.SetColor("_EmissionColor", monitorOnlineColor * 2.5f);

            if (flashDuration > 0f) yield return new WaitForSeconds(flashDuration);

            float t = 0f;
            Vector3 startScale = panelRenderer.transform.localScale;
            float dur = Mathf.Max(0.01f, dissolveDuration);
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = 1f - Mathf.Clamp01(t / dur);
                panelRenderer.transform.localScale = new Vector3(startScale.x * k, startScale.y * k, startScale.z);
                yield return null;
            }

            panelRenderer.gameObject.SetActive(false);
        }
    }
}

