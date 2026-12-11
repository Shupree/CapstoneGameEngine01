using System.Collections;
using UnityEngine;

// 일반·돌진 방문이 퇴장 코루틴에서 공유합니다. 자체 이벤트 추첨이나 발각 판정은 만들지 않습니다.
public sealed class MotherDoorGapPeek : MonoBehaviour
{
    public enum PeekPhase { Idle, ClosingToGap, Waiting, Watching, Closing }
    [SerializeField] private DoorController door;
    [SerializeField] private MotherActorController mother;
    [Tooltip("문틈에서 바라볼 배우의 위치·회전입니다. 몸을 앞으로 숙인 각도도 이 Transform에서 조절합니다.")]
    [SerializeField] private Transform peekPoint;
    [Tooltip("문틈 관찰 중에만 얼굴을 비추는 보조 조명입니다. 밝기와 범위는 해당 Light에서 조절합니다.")]
    [SerializeField] private Light faceLight;
    [Header("어려움 프로필에서 적용되는 설정")]
    [SerializeField, Range(0f,100f)] private float chancePercent = 50f;
    [SerializeField, Range(0.05f,0.95f)] private float gapOpenness = 0.3f;
    [SerializeField, Min(0f)] private float beforePeekSeconds = 0.5f;
    [SerializeField, Min(0f)] private float watchSeconds = 0.8f;
    private bool hardMode;
    private int sequence;
    public PeekPhase Phase { get; private set; }
    public bool WasPeekUsed { get; private set; }
    public bool IsConfigured => door != null && mother != null && mother.IsConfigured && peekPoint != null;

    // Director가 어려움의 두 문 이벤트에 적용할 때만 호출합니다. 보통에서는 기본값이 있어도 실행하지 않습니다.
    public void ApplyDifficulty(MainGameDifficultyProfile profile)
    {
        if (profile == null || profile.doorGapPeek == null) return;
        hardMode = true;
        var settings = profile.doorGapPeek;
        chancePercent = Mathf.Clamp(settings.chancePercent,0f,100f);
        gapOpenness = Mathf.Clamp(settings.gapOpenness,0.05f,0.95f);
        beforePeekSeconds = Mathf.Max(0f,settings.beforePeekSeconds);
        watchSeconds = Mathf.Max(0f,settings.watchSeconds);
    }

    private bool ShouldPeek(float roll) => hardMode && chancePercent > 0f && (chancePercent >= 100f || roll < chancePercent * 0.01f);

    public IEnumerator CloseAfterExit()
    {
        int current = ++sequence;
        if (faceLight != null) faceLight.enabled = false;
        // 보통·0%·100%에서는 불필요한 난수를 소비하지 않습니다. 방문 종류의 가중치와 독립된 조건부 추첨입니다.
        WasPeekUsed = ShouldPeek(hardMode && chancePercent > 0f && chancePercent < 100f ? Random.value : 0f);
        if (WasPeekUsed)
        {
            Phase = PeekPhase.ClosingToGap;
            door.MoveToOpenness(Mathf.Clamp(gapOpenness,0.05f,0.95f));
            while (IsCurrent(current) && door.IsMoving) yield return null;
            if (!IsCurrent(current)) yield break;
            Phase = PeekPhase.Waiting;
            yield return new WaitForSeconds(Mathf.Max(0f,beforePeekSeconds));
            if (!IsCurrent(current)) yield break;
            // 동일한 모델을 Idle 자세로 다시 보여 줍니다. 위치·숙인 각도는 PeekPoint가 소유하며 다음 ShowAt에서 복원됩니다.
            mother.ShowAt(peekPoint);
            if (faceLight != null) faceLight.enabled = true;
            Phase = PeekPhase.Watching;
            yield return new WaitForSeconds(Mathf.Max(0f,watchSeconds));
            if (!IsCurrent(current)) yield break;
            if (faceLight != null) faceLight.enabled = false;
            mother.Hide();
        }
        Phase = PeekPhase.Closing;
        door.Close();
        while (IsCurrent(current) && !door.IsClosed) yield return null;
        if (IsCurrent(current)) Phase = PeekPhase.Idle;
    }

    private bool IsCurrent(int current) => current == sequence && isActiveAndEnabled;

    // 코루틴은 방문 이벤트가 소유합니다. 취소 토큰으로 대기 뒤 재등장을 막고, 소유 중인 문·배우만 정리합니다.
    public void Cancel()
    {
        sequence++;
        if (faceLight != null) faceLight.enabled = false;
        if (Phase != PeekPhase.Idle)
        {
            if (mother != null) mother.Hide();
            if (door != null) door.SetOpenImmediate(false);
        }
        Phase = PeekPhase.Idle;
    }
    private void OnDisable() => Cancel();
}
