using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;

namespace MechVR
{

    public class TrainingTutorialManager : MonoBehaviour
    {
        public enum Step
        {
            NeuralLinkBoot = 0,
            WalkAndJump = 1,
            GrabWeapon = 2,
            HitTrainingDummy = 3,
            ReadyToDeploy = 4,
            Launching = 5
        }

        [Header("Scene Transition")]
        [SerializeField] private string combatSceneName = "NeoCityBattle";
        [SerializeField] private float launchDelaySeconds = 1.6f;

        [Header("Gameplay References")]
        [FormerlySerializedAs("entryPlug")]
        [SerializeField] private HoloCanopyController holoCanopy;
        [SerializeField] private MechLocomotion locomotion;
        [SerializeField] private MechArmController leftArm;
        [SerializeField] private MechArmController rightArm;
        [SerializeField] private EnemyDummy trainingDummy;
        [SerializeField] private MechPlatformFeedback platformFeedback;
        [SerializeField] private MechBhapticsFeedback bhapticsFeedback;

        [Header("UI & Visuals")]
        [SerializeField] private TextMeshProUGUI hudTutorialText;
        [SerializeField] private TextMeshPro hangarWallBoardText;
        [SerializeField] private Renderer launchPadGlowRenderer;

        private Step _currentStep = Step.NeuralLinkBoot;
        private Vector3 _startPos;
        private bool _hasMovedEnough;
        private bool _hasJumped;
        private bool _isLaunching;

        public Step CurrentStep => _currentStep;
        public bool IsReadyToDeploy => _currentStep == Step.ReadyToDeploy;

        private void Start()
        {
            if (locomotion != null) _startPos = locomotion.transform.position;
            UpdateInstructionUI();
            SetLaunchPadColor(new Color(1.0f, 0.16f, 0.62f));
        }

        private void Update()
        {
            if (_isLaunching) return;

            if (Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame)
            {
                BeginCityLaunch();
                return;
            }

            switch (_currentStep)
            {
                case Step.NeuralLinkBoot:
                    if (holoCanopy == null || holoCanopy.IsActivated)
                    {
                        AdvanceStep(Step.WalkAndJump);
                    }
                    break;

                case Step.WalkAndJump:
                    if (locomotion != null)
                    {
                        if (Vector3.Distance(_startPos, locomotion.transform.position) >= 3.0f)
                            _hasMovedEnough = true;
                        if (!locomotion.IsGrounded)
                            _hasJumped = true;
                    }
                    if (_hasMovedEnough && _hasJumped)
                    {
                        AdvanceStep(Step.GrabWeapon);
                    }
                    else
                    {
                        UpdateInstructionUI();
                    }
                    break;

                case Step.GrabWeapon:
                    bool holding = (leftArm != null && leftArm.IsHoldingWeapon) || (rightArm != null && rightArm.IsHoldingWeapon);
                    if (holding)
                    {
                        AdvanceStep(Step.HitTrainingDummy);
                    }
                    break;

                case Step.HitTrainingDummy:
                    if (trainingDummy != null && (trainingDummy.TotalDamage >= 120 || trainingDummy.IsDefeated))
                    {
                        AdvanceStep(Step.ReadyToDeploy);
                    }
                    break;

                case Step.ReadyToDeploy:

                    float pulse = 1.4f + Mathf.Sin(Time.time * 5f) * 0.6f;
                    SetLaunchPadColor(new Color(0.08f, 0.94f, 1.0f) * pulse);
                    break;
            }
        }

        private void AdvanceStep(Step next)
        {
            _currentStep = next;
            MechSoundManager.Play2D(MechSfx.UiClick, 0.72f, 0.06f);
            if (bhapticsFeedback != null) bhapticsFeedback.PlayNeuralLinkSync();
            UpdateInstructionUI();
        }

        public void BeginCityLaunch()
        {
            if (_isLaunching) return;
            _isLaunching = true;
            _currentStep = Step.Launching;
            StartCoroutine(LaunchToNeoCityRoutine());
        }

        private IEnumerator LaunchToNeoCityRoutine()
        {
            UpdateInstructionUI();

            MechSoundManager.Play2D(MechSfx.CatapultLaunch, 0.9f, 0.04f);
            if (platformFeedback != null)
                platformFeedback.AddImpulse(pitchImpulse: -14f, rollImpulse: 0f, verticalBob: -1.2f);
            if (bhapticsFeedback != null)
                bhapticsFeedback.PlayNeuralLinkSync();

            yield return new WaitForSeconds(launchDelaySeconds);

            SceneManager.LoadScene(combatSceneName);
        }

        private void SetLaunchPadColor(Color col)
        {
            if (launchPadGlowRenderer == null) return;
            launchPadGlowRenderer.material.color = col;
            launchPadGlowRenderer.material.EnableKeyword("_EMISSION");
            launchPadGlowRenderer.material.SetColor("_EmissionColor", col * 1.6f);
        }

        private void UpdateInstructionUI()
        {
            string title;
            string detail;

            switch (_currentStep)
            {
                case Step.NeuralLinkBoot:
                    title = "ОБУЧЕНИЕ [1/4]: ЗАПУСК ГОЛО-КАБИНЫ";
                    detail = "Возьмите ОБЕ рукоятки (GRIP) для включения экранов";
                    break;
                case Step.WalkAndJump:
                    string walkMark = _hasMovedEnough ? "[ОК]" : "[  ]";
                    string jumpMark = _hasJumped ? "[ОК]" : "[  ]";
                    title = "ОБУЧЕНИЕ [2/4]: ДВИЖЕНИЕ И УСКОРИТЕЛИ";
                    detail = $"{walkMark} Шаг вперёд (Л-стик)   {jumpMark} Прыжок (кнопка A)";
                    break;
                case Step.GrabWeapon:
                    title = "ОБУЧЕНИЕ [3/4]: ЭКИПИРОВКА ОРУЖИЯ";
                    detail = "Потянитесь к кинжалу, клинку или капсуле и нажмите КУРОК";
                    break;
                case Step.HitTrainingDummy:
                    title = "ОБУЧЕНИЕ [4/4]: БОЕВАЯ КАЛИБРОВКА";
                    detail = "Атакуйте боевой манекен впереди ударом или выстрелом (120+ урона)";
                    break;
                case Step.ReadyToDeploy:
                    title = "ОБУЧЕНИЕ ЗАВЕРШЕНО — ТРЕВОГА: ПРОРЫВ ПРОТИВНИКА!";
                    detail = "Встаньте на ГОЛУБУЮ ПЛОЩАДКУ впереди для вылета в НЕО-СИТИ!";
                    break;
                default:
                    title = "ЗАПУСК КАТАПУЛЬТЫ — ВЫЛЕТ В НЕО-СИТИ!";
                    detail = "Перехват вторжения биомехов в Секторе 09...";
                    break;
            }

            string combined = $"{title}\n<size=78%>{detail}</size>\n<size=62%>(Пропустить обучение и сразу в бой: встаньте на голубую площадку)</size>";

            if (hudTutorialText != null) hudTutorialText.text = combined;
            if (hangarWallBoardText != null) hangarWallBoardText.text = $"{title}\n<size=65%>{detail}</size>";
        }
    }
}

