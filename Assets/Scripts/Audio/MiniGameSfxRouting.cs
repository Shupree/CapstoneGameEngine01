using GE.MiniGames;
using UnityEngine;

// 미니게임 컨트롤러가 실행 중 자동으로 만든 효과음 소스(MiniGameSfx)에 SoundSource(MiniGame 그룹)를 붙입니다.
// 미니게임 어셈블리는 SoundManager·SoundSource를 참조할 수 없으므로, 메인 쪽이 공개 연결 지점(SfxSourceCreated)을 채웁니다.
// 씬에 미리 배치한 소스(Tools > Art > Place MiniGame Sfx Sources)는 이미 SoundSource가 있어 이 경로를 타지 않습니다.
internal static class MiniGameSfxRouting
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Install()
    {
        MiniGameController.SfxSourceCreated = source =>
        {
            if (source == null || source.GetComponent<SoundSource>() != null) return;
            // 소스 오브젝트가 아직 비활성이라 SetCategory 뒤 활성화될 때 MiniGame 그룹으로 한 번만 등록됩니다.
            source.gameObject.AddComponent<SoundSource>().SetCategory(SoundBus.MiniGame);
        };
    }
}
