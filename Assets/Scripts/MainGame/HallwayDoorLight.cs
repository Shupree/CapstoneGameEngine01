using UnityEngine;

// 방문 아래 틈으로 복도 불빛이 새어 드는 연출입니다.
// 엄마가 올 때(발소리 재생 중·방문이 열려 있는 동안) 자동으로 켜는 동작은 요청에 따라 기본으로 끕니다(Glow On Approach).
// 켜면 연결된 발소리 AudioSource 중 하나가 재생 중이거나 방문이 닫혀 있지 않을 때 불빛을 켭니다. 이벤트 순서·발각 판정은 건드리지 않고 읽기만 합니다.
// 문틈 띠(Unlit 사각형)는 PropertyBlock으로 색만 바꿔 공유 머티리얼을 수정하지 않습니다.
// 목숨 소진 장면(MotherLivesDepletedScene)은 이 설정과 관계없이 SetOverrideLevel/ClearOverride로 밝기를 직접 정해 문이 열린 뒤의 복도 역광으로만 씁니다.
// 씬 배치는 Tools > Art > Place MainGame Feedback FX가 만듭니다.
public sealed class HallwayDoorLight : MonoBehaviour
{
    [SerializeField] private AudioSource[] footstepSources;
    [SerializeField] private DoorController door;
    [SerializeField] private Light spillLight;
    [SerializeField] private Renderer gapStrip;
    [SerializeField, Min(0f)] private float maxIntensity = 1.2f;
    [SerializeField] private Color gapColor = new Color(1f, 0.78f, 0.5f);
    [Tooltip("켜지고 꺼지는 데 걸리는 시간(초).")]
    [SerializeField, Min(0.01f)] private float fadeSeconds = 0.6f;
    [Tooltip("엄마가 올 때(발소리·문 열림) 문틈 불빛을 자동으로 켭니다. 기본은 꺼짐이며, 꺼져 있으면 목숨 소진 장면의 역광만 사용합니다.")]
    [SerializeField] private bool glowOnApproach;

    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private MaterialPropertyBlock block;
    private float level;
    // 외부 연출(목숨 소진 장면)이 정한 밝기. 0 이상이면 발소리·문 상태 대신 이 값을 그대로 씁니다(1 = 평소 최대, 그 이상은 역광).
    private float overrideLevel = -1f;

    /// <summary>외부 연출이 불빛 밝기를 직접 정합니다. 게임오버의 timeScale 0에서도 즉시 반영됩니다.</summary>
    public void SetOverrideLevel(float value)
    {
        overrideLevel = Mathf.Max(0f, value);
        level = overrideLevel;
        Apply();
    }

    /// <summary>외부 연출의 밝기 지정을 풀고 불빛을 끈 상태에서 원래 규칙(발소리·문 열림)으로 돌아갑니다.</summary>
    public void ClearOverride()
    {
        if (overrideLevel < 0f) return;
        overrideLevel = -1f;
        level = 0f;
        Apply();
    }

    private void OnEnable()
    {
        level = 0f;
        Apply();
    }

    private void Update()
    {
        if (overrideLevel >= 0f) return;
        bool approaching = glowOnApproach && door != null && !door.IsClosed;
        if (glowOnApproach && !approaching && footstepSources != null)
            foreach (var source in footstepSources)
                if (source != null && source.isPlaying) { approaching = true; break; }
        // 게임오버의 timeScale 0에서는 그 상태로 멈춥니다.
        level = Mathf.MoveTowards(level, approaching ? 1f : 0f, Time.deltaTime / fadeSeconds);
        Apply();
    }

    private void Apply()
    {
        if (spillLight != null)
        {
            spillLight.intensity = maxIntensity * level;
            spillLight.enabled = level > 0f;
        }
        if (gapStrip != null)
        {
            if (block == null) block = new MaterialPropertyBlock();
            gapStrip.GetPropertyBlock(block);
            block.SetColor(BaseColorId, gapColor * level);
            gapStrip.SetPropertyBlock(block);
            gapStrip.enabled = level > 0f;
        }
    }
}
