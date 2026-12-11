using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// 목숨을 모두 잃었을 때(EGameOverReason.LivesDepleted) 게임오버 화면 위에 "화가 나 게임기를 내리쳐 엄마를 깨우는" 장면을 보여 주고 다음 일차로 넘깁니다.
//
// 연결 계약
// - MiniGameManager.GameOverTriggered만 구독합니다. 게임오버 판정·timeScale 0·Retry 화면 표시는 기존 매니저가 그대로 담당하고,
//   이 컴포넌트는 GameOverOverlay의 마지막 자식(JumpscareView, 클릭을 받지 않는 RawImage)만 잠시 덮습니다.
//   그래서 R·Retry?는 연출 중에도 그대로 동작하며(건너뛰기), 엄마 발각 게임오버는 MotherJumpscare가 따로 맡습니다.
// - 연출이 끝나면 GAME OVER 화면(원인 설명)이 드러나고, GameOverCauseScreen이 잠시 보여 준 뒤 다음 일차로 넘깁니다.
//   advanceToNextDay를 켜면 예전처럼 이 연출이 끝나는 즉시 RestartMainGame()을 호출합니다(원인 화면을 건너뜀).
// - 화면·연출 모델·충격 Volume은 MotherJumpscare가 쓰는 전용 카메라(JumpscareCamera)·JumpscareView·JumpscareMother를 함께 씁니다.
//   두 연출은 게임오버 원인으로 나뉘어 동시에 재생되지 않습니다. 공용 엄마 배우는 Director가 숨기므로 건드리지 않습니다.
// - 전역 시간이 0이므로 모든 진행은 unscaled time으로 하고, 한 프레임에 더하는 시간을 1/30초로 제한합니다.
// - 문은 DoorController.SetOpenImmediate로 한 번에 벌컥 열고, 끝나거나 취소되면 원래 닫힘 상태로 되돌립니다(문은 게임오버 중 timeScale 0이라 스스로 움직이지 않음).
// - 게임기는 HandheldConsoleView의 외부 떨림(SetExternalShake)과 빠른 강제 내림(ForceLowerOver)만 요청합니다. 숨김·발각 판정은 바꾸지 않습니다.
// - 문 너머 복도에는 연출 동안만 켜는 밝은 배경판(hallwayGlow)을 두어 문간의 엄마가 역광 실루엣으로 보이게 합니다.
//   문 밑 틈 불빛(HallwayDoorLight)은 lightDoorGap을 켤 때만 함께 켭니다(기본 끔).
// - 순서: 분노 떨림 → 게임기 내리치기(쿵) → 정적 → 점점 커지는 발소리(약 3초, 문 쪽으로 고개) → 문 벌컥(쾅)·복도 역광 → 문간 실루엣으로 줌인하며
//   작게 시작해 커지는 이명(삐이잉) → 이명이 가장 클 때 끊기며 다음 일차 화면.
// - 소리는 발소리(Step_Walk)만 기존 클립을 쓰고, 쿵·쾅·이명은 공용 목록과 Inspector가 비어 있으면 코드로 합성합니다.
// 씬 배치는 Tools > Art > Place Lives Depleted Scene이 만듭니다.
public sealed class MotherLivesDepletedScene : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] private MiniGameManager miniGameManager;
    [Tooltip("시선을 복사할 MainGame 카메라(Base/Main Camera). 손에 든 게임기 리그도 이 카메라 아래에서 찾습니다.")]
    [SerializeField] private Camera sourceCamera;
    [Tooltip("MotherJumpscare와 함께 쓰는 연출 전용 카메라(평소 꺼짐).")]
    [SerializeField] private Camera sceneCamera;
    [Tooltip("GameOverOverlay의 마지막 자식 JumpscareView. 클릭은 받지 않습니다.")]
    [SerializeField] private RawImage view;
    [Tooltip("MotherJumpscare와 함께 쓰는 연출 전용 엄마 모델(JumpscareMother).")]
    [SerializeField] private Animator mother;
    [Tooltip("엄마가 서 있을 문간 위치. 앞(파란 축)이 방 안을 향합니다.")]
    [SerializeField] private Transform doorwaySpot;
    [SerializeField] private DoorController door;
    [Tooltip("방문 아래 틈 불빛. 문이 열리면 복도 역광으로 밝힙니다.")]
    [SerializeField] private HallwayDoorLight hallwayLight;
    [Tooltip("문 너머 복도의 밝은 배경판(Unlit, 평소 꺼짐). 문이 열리면 켜서 엄마를 역광 실루엣으로 보이게 합니다.")]
    [SerializeField] private Renderer hallwayGlow;
    [SerializeField] private Color hallwayGlowColor = new Color(1f, 0.82f, 0.6f);
    [Tooltip("내리치는 순간 색수차를 거는 전역 Volume(MotherJumpscare/JumpscareImpactVolume). 비우면 생략합니다.")]
    [SerializeField] private Volume impactVolume;
    [Tooltip("문 쪽에서 나는 발소리·문 소리(3D).")]
    [SerializeField] private AudioSource doorAudio;
    [Tooltip("내리치기·이명 소리(2D).")]
    [SerializeField] private AudioSource roomAudio;

    [Header("소리 (비우면 쿵·쾅·이명은 합성)")]
    [SerializeField] private AudioClip footstepsClip;
    [Tooltip("발소리 재생 속도. 1보다 크면 화가 나 빠르게 다가옵니다. 발소리 시간보다 클립이 짧으면 반복합니다.")]
    [SerializeField, Range(0.5f, 3f)] private float footstepsPitch = 1.4f;
    [Tooltip("멀리서 들리기 시작할 때의 발소리 크기.")]
    [SerializeField, Range(0f, 1f)] private float footstepsStartVolume = 0.12f;
    [Tooltip("문 앞에 다다랐을 때의 발소리 크기.")]
    [SerializeField, Range(0f, 1f)] private float footstepsVolume = 1f;
    [SerializeField] private AudioClip slamClip;
    [SerializeField, Range(0f, 1f)] private float slamVolume = 0.9f;
    [SerializeField] private AudioClip doorBangClip;
    [SerializeField, Range(0f, 1f)] private float doorBangVolume = 1f;
    [Tooltip("문이 열린 뒤 줌인과 함께 커지는 이명(삐이잉). 비우면 높은 사인파를 합성합니다.")]
    [SerializeField] private AudioClip ringingClip;
    [Tooltip("이명이 시작할 때의 크기(작게).")]
    [SerializeField, Range(0f, 1f)] private float ringingStartVolume = 0.03f;
    [Tooltip("다음 일차로 넘어가기 직전 이명의 가장 큰 크기.")]
    [SerializeField, Range(0f, 1f)] private float ringingVolume = 0.85f;

    [Header("시간(초, 실제 시간)")]
    [Tooltip("게임기를 쥔 손이 점점 세게 떨리는 시간.")]
    [SerializeField, Min(0f)] private float rageSeconds = 0.75f;
    [Tooltip("내리치기 직전 숨을 들이켜듯 멈추는 시간.")]
    [SerializeField, Min(0f)] private float breathSeconds = 0.14f;
    [Tooltip("게임기를 이불로 내리치는 시간. HandheldConsoleView의 평소 내림(0.3초)보다 짧게 씁니다.")]
    [SerializeField, Min(0.01f)] private float slamSeconds = 0.09f;
    [Tooltip("내리친 뒤 발소리가 들리기 전까지 조용한 시간. 발소리 시간과 합쳐 내리친 뒤 엄마가 오기까지의 시간이 됩니다.")]
    [SerializeField, Min(0f)] private float silenceSeconds = 0.6f;
    [Tooltip("발소리가 점점 커지며 다가오는 시간. 이 동안 고개를 문 쪽으로 돌립니다.")]
    [SerializeField, Min(0.1f)] private float footstepsSeconds = 3f;
    [Tooltip("문을 연 엄마 쪽으로 줌인하며 이명이 커지는 시간. 끝나면 다음 일차로 넘어갑니다.")]
    [SerializeField, Min(0f)] private float stareSeconds = 2.6f;
    [Tooltip("켜면 연출이 끝나는 즉시 다음 일차를 시작합니다. 끄면(기본) 원인 화면(GameOverCauseScreen)을 거쳐 넘어갑니다.")]
    [SerializeField] private bool advanceToNextDay = false;

    [Header("움직임")]
    [Tooltip("분노 떨림 끝의 게임기 떨림 각도.")]
    [SerializeField, Range(0f, 10f)] private float rageShakeDegrees = 2.6f;
    [Tooltip("분노 떨림 끝의 화면 떨림 각도.")]
    [SerializeField, Range(0f, 5f)] private float rageCameraDegrees = 0.6f;
    [Tooltip("내리치는 순간 화면이 아래로 튀는 각도.")]
    [SerializeField, Range(0f, 15f)] private float slamJoltDegrees = 5f;
    [Tooltip("문이 열리는 순간 화면이 움찔하는 각도.")]
    [SerializeField, Range(0f, 15f)] private float bangJoltDegrees = 3f;
    [Tooltip("고개를 문 쪽으로 다 돌리는 데 쓰는 비율(발소리 시간 대비).")]
    [SerializeField, Range(0.1f, 1f)] private float turnPortion = 0.35f;
    [Tooltip("문이 열린 뒤 엄마 쪽으로 점점 빠르게 좁힐 화면각(도).")]
    [SerializeField, Range(0f, 40f)] private float stareZoomDegrees = 24f;
    [Tooltip("엄마 눈높이(문간 바닥 기준, m). 고개를 이 높이로 돌립니다.")]
    [SerializeField, Min(0f)] private float lookHeight = 1.3f;
    [Tooltip("켜면 문이 열릴 때 문 밑 틈 불빛(HallwayDoorLight)도 함께 켭니다. 기본은 꺼서 복도 배경판의 역광만 씁니다.")]
    [SerializeField] private bool lightDoorGap = false;
    [Tooltip("Light Door Gap을 켰을 때 문틈 불빛 세기 배율(1 = 평소 문틈 불빛).")]
    [SerializeField, Min(0f)] private float hallwayBacklight = 3f;
    [Tooltip("실루엣 속 눈 밝기 배율. 공통 어두운 외형 위에서 눈만 희미하게 보이게 합니다.")]
    [SerializeField, Min(0f)] private float eyeBrightness = 1.2f;
    [Tooltip("연출 카메라의 레트로 화면 효과 강도. MainGame 카메라와 같은 1이면 평소 방 화면과 같습니다.")]
    [SerializeField, Range(0f, 1f)] private float screenEffectIntensity = 1f;

    private enum Phase { Idle, Rage, Slam, Silence, Footsteps, Stare }

    private Phase phase = Phase.Idle;
    private Coroutine routine;
    private RenderTexture renderTexture;
    private float phaseTime;
    private float jolt;
    private Vector3 basePosition;
    private Quaternion baseRotation;
    private Quaternion doorRotation;
    private float baseFieldOfView;
    private bool openedDoor;
    private HandheldConsoleView consoleView;
    private const string EyeRendererName = "Mother_Eyes";
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private const float MaxFrameStep = 1f / 30f;
    private static AudioClip synthesizedSlam;
    private static AudioClip synthesizedBang;
    private static AudioClip synthesizedRinging;

    public bool IsPlaying => phase != Phase.Idle;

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
        if (renderTexture != null)
        {
            renderTexture.Release();
            Destroy(renderTexture);
            renderTexture = null;
        }
    }

    private void HandleGameOver(EGameOverReason reason)
    {
        if (reason == EGameOverReason.LivesDepleted) Play();
    }

    // 목숨 소진 게임오버에서 자동으로 호출됩니다. 확인·조절용으로 직접 호출해도 처음부터 재생합니다.
    public void Play()
    {
        if (!isActiveAndEnabled || sourceCamera == null || sceneCamera == null || view == null) return;
        Stop();
        routine = StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        if (consoleView == null) consoleView = sourceCamera.GetComponentInChildren<HandheldConsoleView>(true);
        PrepareCamera();
        view.texture = renderTexture;
        view.color = Color.white;
        view.gameObject.SetActive(true);

        // 1) 분노: 손이 점점 세게 떨리고(게임기 화면은 떨리는 동안 실패한 미니게임을 그대로 보여 줌) 화면도 미세하게 떨립니다.
        phase = Phase.Rage;
        for (phaseTime = 0f; phaseTime < rageSeconds; phaseTime += Step())
        {
            float rage = phaseTime / Mathf.Max(0.01f, rageSeconds);
            if (consoleView != null) consoleView.SetExternalShake(rageShakeDegrees * rage * rage);
            if (impactVolume != null) impactVolume.weight = 0.25f * rage;
            yield return null;
        }
        // 숨을 들이켜듯 떨림을 멈췄다가 내리칩니다. 아주 작은 값을 남겨 게임기 화면이 계속 미니게임을 그리게 합니다(0이면 잠깐 꺼진 화면이 됨).
        if (consoleView != null) consoleView.SetExternalShake(0.05f);
        for (float t = 0f; t < breathSeconds; t += Step()) yield return null;

        // 2) 내리치기: 평소보다 빠르게 게임기를 이불로 내리고, 닿는 순간 쿵 소리와 함께 화면이 아래로 튑니다.
        phase = Phase.Slam;
        if (consoleView != null) consoleView.ForceLowerOver(slamSeconds);
        for (phaseTime = 0f; phaseTime < slamSeconds; phaseTime += Step()) yield return null;
        // Unity의 비어 있거나 파괴된 클립 참조는 != null로 판단해 기존 합성 기본값을 확실히 유지합니다.
        var slam = SoundManager.ResolveClip(SoundId.LivesDepletedSlam, slamClip);
        PlayClip(roomAudio, slam != null ? slam : SynthesizedSlam(), slamVolume, 1f);
        jolt = slamJoltDegrees;
        if (impactVolume != null) impactVolume.weight = 0.7f;

        // 3) 정적: 집 안이 조용해집니다.
        phase = Phase.Silence;
        for (phaseTime = 0f; phaseTime < silenceSeconds; phaseTime += Step())
        {
            if (impactVolume != null) impactVolume.weight = Mathf.MoveTowards(impactVolume.weight, 0f, Step() * 3f);
            yield return null;
        }
        if (impactVolume != null) impactVolume.weight = 0f;

        // 4) 다가오는 발소리: 멀리서 작게 시작해 문 앞에서 가장 커집니다. 고개는 문 쪽으로 돌립니다.
        phase = Phase.Footsteps;
        var footsteps = SoundManager.ResolveClip(SoundId.Footsteps, footstepsClip);
        if (footsteps != null)
        {
            PlayClip(doorAudio, footsteps, footstepsStartVolume, footstepsPitch);
            doorAudio.loop = true;
        }
        for (phaseTime = 0f; phaseTime < footstepsSeconds; phaseTime += Step())
        {
            float approach = phaseTime / footstepsSeconds;
            // 다가오는 동안 문 쪽 불빛은 켜지 않습니다(요청). 문이 열린 뒤의 역광만 사용합니다.
            if (doorAudio != null) doorAudio.volume = Mathf.Lerp(footstepsStartVolume, footstepsVolume, approach * Mathf.Sqrt(approach));
            yield return null;
        }

        // 5) 문 벌컥: 엄마 실루엣을 문간에 세우고 한 번에 엽니다. 복도 불빛이 역광이 됩니다.
        ShowMother();
        if (door != null && door.IsClosed)
        {
            door.SetOpenImmediate(true);
            openedDoor = true;
        }
        if (doorAudio != null) { doorAudio.Stop(); doorAudio.loop = false; }
        var bang = SoundManager.ResolveClip(SoundId.DoorBang, doorBangClip);
        PlayClip(doorAudio, bang != null ? bang : SynthesizedBang(), doorBangVolume, 1f);
        // 문 밑 틈 불빛(띠·바닥 Point Light)은 기본으로 켜지 않습니다. 엄마 실루엣의 역광은 복도 배경판(HallwayGlow)만 씁니다.
        if (lightDoorGap && hallwayLight != null) hallwayLight.SetOverrideLevel(hallwayBacklight);
        SetHallwayGlow(true);
        jolt = bangJoltDegrees;

        // 6) 줌인·이명: 화면이 점점 빠르게 엄마 쪽으로 좁혀지고(LateUpdate), 삐이잉 소리가 작게 시작해 끝으로 갈수록 커집니다.
        phase = Phase.Stare;
        var ringing = SoundManager.ResolveClip(SoundId.LivesDepletedRinging, ringingClip);
        PlayClip(roomAudio, ringing != null ? ringing : SynthesizedRinging(), ringingStartVolume, 1f);
        if (roomAudio != null) roomAudio.loop = true;
        for (phaseTime = 0f; phaseTime < stareSeconds; phaseTime += Step())
        {
            float swell = phaseTime / Mathf.Max(0.01f, stareSeconds);
            if (roomAudio != null) roomAudio.volume = Mathf.Lerp(ringingStartVolume, ringingVolume, swell * swell);
            yield return null;
        }

        // 7) 이명이 가장 클 때 끊습니다. 기본은 원인 화면(GameOverCauseScreen)으로 넘기고, advanceToNextDay면 바로 다음 일차를 시작합니다.
        routine = null;
        if (advanceToNextDay && miniGameManager != null && miniGameManager.IsGameOver)
        {
            if (roomAudio != null) roomAudio.Stop();
            miniGameManager.RestartMainGame();
        }
        Stop();
    }

    private static float Step() => Mathf.Min(Time.unscaledDeltaTime, MaxFrameStep);

    // 연출을 즉시 끝내고 빌린 표시·문·조명·게임기 상태를 원래대로 돌립니다.
    public void Stop()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        bool wasPlaying = phase != Phase.Idle;
        phase = Phase.Idle;
        jolt = 0f;
        if (!wasPlaying) return;
        // 공유 오브젝트(카메라·화면·엄마 모델)는 재생한 경우에만 끕니다. 발각 점프스케어가 쓰는 중이면 건드리지 않기 위해서입니다.
        if (view != null)
        {
            view.gameObject.SetActive(false);
            view.texture = null;
            view.color = Color.white;
        }
        if (sceneCamera != null)
        {
            sceneCamera.enabled = false;
            sceneCamera.targetTexture = null;
        }
        if (mother != null) mother.gameObject.SetActive(false);
        SetHallwayGlow(false);
        if (impactVolume != null) impactVolume.weight = 0f;
        if (hallwayLight != null) hallwayLight.ClearOverride();
        if (openedDoor && door != null) door.SetOpenImmediate(false);
        openedDoor = false;
        if (doorAudio != null) { doorAudio.Stop(); doorAudio.pitch = 1f; }
        if (doorAudio != null) doorAudio.loop = false;
        if (roomAudio != null) { roomAudio.Stop(); roomAudio.loop = false; }
        if (consoleView != null)
        {
            consoleView.SetExternalShake(0f);
            if (consoleView.IsForceLowered) consoleView.SetForceLowered(false, false);
        }
    }

    private void PrepareCamera()
    {
        int width = Mathf.Max(1, Screen.width), height = Mathf.Max(1, Screen.height);
        if (renderTexture == null || renderTexture.width != width || renderTexture.height != height)
        {
            if (renderTexture != null) { renderTexture.Release(); Destroy(renderTexture); }
            renderTexture = new RenderTexture(width, height, 24) { name = "LivesDepletedView" };
        }
        // 게임오버 순간 플레이어가 보던 그대로에서 시작하고, 발소리 동안 문간의 엄마 눈높이로 고개를 돌립니다.
        basePosition = sourceCamera.transform.position;
        baseRotation = sourceCamera.transform.rotation;
        baseFieldOfView = sourceCamera.fieldOfView;
        doorRotation = baseRotation;
        if (doorwaySpot != null)
        {
            Vector3 toDoor = doorwaySpot.position + Vector3.up * lookHeight - basePosition;
            if (toDoor.sqrMagnitude > 0.0001f) doorRotation = Quaternion.LookRotation(toDoor.normalized, Vector3.up);
        }
        sceneCamera.transform.SetPositionAndRotation(basePosition, baseRotation);
        sceneCamera.fieldOfView = baseFieldOfView;
        // 레트로 효과는 연출 카메라 자신의 값만 바꿉니다(점프스케어는 재생할 때 자기 값으로 다시 맞춤).
        var retro = sceneCamera.GetComponent<GE.Rendering.RetroScreenCamera>();
        if (retro != null) retro.Intensity = screenEffectIntensity;
        sceneCamera.targetTexture = renderTexture;
        sceneCamera.enabled = true;
    }

    // 복도 배경판은 공유 머티리얼(M_DoorGapGlow)을 쓰므로 색은 PropertyBlock으로만 바꿉니다.
    private void SetHallwayGlow(bool on)
    {
        if (hallwayGlow == null) return;
        if (on)
        {
            var block = new MaterialPropertyBlock();
            hallwayGlow.GetPropertyBlock(block);
            block.SetColor(BaseColorId, hallwayGlowColor);
            hallwayGlow.SetPropertyBlock(block);
        }
        hallwayGlow.enabled = on;
    }

    private void ShowMother()
    {
        if (mother == null || doorwaySpot == null) return;
        mother.transform.SetPositionAndRotation(doorwaySpot.position, doorwaySpot.rotation);
        mother.gameObject.SetActive(true);
        // 켜질 때 MotherAppearance가 공통 어두운 외형을 입힙니다. 그대로 실루엣으로 쓰고 눈만 희미하게 밝힙니다.
        mother.updateMode = AnimatorUpdateMode.UnscaledTime;
        mother.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        mother.applyRootMotion = false;
        mother.speed = 1f;
        mother.SetFloat("Speed", 0f);
        mother.Play(MotherActorController.LocomotionState, 0, 0f);
        mother.Update(0f);
        foreach (SkinnedMeshRenderer renderer in mother.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (renderer.name != EyeRendererName) continue;
            Material[] materials = renderer.sharedMaterials;
            for (int index = 0; index < materials.Length; index++)
            {
                if (materials[index] == null || !materials[index].HasProperty(BaseColorId)) continue;
                var block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block, index);
                Color original = materials[index].GetColor(BaseColorId);
                block.SetColor(BaseColorId, new Color(original.r * eyeBrightness, original.g * eyeBrightness, original.b * eyeBrightness, original.a));
                renderer.SetPropertyBlock(block, index);
            }
        }
    }

    private void LateUpdate()
    {
        if (phase == Phase.Idle) return;
        float t = Time.unscaledTime;
        float step = Step();

        // 시선: 발소리가 시작되면 문 쪽으로 고개를 돌리고, 그 뒤로는 문을 봅니다.
        float turn = phase == Phase.Footsteps ? Mathf.Clamp01(phaseTime / (footstepsSeconds * turnPortion))
            : phase >= Phase.Stare ? 1f : 0f;
        turn = turn * turn * (3f - 2f * turn);
        Quaternion look = Quaternion.Slerp(baseRotation, doorRotation, turn);

        // 떨림: 분노 동안 점점 커지고, 내리침·문 소리의 움찔(jolt)은 아래로 튀었다가 빠르게 돌아옵니다.
        float tremble = phase == Phase.Rage ? rageCameraDegrees * phaseTime / Mathf.Max(0.01f, rageSeconds)
            : phase == Phase.Stare ? rageCameraDegrees * 0.4f : 0f;
        jolt = Mathf.MoveTowards(jolt, 0f, step * 25f);
        Quaternion shake = Quaternion.Euler(Noise(t, 0f) * tremble + jolt, Noise(t, 7f) * tremble, Noise(t, 13f) * tremble * 0.5f);
        sceneCamera.transform.SetPositionAndRotation(basePosition, look * shake);

        // 줌인은 문이 열린 뒤 천천히 시작해 점점 빨라집니다(이명이 커지는 곡선과 같음).
        float zoomProgress = phase == Phase.Stare ? Mathf.Clamp01(phaseTime / Mathf.Max(0.01f, stareSeconds)) : 0f;
        float zoom = stareZoomDegrees * zoomProgress * zoomProgress;
        sceneCamera.fieldOfView = baseFieldOfView - zoom;

        // 실루엣은 Idle 자세로 서서 카메라를 향합니다(수평 방향만).
        if (mother != null && mother.gameObject.activeSelf)
        {
            Vector3 toCamera = Vector3.ProjectOnPlane(basePosition - mother.transform.position, Vector3.up);
            if (toCamera.sqrMagnitude > 0.0001f) mother.transform.rotation = Quaternion.LookRotation(toCamera.normalized, Vector3.up);
        }
    }

    private static float Noise(float time, float seed) => Mathf.PerlinNoise(time * 18f, seed) * 2f - 1f;

    // ---------------- 소리 ----------------

    private static void PlayClip(AudioSource source, AudioClip clip, float volume, float pitch)
    {
        if (source == null || clip == null) return;
        source.Stop();
        source.clip = clip;
        source.volume = volume;
        source.pitch = pitch;
        source.loop = false;
        source.Play();
    }

    // 이불 위로 게임기를 내리치는 둔탁한 쿵: 낮은 사인파 + 짧게 걸러진 잡음.
    private static AudioClip SynthesizedSlam()
    {
        if (synthesizedSlam != null) return synthesizedSlam;
        synthesizedSlam = Synthesize("LivesDepletedSlam", 0.45f, 11, (time, noise, state) =>
        {
            state[0] = state[0] * 0.92f + noise * 0.08f;
            float body = Mathf.Sin(time * 2f * Mathf.PI * Mathf.Lerp(95f, 55f, time * 4f)) * Mathf.Exp(-time * 14f);
            float cloth = state[0] * 6f * Mathf.Exp(-time * 30f);
            return body * 1.1f + cloth;
        });
        return synthesizedSlam;
    }

    // 문이 벽까지 벌컥 열리는 쾅: 나무 울림 두 개 + 충격 잡음.
    private static AudioClip SynthesizedBang()
    {
        if (synthesizedBang != null) return synthesizedBang;
        synthesizedBang = Synthesize("LivesDepletedDoorBang", 0.8f, 23, (time, noise, state) =>
        {
            state[0] = state[0] * 0.7f + noise * 0.3f;
            float wood = Mathf.Sin(time * 2f * Mathf.PI * 118f) * Mathf.Exp(-time * 9f) + Mathf.Sin(time * 2f * Mathf.PI * 247f) * 0.5f * Mathf.Exp(-time * 16f);
            float crack = state[0] * 2.2f * Mathf.Exp(-time * 45f);
            // 문이 벽에 부딪혀 한 번 더 울립니다.
            float rebound = time > 0.11f ? Mathf.Sin((time - 0.11f) * 2f * Mathf.PI * 140f) * 0.45f * Mathf.Exp(-(time - 0.11f) * 18f) : 0f;
            return wood + crack + rebound;
        });
        return synthesizedBang;
    }

    // 귀가 울리는 이명(삐이잉): 높은 사인파에 느린 떨림과 약한 배음을 섞습니다. 반복 재생하므로 길이를 주기의 정수배로 맞춥니다.
    // 크기 변화(작게 시작해 커짐)는 재생하는 쪽의 AudioSource.volume이 담당하고, 클립 자체는 일정한 크기입니다.
    private static AudioClip SynthesizedRinging()
    {
        if (synthesizedRinging != null) return synthesizedRinging;
        const float seconds = 2f, tone = 3500f, wobble = 2.5f;
        synthesizedRinging = Synthesize("LivesDepletedRinging", seconds, 31, (time, noise, state) =>
        {
            // 위상을 직접 쌓아 떨림을 넣어도 끊기지 않게 합니다. 2초 동안 떨림 5주기라 반복 이음새가 맞습니다.
            state[0] += 2f * Mathf.PI * tone * (1f + 0.004f * Mathf.Sin(time * 2f * Mathf.PI * wobble)) / 44100f;
            return Mathf.Sin(state[0]) + 0.18f * Mathf.Sin(state[0] * 2f) + 0.06f * Mathf.Sin(state[0] * 3.01f);
        }, false);
        return synthesizedRinging;
    }

    // fadeTail: 한 번 재생하는 소리의 끝 0.03초를 줄여 딸깍임을 막습니다. 반복 재생하는 이명은 끄고 씁니다.
    private static AudioClip Synthesize(string name, float seconds, int seed, System.Func<float, float, float[], float> sample, bool fadeTail = true)
    {
        const int rate = 44100;
        int count = (int)(rate * seconds);
        var data = new float[count];
        var random = new System.Random(seed);
        var state = new float[2];
        float peak = 0.0001f;
        for (int i = 0; i < count; i++)
        {
            float time = i / (float)rate;
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            data[i] = sample(time, noise, state) * (fadeTail ? Mathf.Clamp01((seconds - time) / 0.03f) : 1f);
            peak = Mathf.Max(peak, Mathf.Abs(data[i]));
        }
        for (int i = 0; i < count; i++) data[i] *= 0.95f / peak;
        var clip = AudioClip.Create(name, count, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}
