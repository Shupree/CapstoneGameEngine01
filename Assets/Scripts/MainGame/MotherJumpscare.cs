using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// 엄마에게 발각됐을 때(EGameOverReason.CaughtByMother) 게임오버 화면 위에 짧은 점프스케어를 보여 줍니다.
//
// 연결 계약
// - MiniGameManager.GameOverTriggered만 구독합니다. 게임오버 판정·timeScale 0·Retry 화면 표시는 기존 매니저가 그대로 담당하고,
//   이 컴포넌트는 그 위를 덮는 표시(GameOverOverlay의 마지막 자식 RawImage)만 잠시 켰다가 끕니다.
//   그래서 Retry 버튼·R 입력은 연출 중에도 그대로 동작하며(연출을 건너뛰는 효과), 목숨 소진 게임오버에는 재생하지 않습니다.
// - 전역 시간이 0이므로 모든 진행은 unscaled time으로 합니다. Animator도 UnscaledTime으로 돌립니다.
// - 공용 엄마 배우(MotherActorController)는 Director가 이벤트를 취소하며 숨기므로 건드리지 않고, 연출 전용 모델 인스턴스를 씁니다.
// - 전용 카메라는 MainGame 카메라의 현재 위치·회전·FOV를 복사해 RenderTexture에 그립니다.
// - 연출 동안 손에 든 게임기는 HandheldConsoleView.SetForceLowered로 내립니다. 즉시 바꾸지 않고 기존 내리는 동작(약 0.3초)을 써서
//   정지 프레임·달려듦 동안 게임기가 손에서 떨어지듯 빠지게 하고, 끝나거나 취소되면 해제합니다.
//   게임기 리그는 sourceCamera의 자식에서 찾으므로 따로 연결하지 않습니다.
// - 순서: 정지 프레임(무음) → 달려듦(비명) → 충돌 플래시·큰 흔들림·색수차 → 떨림 → 노이즈(중간에 얼굴 잔상 한두 프레임).
// 씬 배치는 Tools > Art > Place Mother Jumpscare가 만듭니다.
public sealed class MotherJumpscare : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] private MiniGameManager miniGameManager;
    [Tooltip("시선을 복사할 MainGame 카메라(Base/Main Camera).")]
    [SerializeField] private Camera sourceCamera;
    [Tooltip("연출 전용 카메라. 평소에는 꺼 두고 연출 동안만 RenderTexture에 그립니다.")]
    [SerializeField] private Camera jumpscareCamera;
    [Tooltip("GameOverOverlay의 마지막 자식. 연출 화면과 노이즈를 보여 주며 클릭은 받지 않습니다.")]
    [SerializeField] private RawImage view;
    [Tooltip("연출 전용 엄마 모델(공용 배우와 별개의 인스턴스).")]
    [SerializeField] private Animator mother;
    [Tooltip("얼굴을 아래에서 비추는 조명. 연출 동안만 켭니다.")]
    [SerializeField] private Light faceLight;
    [SerializeField] private AudioSource audioSource;

    [Header("소리 (비우면 코드로 합성한 소리를 씁니다)")]
    [SerializeField] private AudioClip screamClip;
    [SerializeField] private AudioClip staticClip;
    [SerializeField, Range(0f, 1f)] private float screamVolume = 0.9f;
    [SerializeField, Range(0f, 1f)] private float staticVolume = 0.35f;

    [Header("시간(초, 실제 시간)")]
    [Tooltip("멀리서 얼굴 앞까지 달려드는 시간입니다.")]
    [SerializeField, Min(0.01f)] private float lungeSeconds = 0.16f;
    [Tooltip("얼굴이 화면을 채운 채 떨리는 시간입니다.")]
    [SerializeField, Min(0f)] private float holdSeconds = 1.0f;
    [Tooltip("마지막 노이즈 화면 시간입니다. 끝나면 기존 Retry 화면이 드러납니다.")]
    [SerializeField, Min(0f)] private float staticSeconds = 0.45f;

    [Header("움직임")]
    [Tooltip("달려들기 시작할 때 카메라에서 얼굴까지의 거리(m).")]
    [SerializeField, Min(0.1f)] private float startDistance = 1.8f;
    [Tooltip("멈췄을 때 카메라에서 얼굴(눈 사이)까지의 거리(m). 작을수록 화면을 더 채우지만, 0.45보다 가까우면 머리카락·얼굴 안쪽 면이 보입니다.")]
    [SerializeField, Min(0.05f)] private float endDistance = 0.55f;
    [Tooltip("얼굴을 화면 중앙에서 위아래로 옮기는 값(m). 음수면 아래.")]
    [SerializeField] private float faceHeightOffset = -0.03f;
    [Tooltip("상체를 카메라 쪽으로 숙이는 각도.")]
    [SerializeField, Range(0f, 60f)] private float leanDegrees = 25f;
    [Tooltip("벌린 입(턱 뼈) 각도.")]
    [SerializeField, Range(0f, 60f)] private float jawOpenDegrees = 30f;
    [Tooltip("턱 뼈를 돌릴 로컬 축입니다. MotherRealistic은 -X 방향으로 돌려야 입이 벌어집니다.")]
    [SerializeField] private Vector3 jawAxis = Vector3.left;
    [Tooltip("카메라를 노려보는 머리를 아래로 숙이는 각도. Idle의 머리가 살짝 들려 있어 0이면 턱 밑이 보입니다.")]
    [SerializeField, Range(-30f, 45f)] private float headPitchDegrees = 14f;
    [Tooltip("팔을 카메라 양옆으로 뻗을 때의 벌림 정도(m).")]
    [SerializeField, Min(0f)] private float armSpread = 0.38f;
    [Tooltip("뻗은 손이 향할 높이(m, 카메라 기준). 양수면 얼굴 양옆 위에서 손이 화면을 감쌉니다.")]
    [SerializeField] private float armHeight = 0.12f;
    [Tooltip("연출 모델의 눈 밝기 배율. 공통 어두운 외형 때문에 눈이 묻히지 않게 이 모델의 눈만 밝게 칠합니다.")]
    [SerializeField, Min(0f)] private float eyeBrightness = 1.6f;
    [Tooltip("연출 모델의 피부·머리·옷 밝기(원본 색 대비 배율). 공통 어두운 외형(MotherDarkAppearance)은 0.15라 화면을 가득 채운 얼굴이 묻히므로 이 모델만 밝힙니다.")]
    [SerializeField, Range(0f, 1f)] private float skinBrightness = 0.35f;
    [Tooltip("연출 카메라에 걸리는 레트로 화면 효과(어두운 틴트·비네트 등)의 강도. MainGame 카메라는 1이며, 1이면 얼굴이 붉고 어둡게 뭉개집니다.")]
    [SerializeField, Range(0f, 1f)] private float screenEffectIntensity = 0.35f;
    [Tooltip("머리가 경련하듯 흔들리는 최대 각도.")]
    [SerializeField, Range(0f, 30f)] private float headTwitchDegrees = 7f;
    [Tooltip("화면 흔들림 최대 각도.")]
    [SerializeField, Range(0f, 10f)] private float shakeDegrees = 2.2f;
    [Tooltip("달려드는 동안 좁힐 화면각(도). 얼굴을 너무 가까이 붙이지 않고도 화면을 채우게 확대합니다.")]
    [SerializeField, Range(0f, 40f)] private float fovPunch = 20f;

    [Header("충격 연출")]
    [Tooltip("달려들기 직전, 멀리 선 엄마를 보여 주며 멈춰 있는 무음 시간(초). 0이면 바로 달려듭니다.")]
    [SerializeField, Min(0f)] private float freezeSeconds = 0.12f;
    [Tooltip("얼굴이 닿는 순간 화면 전체를 번쩍이는 시간(초).")]
    [SerializeField, Min(0f)] private float flashSeconds = 0.05f;
    [SerializeField] private Color flashColor = new Color(1f, 0.82f, 0.82f);
    [Tooltip("충돌 순간 더하는 큰 흔들림 각도. impactSeconds 동안 줄어들어 기본 떨림만 남습니다.")]
    [SerializeField, Range(0f, 20f)] private float impactShakeDegrees = 6f;
    [SerializeField, Min(0.01f)] private float impactSeconds = 0.3f;
    [Tooltip("충돌 순간 색수차·왜곡을 거는 전역 Volume(평소 가중치 0). 비워 두면 이 효과만 생략합니다.")]
    [SerializeField] private Volume impactVolume;
    [Tooltip("충돌 뒤 떨림 동안 남겨 둘 Volume 가중치.")]
    [SerializeField, Range(0f, 1f)] private float impactVolumeHold = 0.35f;
    [Tooltip("노이즈 화면 중 얼굴 잔상이 스칠 위치(노이즈 시간 대비 비율)와 길이(초). 길이 0이면 생략합니다.")]
    [SerializeField, Range(0f, 1f)] private float afterimageAt = 0.45f;
    [SerializeField, Min(0f)] private float afterimageSeconds = 0.06f;

    private enum Phase { Idle, Freeze, Lunge, Hold, Static }

    private Phase phase = Phase.Idle;
    private Coroutine routine;
    private RenderTexture renderTexture;
    private Texture2D noiseTexture;
    private Color32[] noisePixels;
    private float lungeProgress;
    private float phaseTime;
    private Vector3 basePosition;
    private Quaternion baseRotation;
    private float baseFieldOfView;
    private HandheldConsoleView consoleView;
    // 연출 모델에서 눈 렌더러의 이름(MotherRealistic 프리팹 기준).
    private const string EyeRendererName = "Mother_Eyes";
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    // 발각 순간의 긴 프레임(씬 처리·로딩 등)이 연출 시간을 건너뛰지 않도록 한 프레임에 더하는 시간을 제한합니다.
    private const float MaxFrameStep = 1f / 30f;
    private static AudioClip synthesizedScream;
    private static AudioClip synthesizedStatic;

    public bool IsPlaying => phase != Phase.Idle;

    private void Awake()
    {
        // 저장 상태와 관계없이 시작 시에는 모두 꺼 둡니다. 연출은 발각 게임오버에서만 켜집니다.
        HideAll();
    }

    private void OnEnable()
    {
        if (miniGameManager != null) miniGameManager.GameOverTriggered += HandleGameOver;
    }

    private void OnDisable()
    {
        if (miniGameManager != null) miniGameManager.GameOverTriggered -= HandleGameOver;
        Stop();
    }

    private void OnDestroy()
    {
        // Retry로 MainGame이 다시 로드될 때도 임시 텍스처를 남기지 않습니다.
        ReleaseTextures();
    }

    private void HandleGameOver(EGameOverReason reason)
    {
        if (reason == EGameOverReason.CaughtByMother) Play();
    }

    // 발각 게임오버에서 자동으로 호출됩니다. 확인·조절용으로 직접 호출해도 같은 연출을 처음부터 재생합니다.
    public void Play()
    {
        if (!isActiveAndEnabled || sourceCamera == null || jumpscareCamera == null || view == null || mother == null) return;
        Stop();
        routine = StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        // 게임기를 기존 내리는 동작으로 떨어뜨립니다. 정지 프레임+달려듦(약 0.28초) 동안 빠져 얼굴이 닿을 때는 가리지 않습니다.
        if (consoleView == null) consoleView = sourceCamera.GetComponentInChildren<HandheldConsoleView>(true);
        if (consoleView != null) consoleView.SetForceLowered(true, false);
        PrepareCamera();
        mother.gameObject.SetActive(true);
        // timeScale 0에서도 자세를 매 프레임 다시 쓰게 합니다. 기본 자세는 서 있는 Idle(블렌드 트리 Speed 0)입니다.
        mother.updateMode = AnimatorUpdateMode.UnscaledTime;
        mother.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        mother.applyRootMotion = false;
        mother.SetFloat("Speed", 0f);
        mother.Play(MotherActorController.LocomotionState, 0, 0.35f);
        mother.speed = 0f;
        mother.Update(0f);
        ApplyJumpscareAppearance();
        if (faceLight != null) faceLight.enabled = true;
        view.texture = renderTexture;
        view.color = Color.white;
        view.gameObject.SetActive(true);

        // 정지 프레임: 멀리 선 엄마와 떨어지는 게임기를 소리 없이 잠깐 보여 준 뒤 터뜨립니다.
        phase = Phase.Freeze;
        lungeProgress = 0f;
        for (phaseTime = 0f; phaseTime < freezeSeconds; phaseTime += Step()) yield return null;

        // Unity의 비어 있거나 파괴된 클립 참조는 CLR null과 다를 수 있으므로 != null로 합성 대체를 판단합니다.
        var scream = SoundManager.ResolveClip(SoundId.JumpscareScream, screamClip);
        PlayClip(scream != null ? scream : SynthesizedScream(), screamVolume);
        phase = Phase.Lunge;
        for (phaseTime = 0f; phaseTime < lungeSeconds; phaseTime += Step())
        {
            lungeProgress = phaseTime / lungeSeconds;
            yield return null;
        }
        lungeProgress = 1f;

        // 충돌: flashSeconds 동안 흰 텍스처를 flashColor로 칠해 번쩍인 뒤 연출 화면으로 돌아옵니다(새 Image 없이 같은 RawImage 사용).
        phase = Phase.Hold;
        for (phaseTime = 0f; phaseTime < holdSeconds; phaseTime += Step())
        {
            bool flashing = phaseTime < flashSeconds;
            view.texture = flashing ? Texture2D.whiteTexture : renderTexture;
            view.color = flashing ? flashColor : Color.white;
            yield return null;
        }
        view.color = Color.white;

        // 마지막은 신호가 끊긴 듯한 노이즈 화면입니다. 엄마·카메라는 끄고 노이즈 텍스처만 갱신합니다.
        phase = Phase.Static;
        jumpscareCamera.enabled = false;
        mother.gameObject.SetActive(false);
        if (faceLight != null) faceLight.enabled = false;
        var noiseClip = SoundManager.ResolveClip(SoundId.JumpscareStatic, staticClip);
        PlayClip(noiseClip != null ? noiseClip : SynthesizedStatic(), staticVolume);
        if (impactVolume != null) impactVolume.weight = 0f;
        // 카메라를 꺼도 RenderTexture에는 마지막 얼굴 프레임이 남아 있어, 노이즈 중간에 그 프레임을 잔상으로 잠깐 끼워 넣습니다.
        Texture2D noise = NoiseTexture();
        float afterimageStart = afterimageAt * staticSeconds;
        for (phaseTime = 0f; phaseTime < staticSeconds; phaseTime += Step())
        {
            bool afterimage = afterimageSeconds > 0f && phaseTime >= afterimageStart && phaseTime < afterimageStart + afterimageSeconds;
            if (afterimage)
            {
                view.texture = renderTexture;
                view.color = new Color(1f, 0.55f, 0.55f);
            }
            else
            {
                FillNoise();
                view.texture = noise;
                view.color = Color.white;
            }
            yield return null;
        }

        routine = null;
        Stop();
    }

    private static float Step() => Mathf.Min(Time.unscaledDeltaTime, MaxFrameStep);

    // 연출을 즉시 끝내고 모든 표시·소리를 원래대로 돌립니다.
    public void Stop()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        HideAll();
    }

    private void HideAll()
    {
        phase = Phase.Idle;
        if (view != null)
        {
            view.gameObject.SetActive(false);
            view.texture = null;
            view.color = Color.white;
        }
        if (jumpscareCamera != null)
        {
            jumpscareCamera.enabled = false;
            jumpscareCamera.targetTexture = null;
        }
        if (mother != null) mother.gameObject.SetActive(false);
        if (faceLight != null) faceLight.enabled = false;
        if (impactVolume != null) impactVolume.weight = 0f;
        if (audioSource != null) audioSource.Stop();
        if (consoleView != null && consoleView.IsForceLowered) consoleView.SetForceLowered(false, false);
    }

    private void PrepareCamera()
    {
        int width = Mathf.Max(1, Screen.width), height = Mathf.Max(1, Screen.height);
        if (renderTexture == null || renderTexture.width != width || renderTexture.height != height)
        {
            if (renderTexture != null) renderTexture.Release();
            renderTexture = new RenderTexture(width, height, 24) { name = "MotherJumpscareView" };
        }
        // 발각 순간 플레이어가 보던 그대로에서 시작합니다(시선 회전 포함).
        basePosition = sourceCamera.transform.position;
        baseRotation = sourceCamera.transform.rotation;
        baseFieldOfView = sourceCamera.fieldOfView;
        jumpscareCamera.transform.SetPositionAndRotation(basePosition, baseRotation);
        jumpscareCamera.fieldOfView = baseFieldOfView;
        jumpscareCamera.nearClipPlane = 0.03f;
        // 레트로 효과는 연출 카메라 자신의 컴포넌트 값만 낮춥니다. MainGame 카메라의 화면 느낌은 그대로입니다.
        var retro = jumpscareCamera.GetComponent<GE.Rendering.RetroScreenCamera>();
        if (retro != null) retro.Intensity = screenEffectIntensity;
        jumpscareCamera.targetTexture = renderTexture;
        jumpscareCamera.enabled = true;
    }

    private void LateUpdate()
    {
        if (phase != Phase.Freeze && phase != Phase.Lunge && phase != Phase.Hold) return;
        float t = Time.unscaledTime;

        // 화면 흔들림: 정지 프레임에는 없고, 달려들며 커져 충돌 순간 큰 흔들림이 더해진 뒤 Hold 끝으로 갈수록 약해집니다.
        float impact = phase == Phase.Hold ? Mathf.Clamp01(1f - phaseTime / impactSeconds) : 0f;
        float shake = phase == Phase.Freeze ? 0f
            : phase == Phase.Lunge ? lungeProgress * shakeDegrees
            : shakeDegrees * Mathf.Lerp(1f, 0.6f, phaseTime / Mathf.Max(0.01f, holdSeconds)) + impactShakeDegrees * impact * impact;
        // 색수차 Volume: 달려들며 올라가 충돌 순간 최대, 이후 impactVolumeHold까지 줄어듭니다.
        if (impactVolume != null)
            impactVolume.weight = phase == Phase.Freeze ? 0f
                : phase == Phase.Lunge ? lungeProgress * 0.6f
                : Mathf.Lerp(impactVolumeHold, 1f, impact);
        Quaternion jitter = Quaternion.Euler(Noise(t, 0f) * shake, Noise(t, 7f) * shake, Noise(t, 13f) * shake * 0.6f);
        jumpscareCamera.transform.SetPositionAndRotation(basePosition, baseRotation * jitter);
        float eased = 1f - Mathf.Pow(1f - lungeProgress, 3f);
        jumpscareCamera.fieldOfView = baseFieldOfView - fovPunch * eased;

        PoseMother(eased, t);
    }

    // Animator가 쓴 Idle 자세 위에 몸 방향·숙임·위치·머리·턱·팔을 덮어씁니다. 매 프레임 Animator가 기본 자세를 다시 쓰므로 누적되지 않습니다.
    private void PoseMother(float eased, float t)
    {
        Transform cam = jumpscareCamera.transform;
        Transform root = mother.transform;
        Transform head = mother.GetBoneTransform(HumanBodyBones.Head);
        Transform chest = mother.GetBoneTransform(HumanBodyBones.UpperChest) ?? mother.GetBoneTransform(HumanBodyBones.Chest);
        Transform leftEye = mother.GetBoneTransform(HumanBodyBones.LeftEye);
        Transform rightEye = mother.GetBoneTransform(HumanBodyBones.RightEye);
        if (head == null) return;

        // 1) 카메라를 정면으로 바라보게 몸을 돌립니다(수평 방향만).
        Vector3 toCamera = Vector3.ProjectOnPlane(-(baseRotation * Vector3.forward), Vector3.up);
        if (toCamera.sqrMagnitude < 0.0001f) toCamera = Vector3.forward;
        root.rotation = Quaternion.LookRotation(toCamera.normalized, Vector3.up);
        // Idle 자세의 머리는 몸 정면을 봅니다. 숙이기 전 머리 회전을 기억해 두었다가 카메라 쪽으로만 다시 겨눕니다.
        Quaternion idleHead = head.rotation;

        // 2) 상체를 카메라 쪽으로 숙입니다.
        if (chest != null) chest.rotation = Quaternion.AngleAxis(leanDegrees * eased, root.right) * chest.rotation;

        // 3) 두 눈 사이가 카메라 앞 목표점에 오도록 몸 전체를 옮깁니다.
        Vector3 face = leftEye != null && rightEye != null ? (leftEye.position + rightEye.position) * 0.5f : head.position;
        float distance = Mathf.Lerp(startDistance, endDistance, eased);
        Vector3 target = basePosition + baseRotation * new Vector3(0f, faceHeightOffset, distance);
        root.position += target - face;

        // 4) 머리는 카메라를 노려보며 경련하듯 꺾이고, 턱을 벌립니다.
        Vector3 lookDir = cam.position - head.position;
        Quaternion twitch = Quaternion.Euler(Noise(t * 1.7f, 3f) * headTwitchDegrees, Noise(t * 1.7f, 5f) * headTwitchDegrees, Noise(t * 1.7f, 9f) * headTwitchDegrees * 1.5f);
        Quaternion headAim = Quaternion.FromToRotation(root.forward, lookDir.normalized);
        head.rotation = twitch * Quaternion.AngleAxis(headPitchDegrees, root.right) * headAim * idleHead;
        Transform jaw = mother.GetBoneTransform(HumanBodyBones.Jaw);
        if (jaw != null)
        {
            // 입은 달려드는 동안 벌어지고, 멈춘 뒤에는 조금씩 떨립니다.
            float open = jawOpenDegrees * (eased + 0.12f * Noise(t * 3f, 21f));
            jaw.localRotation = jaw.localRotation * Quaternion.AngleAxis(open, jawAxis.sqrMagnitude > 0f ? jawAxis.normalized : Vector3.right);
        }

        // 5) 두 팔을 카메라 양옆으로 뻗어 붙잡으려는 자세로 만듭니다.
        ReachArm(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, -1f, eased);
        ReachArm(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 1f, eased);
    }

    private void ReachArm(HumanBodyBones upperBone, HumanBodyBones lowerBone, HumanBodyBones handBone, float side, float eased)
    {
        Transform upper = mother.GetBoneTransform(upperBone);
        Transform lower = mother.GetBoneTransform(lowerBone);
        Transform hand = mother.GetBoneTransform(handBone);
        if (upper == null || lower == null || hand == null) return;
        // 모델 기준 좌우가 카메라 기준 좌우와 반대가 되지 않도록 카메라 오른쪽 방향으로 벌립니다.
        // 엄마가 카메라를 마주 보므로 엄마의 왼팔은 화면 오른쪽에 보입니다.
        Vector3 goal = basePosition + baseRotation * new Vector3(-side * armSpread, armHeight, 0.05f);
        Vector3 upperDir = (lower.position - upper.position).normalized;
        Vector3 wanted = Vector3.Slerp(upperDir, (goal - upper.position).normalized, eased);
        upper.rotation = Quaternion.FromToRotation(upperDir, wanted) * upper.rotation;
        Vector3 lowerDir = (hand.position - lower.position).normalized;
        Vector3 lowerWanted = Vector3.Slerp(lowerDir, (goal - lower.position).normalized, eased);
        lower.rotation = Quaternion.FromToRotation(lowerDir, lowerWanted) * lower.rotation;
    }

    // MotherAppearance는 켜질 때 모든 렌더러를 공통 프로필(원본 색 × 0.15)로 어둡게 칠합니다. 연출 모델을 켠 직후
    // 그 PropertyBlock의 색만 원본 색 × skinBrightness(눈은 × eyeBrightness)로 덮어써 얼굴과 눈이 보이게 합니다.
    // 광택 제한·발광 끔 같은 나머지 값은 MotherAppearance가 넣은 그대로 두며, 공용 배우·프리팹 머티리얼은 건드리지 않습니다.
    // 모델을 끌 때 MotherAppearance.OnDisable이 원래 PropertyBlock으로 되돌립니다.
    private void ApplyJumpscareAppearance()
    {
        foreach (SkinnedMeshRenderer renderer in mother.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            float brightness = renderer.name == EyeRendererName ? eyeBrightness : skinBrightness;
            Material[] materials = renderer.sharedMaterials;
            for (int index = 0; index < materials.Length; index++)
            {
                if (materials[index] == null || !materials[index].HasProperty(BaseColorId)) continue;
                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block, index);
                Color original = materials[index].GetColor(BaseColorId);
                block.SetColor(BaseColorId, new Color(original.r * brightness, original.g * brightness, original.b * brightness, original.a));
                renderer.SetPropertyBlock(block, index);
            }
        }
    }

    // -1..1 범위의 빠른 흔들림 값. 같은 시간에 축마다 다른 값을 쓰도록 seed를 나눕니다.
    private static float Noise(float time, float seed) => Mathf.PerlinNoise(time * 18f, seed) * 2f - 1f;

    // ---------------- 노이즈 화면 ----------------

    private Texture2D NoiseTexture()
    {
        if (noiseTexture == null)
        {
            // 낮은 해상도를 점 필터로 키워 거친 아날로그 노이즈처럼 보이게 합니다.
            noiseTexture = new Texture2D(192, 108, TextureFormat.RGBA32, false) { name = "MotherJumpscareNoise", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            noisePixels = new Color32[noiseTexture.width * noiseTexture.height];
        }
        FillNoise();
        return noiseTexture;
    }

    private void FillNoise()
    {
        if (noiseTexture == null) return;
        int width = noiseTexture.width, height = noiseTexture.height;
        for (int y = 0; y < height; y++)
        {
            // 가끔 밝은 가로 띠를 넣어 화면이 찢어지는 느낌을 줍니다.
            int band = Random.value < 0.04f ? 70 : 0;
            for (int x = 0; x < width; x++)
            {
                byte v = (byte)Mathf.Min(255, Random.Range(0, 200) + band);
                noisePixels[y * width + x] = new Color32(v, v, v, 255);
            }
        }
        noiseTexture.SetPixels32(noisePixels);
        noiseTexture.Apply(false);
    }

    private void ReleaseTextures()
    {
        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }
        if (noiseTexture != null)
        {
            Destroy(noiseTexture);
            noiseTexture = null;
        }
    }

    // ---------------- 소리 ----------------

    private void PlayClip(AudioClip clip, float volume)
    {
        if (audioSource == null || clip == null) return;
        audioSource.Stop();
        audioSource.clip = clip;
        audioSource.volume = volume;
        audioSource.loop = false;
        audioSource.Play();
    }

    // 프로젝트에 비명 음원이 없어 기본값으로 합성합니다. 위아래로 떨리는 거친 톱니파 + 쉰 소리 잡음 + 시작의 둔탁한 충격음.
    private static AudioClip SynthesizedScream()
    {
        if (synthesizedScream != null) return synthesizedScream;
        const int rate = 44100;
        const float seconds = 1.35f;
        int count = (int)(rate * seconds);
        var data = new float[count];
        var random = new System.Random(7);
        float phaseA = 0f, phaseB = 0f, hiss = 0f;
        for (int i = 0; i < count; i++)
        {
            float time = i / (float)rate;
            float progress = time / seconds;
            // 높게 치솟았다가 끝으로 갈수록 조금 내려가는 비명의 기본 음높이와 빠른 떨림.
            float pitch = Mathf.Lerp(420f, 640f, Mathf.Clamp01(time * 6f)) * (1f - 0.18f * progress) * (1f + 0.07f * Mathf.Sin(time * 2f * Mathf.PI * 31f));
            phaseA = (phaseA + pitch / rate) % 1f;
            phaseB = (phaseB + pitch * 1.497f / rate) % 1f;
            float voice = (phaseA * 2f - 1f) * 0.6f + (phaseB * 2f - 1f) * 0.35f;
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            hiss = hiss * 0.55f + noise * 0.45f;
            float raspy = (noise - hiss) * 0.55f;
            float thump = Mathf.Sin(time * 2f * Mathf.PI * 55f) * Mathf.Exp(-time * 18f) * 1.2f;
            float envelope = Mathf.Clamp01(time / 0.012f) * Mathf.Clamp01((seconds - time) / 0.35f);
            // 강하게 찌그러뜨려 날카로운 배음을 만듭니다.
            data[i] = (float)System.Math.Tanh((voice + raspy) * 3.2f) * 0.8f * envelope + thump * Mathf.Clamp01(1f - time * 4f);
        }
        Normalize(data, 0.95f);
        synthesizedScream = AudioClip.Create("MotherJumpscareScream", count, 1, rate, false);
        synthesizedScream.SetData(data, 0);
        return synthesizedScream;
    }

    private static AudioClip SynthesizedStatic()
    {
        if (synthesizedStatic != null) return synthesizedStatic;
        const int rate = 44100;
        const float seconds = 0.6f;
        int count = (int)(rate * seconds);
        var data = new float[count];
        var random = new System.Random(11);
        for (int i = 0; i < count; i++)
        {
            float time = i / (float)rate;
            data[i] = (float)(random.NextDouble() * 2.0 - 1.0) * Mathf.Clamp01((seconds - time) / 0.15f);
        }
        Normalize(data, 0.8f);
        synthesizedStatic = AudioClip.Create("MotherJumpscareStatic", count, 1, rate, false);
        synthesizedStatic.SetData(data, 0);
        return synthesizedStatic;
    }

    private static void Normalize(float[] data, float peak)
    {
        float max = 0f;
        foreach (float sample in data) max = Mathf.Max(max, Mathf.Abs(sample));
        if (max <= 0f) return;
        float scale = peak / max;
        for (int i = 0; i < data.Length; i++) data[i] *= scale;
    }
}
