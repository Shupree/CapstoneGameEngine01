using UnityEngine;

// 기존 AudioSource에 출력 분류만 더합니다. 위치·거리 감쇠·pitch·loop·재생·취소는 기존 소유자가 계속 제어합니다.
[DefaultExecutionOrder(-900)]
[DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
public sealed class SoundSource : MonoBehaviour
{
    [SerializeField] private SoundBus category;
    private AudioSource source;
    private SoundManager registeredManager;
    public SoundBus Category => category;
    public AudioSource Source => source != null ? source : source = GetComponent<AudioSource>();

    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        registeredManager = SoundManager.Singleton;
        if (registeredManager != null) registeredManager.Register(this);
    }

    private void OnDisable()
    {
        // 씬 언로드 때 전역 매니저가 이전 씬의 소스를 계속 보관하지 않도록 등록만 해제합니다.
        if (registeredManager != null) registeredManager.Unregister(this);
        registeredManager = null;
    }

    // 에디터의 씬 빌더와 런타임의 새 음원 모두 같은 분류 설정을 사용합니다.
    public void SetCategory(SoundBus value)
    {
        if (registeredManager != null) registeredManager.Unregister(this);
        category = value;
        if (registeredManager != null) registeredManager.Register(this);
    }
}
