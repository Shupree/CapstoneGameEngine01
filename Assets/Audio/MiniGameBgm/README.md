# 현재 미니게임 BGM

게임에는 아래 여섯 곡을 사용한다. 배정은 MainGame의 MiniGameBgmController, 실제 클립은 GameAudio.asset의 SoundLibrary가 관리한다. 이 README와 BgmVariants.json은 설명·기록용이며 런타임에서 읽지 않는다.

| 곡 | 미니게임 |
| --- | --- |
| Playful | 01 스네이크, 05 길 건너기, 14 블록 쌓기 |
| Tension | 07 폭탄 해체, 12 안전 구역 |
| 02 | 02 플래피/물고기, 09 2048, 10 외줄타기, 11 낚시, 18 색이 다른 칸 찾기 |
| Dance Drive | 08 DANCE/구애의 춤, 13 야구 |
| Bubble Circuit | 03 좌우 분류, 15 토마토 받기, 17 파리 잡기 |
| Neon Switch | 04 공룡, 06 인베이더, 16 강풍 버티기 |

Dance Drive는 승인된 첫 시안, Bubble Circuit·Neon Switch는 멜로디·코드·구조를 다시 구성한 최종 두 시안이다. 승인 WAV를 그대로 추가했으며 이전 미리듣기 MP3는 프로젝트에 중복 추가하지 않았다. 사용되지 않던 Focus와 원곡 01은 참조가 없음을 확인한 뒤 제거했다.

## Inspector 설정

`MainGame → Manager → MiniGameManager → MiniGameBgmAudio → MiniGameBgmController`

- **BGM 기본 음량**: 현재 0.096. 플레이 중에도 바로 반영한다. AudioSource Volume은 계산된 출력값이므로 이 컴포넌트에서 조절한다.
- **엄마 이벤트 중 음량 배율**: 0.25. 기본 설정에서 이벤트 중 BGM은 0.024가 된다. 전환 시간은 0.15초다.
- **Assignments → 해당 미니게임 씬 → 사용할 BGM**: 여섯 곡 중 선택하거나 `재생 안 함`을 설정한다. 개별 음량 배율도 조절할 수 있다. 곡 변경은 다음 시작·재도전부터 반영한다.
- R 시작·재도전에서 재생, Tab은 기존 위치에서 정지·재개, Shift만 누르면 게임 진행과 함께 BGM도 계속된다. 성공·실패·게임오버·씬 교체·Retry에서는 이전 곡을 정리한다.

## 반복 중단으로 들리던 현상

기존 Minigame_Bgm02.mp3는 73.752초 중 마지막 약 35.27초가 무음이었다. AudioSource.loop는 이미 true였지만 이 무음까지 재생하므로 곡이 끝난 뒤 멈춘 것처럼 들렸다.

긴 무음을 제거한 `Minigame_Bgm02.wav`(약 38.487초)로 교체하고 기존 Unity GUID를 보존했다. 24kHz 디코딩 데이터를 PCM16 WAV로 저장했으며 음악 구간의 음량은 바꾸지 않았다. 처음과 끝의 약 4ms만 짧게 0으로 연결했다. 다른 다섯 곡에도 긴 후행 무음이 없는지 검사한다.

반복은 AudioSource의 Loop로 처리한다. PlayMode 검사는 여섯 곡을 실제 오디오 시계로 각각 두 번 이상 반복하며, 테스트 시간 단축에만 3배속과 음소거를 사용한다. 준비·결과·게임오버의 정지는 의도된 동작이며 이때 자동으로 BGM을 다시 켜지 않는다.

## 재설정 도구

`Tools → Audio → Configure MiniGame BGM`은 누락된 연결과 새 씬 기본 배정만 보충하고 기존 사용자 배정을 덮어쓰지 않는다. 곡 파일 교체는 `Assets/Resources/Audio/GameAudio.asset → Sounds`의 해당 BGM Clip에서 가능하다. 승인된 곡들의 이전 버전과 제거 전 원곡은 Git 이전 버전에 남아 있다.
