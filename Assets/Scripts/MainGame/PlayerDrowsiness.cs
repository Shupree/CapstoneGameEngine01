using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// 졸음 게이지: 게임기를 내린(Shift 숨김) 동안 차오르고, 게임기를 들고 있는 동안 천천히 줄어듭니다.
// 엄마 이벤트가 진행 중이면 덜 차서, 엄마가 올 때 숨는 것은 괜찮지만 미리 내려놓고 버티는 플레이는 막습니다.
//
// 연결 계약
// - 매니저(IsMiniGameHidden·IsGameOver·IsGameFinished·IsTransitioning)와 Director(State·ActiveEvent)를 조회만 합니다.
//   숨김·발각 판정·입력은 바꾸지 않으며, 없는 싱글턴을 만들지 않도록 Inspector 참조만 씁니다.
// - 게이지는 전역 시간(Time.deltaTime)으로 움직입니다. 게임오버(timeScale 0)·일차 전환 중에는 멈추고, Tab 정지는 미니게임만 멈추므로 계속 흐릅니다.
// - 가득 차면 공통 게임오버 경로 TriggerGameOver(EGameOverReason.FellAsleep)를 한 번 요청합니다.
//   잠드는 연출과 다음 일차 전환은 FallAsleepScene이 같은 GameOverTriggered로 맡습니다.
// - 화면 표시는 UI 없이 검은 Vignette 전역 Volume(DrowsinessProfile)의 가중치만 바꿉니다. 미니게임 카메라는 후처리가 꺼져 있어 영향을 받지 않습니다.
//   발각 경고(DetectionWarningVignette, 우선순위 40)가 켜지면 그쪽 붉은 비네트가 위에 섞입니다.
// - 졸릴수록 화면을 흐리고 울렁거리게 해서 플레이에 불이익을 줍니다. 세 효과는 서로 다른 구간에서 켜집니다.
//   · 비네트: 0~50%는 옅게(최대 Vignette Knee Weight) 늘다가 50%부터 급격히 진해집니다. 블러도 이 값을 따라갑니다.
//   · 블러: 레트로 패스 안에서 화면 가장자리부터 흐립니다(중앙은 또렷함). 미니게임·방·하트 모두 같은 방식입니다.
//   · 울렁거림: 비네트와 별개로 Wobble Start(60%)부터 가득 찰 때까지 늘어납니다.
//   · 미니게임 화면: 미니게임 카메라의 레트로 패스(RetroScreenMiniGameApplier.SetDrowsyEffect)에 블러·출렁임을 넣습니다.
//     카메라 출력·viewport·화면 색은 그대로라 목숨 하트 위치도 흔들리지 않습니다.
//   · 목숨 하트: 미니게임 패스 밖 오버레이 캔버스라 후처리를 받지 않으므로, 하트 Graphic에만 졸음 UI 머티리얼(UI/GE/DrowsyBlur)
//     사본을 씌워 같은 세기로 흐리고 출렁이게 합니다. 졸음이 0이면 머티리얼을 빼 원래 UI 기본 머티리얼로 돌립니다(하트 코드는 그대로).
//   · 방: 블러 Volume(Drowsiness/Blur)의 Retro Screen blur와 Lens Distortion을 가중치 1로 두고 값은 이 스크립트가 실행 중 사본 프로필에 씁니다.
//     Lens Distortion 출렁임은 게임기를 내린 만큼만 넣습니다(든 상태에서 방만 휘면 게임기 테두리와 미니게임 화면이 어긋나 보임).
// - 새 MainGame(Retry·다음 일차)마다 0에서 시작합니다.
// 씬 배치는 Tools > Art > Place Drowsiness가 만듭니다(저장 안 함).
[DisallowMultipleComponent]
public sealed class PlayerDrowsiness : MonoBehaviour
{
    [Header("연결")]
    [SerializeField] private MiniGameManager miniGameManager;
    [SerializeField] private MainGameEventDirector eventDirector;
    [Tooltip("검은 Vignette 전역 Volume. 가중치를 게이지에 맞춰 바꿉니다.")]
    [SerializeField] private Volume volume;

    [Header("게이지")]
    [Tooltip("엄마 이벤트가 없을 때 게임기를 계속 내리고 있으면 빈 게이지가 가득 차기까지 걸리는 시간(초).")]
    [SerializeField, Min(0.1f)] private float secondsToFillWhileHidden = 20f;
    [Tooltip("엄마 이벤트(안전 연출 포함)가 진행 중일 때 차오르는 속도 배율. 낮을수록 이벤트에 맞춰 숨는 것이 부담이 적습니다.")]
    [SerializeField, Range(0f, 1f)] private float eventFillMultiplier = 0.25f;
    [Tooltip("게임기를 들고 있을 때 가득 찬 게이지가 다 빠지기까지 걸리는 시간(초).")]
    [SerializeField, Min(0.1f)] private float secondsToDrainWhilePlaying = 60f;

    [Header("화면 (Vignette Volume 가중치)")]
    [Tooltip("이 게이지 값까지는 비네트가 천천히(최대 Vignette Knee Weight) 늘고, 넘으면 급격히 진해집니다.")]
    [SerializeField, Range(0.05f, 0.95f)] private float vignetteKnee = 0.5f;
    [Tooltip("Vignette Knee 시점의 비네트 가중치(0~1).")]
    [SerializeField, Range(0f, 1f)] private float vignetteKneeWeight = 0.2f;
    [Tooltip("Knee 이후 곡선. 1보다 작을수록 Knee 직후에 더 빨리 진해집니다.")]
    [SerializeField, Range(0.2f, 2f)] private float vignetteRise = 0.6f;
    [Tooltip("잠듦 외의 게임오버·목표 달성 때 비네트가 사라지는 속도(가중치/초, 실제 시간).")]
    [SerializeField, Min(0.1f)] private float clearSpeed = 2.5f;

    [Header("블러(비네트 곡선)·울렁거림(별도 구간)")]
    [Tooltip("Retro Screen blur·Lens Distortion 전역 Volume(Drowsiness/Blur). 실행 중 사본 프로필의 값을 이 스크립트가 정합니다.")]
    [SerializeField] private Volume blurVolume;
    [Tooltip("미니게임 화면에 블러·출렁임을 넣을 레트로 효과 적용기(Main Camera의 RetroScreenMiniGameApplier).")]
    [SerializeField] private GE.Rendering.RetroScreenMiniGameApplier miniGameScreen;
    [Tooltip("게임기를 내린 정도(LoweredAmount)를 읽어 방 출렁임 세기를 정합니다. 조회만 합니다.")]
    [SerializeField] private HandheldConsoleView consoleView;
    [Tooltip("가득 찼을 때 미니게임 화면·하트 가장자리를 어둡게 하는 정도(0~1). 방 비네트와 같은 곡선입니다. 방 쪽 세기는 DrowsinessProfile의 Vignette Intensity입니다.")]
    [SerializeField, Range(0f, 1f)] private float maxScreenVignette = 0.6f;
    [Tooltip("가득 찼을 때 가장자리 흐림 세기(0~1). 미니게임 화면·방·하트에 같이 씁니다. 중앙은 항상 또렷합니다.")]
    [SerializeField, Range(0f, 1f)] private float maxBlur = 0.6f;
    [Tooltip("미니게임 화면 위에 따로 그리는 목숨 하트. 졸음 동안 아래 머티리얼 사본을 씌웁니다.")]
    [SerializeField] private Graphic[] hearts;
    [Tooltip("UI/GE/DrowsyBlur 셰이더 머티리얼. 실행 중에는 사본만 바꿉니다.")]
    [SerializeField] private Material heartMaterial;
    [Tooltip("울렁거림이 시작되는 게이지 값. 여기서 가득 찰 때까지 0→최대로 늘어납니다(비네트와 별개).")]
    [SerializeField, Range(0f, 0.99f)] private float wobbleStart = 0.6f;
    [Tooltip("가득 찼을 때 미니게임 화면 출렁임 세기(0~1).")]
    [SerializeField, Range(0f, 1f)] private float maxScreenWobble = 0.3f;
    [Tooltip("가득 찼을 때 게임기를 내린 상태의 방 출렁임(Lens Distortion) 최대 세기.")]
    [SerializeField, Range(0f, 1f)] private float maxWarp = 0.12f;
    [Tooltip("출렁임 속도(초당 주기).")]
    [SerializeField, Min(0.01f)] private float wobbleSpeed = 0.35f;

    [Header("조회용")]
    [SerializeField, Range(0f, 1f)] private float drowsiness;

    private bool sleepRequested;
    private GE.Rendering.RetroScreenVolume blur;
    private LensDistortion warp;
    private float wobbleWeight;
    private Material heartInstance;
    private static readonly int BlurId = Shader.PropertyToID("_Blur");
    private static readonly int WobbleId = Shader.PropertyToID("_Wobble");
    private static readonly int TimeId = Shader.PropertyToID("_DrowsyTime");
    private static readonly int VignetteId = Shader.PropertyToID("_Vignette");
    private static readonly int VignetteSmoothnessId = Shader.PropertyToID("_VignetteSmoothness");

    /// <summary>현재 졸음(0 = 맑음, 1 = 잠듦). 테스트·다른 연출에서 읽기 전용으로 사용합니다.</summary>
    public float Value => drowsiness;
    /// <summary>가득 차 잠듦 게임오버를 요청했는지 여부입니다.</summary>
    public bool SleepRequested => sleepRequested;
    /// <summary>이번 프레임에 엄마 이벤트 때문에 느리게 차는 중인지(조회용)입니다.</summary>
    public bool IsEventSlowed => IsEventRunning();

    private void Awake()
    {
        // 공유 프로필 에셋을 바꾸지 않도록 실행 중 사본(profile)에서 구성 요소를 가져옵니다.
        if (blurVolume == null) return;
        VolumeProfile profile = blurVolume.profile;
        profile.TryGet(out blur);
        profile.TryGet(out warp);
        blurVolume.weight = 0f;
    }

    private void OnDisable()
    {
        if (volume != null) volume.weight = 0f;
        if (blurVolume != null) blurVolume.weight = 0f;
        if (miniGameScreen != null) miniGameScreen.SetDrowsyEffect(0f, 0f, 0f);
        ApplyHearts(0f, 0f, 0f);
    }

    private void OnDestroy()
    {
        if (heartInstance != null) Destroy(heartInstance);
    }

    // 하트에 졸음 머티리얼 사본을 씌우거나(세기 > 0) 빼서 원래 UI 기본 머티리얼로 돌립니다.
    private void ApplyHearts(float blurAmount, float wobbleAmount, float vignetteAmount)
    {
        if (hearts == null || heartMaterial == null) return;
        bool active = blurAmount > 0.001f || wobbleAmount > 0.001f || vignetteAmount > 0.001f;
        if (active && heartInstance == null) heartInstance = new Material(heartMaterial) { name = heartMaterial.name + " (Drowsy)" };
        if (heartInstance != null)
        {
            heartInstance.SetFloat(BlurId, blurAmount);
            heartInstance.SetFloat(WobbleId, wobbleAmount);
            heartInstance.SetFloat(TimeId, Time.unscaledTime);
            heartInstance.SetFloat(VignetteId, vignetteAmount);
            // 미니게임 화면 비네트와 퍼지는 범위를 맞춥니다.
            if (miniGameScreen != null) heartInstance.SetFloat(VignetteSmoothnessId, miniGameScreen.MiniGameSettings.vignetteSmoothness);
        }
        Material wanted = active ? heartInstance : null;
        foreach (Graphic heart in hearts)
        {
            if (heart != null && heart.material != (wanted != null ? wanted : heart.defaultMaterial)) heart.material = wanted;
        }
    }

    private void Update()
    {
        if (miniGameManager == null) return;
        bool ended = miniGameManager.IsGameOver || miniGameManager.IsGameFinished;
        if (!ended && !miniGameManager.IsTransitioning)
        {
            if (miniGameManager.IsMiniGameHidden)
            {
                float rate = 1f / secondsToFillWhileHidden;
                if (IsEventRunning()) rate *= eventFillMultiplier;
                drowsiness = Mathf.Min(1f, drowsiness + rate * Time.deltaTime);
            }
            else
            {
                drowsiness = Mathf.Max(0f, drowsiness - Time.deltaTime / secondsToDrainWhilePlaying);
            }
            if (drowsiness >= 1f) RequestSleep();
        }
        UpdateVolume(ended);
        UpdateWobbleWeight(ended);
        UpdateBlurAndWobble(volume != null ? volume.weight : (ended ? 0f : WeightFor(drowsiness)), wobbleWeight);
    }

    // 울렁거림 가중치: 비네트와 별개로 wobbleStart부터 늘어납니다. 잠듦은 유지하고 다른 종료에서는 비네트처럼 걷어 냅니다.
    private void UpdateWobbleWeight(bool ended)
    {
        if (ended)
        {
            bool asleep = miniGameManager.IsGameOver && miniGameManager.GameOverReason == EGameOverReason.FellAsleep;
            wobbleWeight = asleep ? 1f : Mathf.MoveTowards(wobbleWeight, 0f, clearSpeed * Time.unscaledDeltaTime);
            return;
        }
        wobbleWeight = Mathf.InverseLerp(wobbleStart, 1f, drowsiness);
    }

    // blurEffect는 비네트 가중치, wobbleEffect는 울렁거림 가중치(각 0~1)입니다.
    private void UpdateBlurAndWobble(float blurEffect, float wobbleEffect)
    {
        float amount = maxBlur * blurEffect;
        float wobble = maxScreenWobble * wobbleEffect;
        bool active = amount > 0.001f || wobbleEffect > 0.001f;
        if (blurVolume != null) blurVolume.weight = active ? 1f : 0f;
        // 방 블러: 방 카메라의 레트로 패스가 가장자리부터 흐립니다.
        if (blur != null) blur.blur.value = amount;
        if (warp != null)
        {
            // 실제 시간 기반의 느린 출렁임. 가로·세로 배율을 어긋나게 움직여 울렁거리는 느낌을 줍니다.
            // 게임기를 든 동안에는 미니게임 화면이 따로 그려지므로 방만 휘지 않게 내린 정도만큼만 넣습니다.
            float lowered = consoleView != null ? consoleView.LoweredAmount : 1f;
            float phase = Time.unscaledTime * wobbleSpeed * Mathf.PI * 2f;
            warp.intensity.value = maxWarp * wobbleEffect * lowered * Mathf.Sin(phase);
            warp.xMultiplier.value = 0.75f + 0.25f * Mathf.Sin(phase * 0.71f + 1.3f);
            warp.yMultiplier.value = 0.75f + 0.25f * Mathf.Sin(phase * 0.53f + 2.1f);
        }
        float shade = maxScreenVignette * blurEffect;
        if (miniGameScreen != null) miniGameScreen.SetDrowsyEffect(amount, wobble, shade);
        ApplyHearts(amount, wobble, shade);
    }

    // 가득 찬 순간 한 번만 공통 게임오버를 요청합니다. 이미 다른 원인으로 끝났다면 매니저가 무시합니다.
    private void RequestSleep()
    {
        if (sleepRequested) return;
        sleepRequested = true;
        miniGameManager.TriggerGameOver(EGameOverReason.FellAsleep);
    }

    private void UpdateVolume(bool ended)
    {
        if (volume == null) return;
        if (ended)
        {
            // 잠든 경우는 잠드는 연출이 끝까지 어두운 가장자리를 유지하고, 다른 종료는 실제 시간으로 걷어 냅니다.
            bool asleep = miniGameManager.IsGameOver && miniGameManager.GameOverReason == EGameOverReason.FellAsleep;
            volume.weight = asleep ? 1f : Mathf.MoveTowards(volume.weight, 0f, clearSpeed * Time.unscaledDeltaTime);
            return;
        }
        volume.weight = WeightFor(drowsiness);
    }

    // 0~Knee는 직선으로 Knee Weight까지만 옅게, Knee 이후는 1까지 급격히(Rise < 1) 진해집니다.
    private float WeightFor(float value)
    {
        if (value <= 0f) return 0f;
        if (value < vignetteKnee) return vignetteKneeWeight * (value / vignetteKnee);
        float t = Mathf.InverseLerp(vignetteKnee, 1f, value);
        return Mathf.Lerp(vignetteKneeWeight, 1f, Mathf.Pow(t, vignetteRise));
    }

    private bool IsEventRunning() =>
        eventDirector != null && eventDirector.State == MainGameEventDirector.DirectorState.Running && eventDirector.ActiveEvent != null;

    /// <summary>개발자 도구·테스트용으로 게이지를 직접 정합니다. 1이면 다음 프레임에 잠듦 게임오버를 요청합니다.</summary>
    public void SetValueForDevelopment(float value)
    {
        drowsiness = Mathf.Clamp01(value);
    }
}
