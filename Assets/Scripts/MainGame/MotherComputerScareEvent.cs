using System.Collections;
using UnityEngine;

// 컴퓨터 경고와 의자의 위치만 제어하는 안전한 연출입니다. 엄마·방문 참조나 게임오버 호출은 갖지 않습니다.
public sealed class MotherComputerScareEvent : MainGameEventBase
{
    public enum ScarePhase { Idle, Warning, MovingOut, Holding, Returning }

    [SerializeField] private AudioSource computerSource;
    [SerializeField] private AudioClip computerClip;
    [SerializeField] private Renderer monitorRenderer;
    [SerializeField, Min(0)] private int screenMaterialSlot = 1;
    [SerializeField] private Material warningScreenMaterial;
    [Tooltip("좌석과 바퀴를 포함해 함께 움직일 의자 전체 루트입니다.")]
    [SerializeField] private Transform chair;
    [Tooltip("의자가 밀려 나갈 목표 위치입니다. 이 Transform을 하이어라키나 Scene 뷰에서 옮겨 이동 거리를 조절합니다.")]
    [SerializeField] private Transform chairMovedPosition;

    [Header("Computer Scare Timing (Seconds)")]
    [Tooltip("기존 컴퓨터 이벤트와 같은 화면 변화와 Computer_Noise를 유지하는 시간입니다.")]
    [SerializeField, Min(0f)] private float noiseSeconds = 1.5f;
    [Tooltip("화면이 복원되는 순간부터 의자가 목표 위치까지 부드럽게 이동하는 시간입니다.")]
    [SerializeField, Min(0f)] private float moveOutSeconds = 0.35f;
    [Tooltip("의자가 목표 위치에 도착한 뒤 머무르는 시간입니다.")]
    [SerializeField, Min(0f)] private float chairHoldSeconds = 0.5f;
    [Tooltip("목표 위치에서 이벤트 시작 전의 의자 위치로 부드럽게 돌아오는 시간입니다.")]
    [SerializeField, Min(0f)] private float returnSeconds = 0.35f;

    private Material[] originalMonitorMaterials;
    private AudioClip originalClip;
    private bool originalLoop;
    private bool hasSavedAudio;
    private Vector3 originalChairLocalPosition;
    private bool hasSavedChairPosition;

    public ScarePhase Phase { get; private set; }
    public override bool CanRun =>
        computerSource != null && computerSource.isActiveAndEnabled && computerClip != null &&
        monitorRenderer != null && warningScreenMaterial != null &&
        screenMaterialSlot >= 0 && screenMaterialSlot < monitorRenderer.sharedMaterials.Length &&
        chair != null && chairMovedPosition != null;
    // Director와 심장 소리가 공유하는 위험 구간은 연출 내내 꺼 둡니다. 게임기를 열어 두어도 안전합니다.
    public override bool IsDetectionActive => false;

    // 어려움의 시간만 복사합니다. 배우·소리·경로와 발각 조건은 기존 이벤트 구현을 공유합니다.
    public override void ApplyDifficulty(MainGameDifficultyProfile profile)
    {
        var timing = profile.computerScare;
        noiseSeconds = Mathf.Max(0f, timing.noiseSeconds);
        moveOutSeconds = Mathf.Max(0f, timing.moveOutSeconds);
        chairHoldSeconds = Mathf.Max(0f, timing.chairHoldSeconds);
        returnSeconds = Mathf.Max(0f, timing.returnSeconds);
    }

    protected override IEnumerator ExecuteEvent()
    {
        // 매 실행 직전 위치를 저장해 디자이너가 옮긴 의자 배치를 다음 실행과 취소에서도 보존합니다.
        originalChairLocalPosition = chair.localPosition;
        hasSavedChairPosition = true;
        Phase = ScarePhase.Warning;
        if (noiseSeconds > 0f)
        {
            StartWarning();
            yield return new WaitForSeconds(noiseSeconds);
            StopWarning();
        }

        // 화면 복원과 같은 프레임에 이동을 시작하고, 목표 지점에 도착한 뒤부터 유지 시간을 셉니다.
        Phase = ScarePhase.MovingOut;
        Vector3 destination = chair.parent != null
            ? chair.parent.InverseTransformPoint(chairMovedPosition.position)
            : chairMovedPosition.position;
        yield return MoveChair(destination, moveOutSeconds);
        Phase = ScarePhase.Holding;
        yield return new WaitForSeconds(chairHoldSeconds);
        Phase = ScarePhase.Returning;
        yield return MoveChair(originalChairLocalPosition, returnSeconds);
        RestoreChairPosition();
        Phase = ScarePhase.Idle;
    }

    private void StartWarning()
    {
        originalClip = computerSource.clip;
        originalLoop = computerSource.loop;
        hasSavedAudio = true;
        // 원래 소스 복원은 그대로 유지하며 공용 모니터 잡음을 사용합니다.
        computerSource.clip = SoundManager.ResolveClip(SoundId.ComputerNoise, computerClip);
        // Inspector에서 클립 길이보다 긴 경고를 설정해도 지정 시간 내내 잡음이 이어지도록 반복합니다.
        computerSource.loop = true;
        computerSource.Play();
        Material[] materials = monitorRenderer.sharedMaterials;
        originalMonitorMaterials = (Material[])materials.Clone();
        materials[screenMaterialSlot] = warningScreenMaterial;
        monitorRenderer.sharedMaterials = materials;
    }

    // 정상 종료와 강제 전환 모두 같은 복원 경로를 사용해 다음 컴퓨터 이벤트에 경고 재질을 넘기지 않습니다.
    private void StopWarning()
    {
        if (hasSavedAudio && computerSource != null)
        {
            computerSource.Stop();
            computerSource.clip = originalClip;
            computerSource.loop = originalLoop;
        }
        hasSavedAudio = false;
        if (originalMonitorMaterials != null && monitorRenderer != null)
            monitorRenderer.sharedMaterials = originalMonitorMaterials;
        originalMonitorMaterials = null;
    }

    private IEnumerator MoveChair(Vector3 destination, float seconds)
    {
        Vector3 start = chair.localPosition;
        float duration = Mathf.Max(0f, seconds);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            yield return null;
            elapsed += Time.deltaTime;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            chair.localPosition = Vector3.Lerp(start, destination, blend);
        }
        // 0초 이동도 허용하고 마지막 위치를 정확히 맞춰 반복 실행에 따른 의자 위치 오차를 막습니다.
        chair.localPosition = destination;
    }

    private void RestoreChairPosition()
    {
        if (hasSavedChairPosition && chair != null) chair.localPosition = originalChairLocalPosition;
        hasSavedChairPosition = false;
    }

    protected override void OnCancelled()
    {
        // 개발자 즉시 실행·씬 종료·게임 종료로 중단되면 화면·소리·의자를 즉시 원래 상태로 돌립니다.
        StopWarning();
        RestoreChairPosition();
        Phase = ScarePhase.Idle;
    }

    private void OnValidate()
    {
        screenMaterialSlot = Mathf.Max(0, screenMaterialSlot);
        noiseSeconds = Mathf.Max(0f, noiseSeconds);
        moveOutSeconds = Mathf.Max(0f, moveOutSeconds);
        chairHoldSeconds = Mathf.Max(0f, chairHoldSeconds);
        returnSeconds = Mathf.Max(0f, returnSeconds);
    }
}
