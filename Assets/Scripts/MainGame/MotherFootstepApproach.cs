using System.Collections;
using UnityEngine;

// 문 방문·돌진·천장·발소리 전용 이벤트가 난이도와 관계없이 같은 접근 음량을 사용합니다.
internal sealed class MotherFootstepApproach
{
    private const float StartRatio = 0.3f;
    private AudioSource activeSource;
    private float originalVolume;

    // 첫 샘플부터 작게 시작하고 실제 재생 위치를 따릅니다. 뒤따르는 연출은 기존처럼 재생 종료 직후 이어집니다.
    public IEnumerator Play(AudioSource source, AudioClip fallback)
    {
        activeSource = source;
        originalVolume = source.volume;
        var clip = SoundManager.ResolveClip(SoundId.Footsteps, fallback);
        source.clip = clip;
        source.loop = false;
        source.volume = originalVolume * StartRatio;
        source.Play();
        while (source.isPlaying)
        {
            float progress = source.timeSamples / (float)clip.samples;
            source.volume = originalVolume * Mathf.SmoothStep(StartRatio, 1f, progress);
            yield return null;
        }
        RestoreVolume();
    }

    // StopCoroutine은 재생 루프 아래의 복원 코드를 건너뛸 수 있어 각 이벤트의 취소 경로에서도 호출합니다.
    public void RestoreVolume()
    {
        if (activeSource != null) activeSource.volume = originalVolume;
        activeSource = null;
    }
}
