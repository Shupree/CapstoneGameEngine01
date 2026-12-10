using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.InputSystem;

[assembly: InternalsVisibleTo("GE.MiniGames.Tests")]

namespace GE.MiniGames
{
    [Flags]
    internal enum GameButtons { None = 0, W = 1, A = 2, S = 4, D = 8, Space = 16, Tab = 32 }

    /// <summary>해당 게임의 상태·입력·결과만 관리합니다. 전역 시간 변경과 다음 씬 로드는 메인에 맡깁니다.</summary>
    public abstract class MiniGameController : MonoBehaviour, IMiniGame
    {
        [SerializeField] private bool keyboardInputEnabled = true;
        [Tooltip("8bit 효과음을 낼 씬의 AudioSource(MiniGame 그룹). Tools > Art > Place MiniGame Sfx Sources가 연결합니다. 비어 있으면 아래 자동 생성 설정을 따릅니다.")]
        [SerializeField] private AudioSource sfxSource;
        [Tooltip("Sfx Source가 비어 있으면 처음 소리를 낼 때 자식 MiniGameSfx 소스를 실행 중에 만듭니다. 끄면 소스가 없는 동안 효과음을 내지 않습니다.")]
        [SerializeField] private bool autoCreateSfxSource = true;
        private GameButtons previousButtons;
        private GameButtons blockedButtons;
        private bool resultSent;
        private bool initialized;
        private bool skipNextTick;

        public MiniGameState State { get; private set; } = MiniGameState.Ready;
        public int RunId { get; private set; }
        public string ResultReason { get; private set; } = string.Empty;
        public abstract string GameId { get; }
        public abstract int Progress { get; }
        public abstract int Target { get; }
        // 진행 바에는 목표 비율을 전달합니다. 연속량을 쓰는 게임은 모델의 소수점 정밀도를 유지합니다.
        public virtual float ProgressRatio => Target > 0 ? Mathf.Clamp01((float)Progress / Target) : 0;
        public virtual string StartInstructions => string.Empty;
        public bool KeyboardInputEnabled { get => keyboardInputEnabled; set { keyboardInputEnabled = value; FlushInput(); } }
        // Additive로 연결된 동안에는 MainGame 매니저가 Tab을 처리해 한 입력으로 두 번 전환되는 것을 막습니다.
        public bool ExternalPauseControl { get; set; }
        public event Action<MiniGameResult> Completed;
        public event Action<MiniGameState> StateChanged;
        public event Action Changed;

        /// <summary>
        /// 실행 중 자동으로 만든 효과음 소스를 메인 쪽에 알립니다. 메인 어셈블리(MiniGameSfxRouting)가 여기에
        /// SoundSource(MiniGame 그룹)를 붙여 Tab 정지·그룹 음량을 연결합니다. 미니게임은 메인 타입을 참조하지 않습니다.
        /// </summary>
        public static Action<AudioSource> SfxSourceCreated;

        /// <summary>
        /// 게임별 효과음을 직접 연결하지 않은 미니게임에 공통 기본 소리를 냅니다(새 조작 입력 삑, 진행도 증가 득점음, 실패음).
        /// 자기 PlaySfx 호출을 갖춘 게임은 false로 재정의해 소리가 겹치지 않게 합니다.
        /// </summary>
        protected virtual bool UseDefaultSfx => true;

        protected virtual void Awake() { EnsureInitialized(); }

        private void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;
            ResetGame();
        }

        protected virtual void Update()
        {
            ProcessFrame(Time.deltaTime, keyboardInputEnabled ? ReadButtons() : GameButtons.None);
        }

        // 시작 화면은 공통 R 입력을 사용합니다. 플레이 중 Space는 각 미니게임의 조작 입력입니다.
        internal static bool IsStartKeyHeld => Keyboard.current?.rKey.isPressed == true;

        internal static GameButtons ReadButtons()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return GameButtons.None;
            GameButtons held = GameButtons.None;
            if (keyboard.wKey.isPressed) held |= GameButtons.W;
            if (keyboard.aKey.isPressed) held |= GameButtons.A;
            if (keyboard.sKey.isPressed) held |= GameButtons.S;
            if (keyboard.dKey.isPressed) held |= GameButtons.D;
            if (keyboard.spaceKey.isPressed) held |= GameButtons.Space;
            if (keyboard.tabKey.isPressed) held |= GameButtons.Tab;
            return held;
        }

        // 단독 씬에서는 기존 Tab 조작을 사용하고, MainGame에 연결되면 매니저에 정지 입력을 맡깁니다.
        internal void ProcessFrame(float deltaTime, GameButtons held)
        {
            blockedButtons &= held;
            GameButtons pressed = held & ~previousButtons & ~blockedButtons;
            previousButtons = held;
            if (!ExternalPauseControl && (pressed & GameButtons.Tab) != 0)
            {
                if (State == MiniGameState.Playing) { PauseGame(); return; }
                if (State == MiniGameState.Paused) { ResumeGame(); return; }
            }
            if (State != MiniGameState.Playing) return;
            if (skipNextTick) { skipNextTick = false; return; }
            bool defaultSfx = UseDefaultSfx;
            int progressBefore = defaultSfx ? Progress : 0;
            OnGameInput(pressed);
            // 기본 소리: 결과가 나지 않은 새 조작 입력(Tab 제외)에 짧은 삑을 냅니다.
            if (defaultSfx && State == MiniGameState.Playing && (pressed & ~GameButtons.Tab) != 0) PlaySfx(RetroSound.Blip, 0.4f);
            if (State == MiniGameState.Playing)
                OnGameTick(Mathf.Clamp(deltaTime, 0f, 0.1f));
            // 기본 소리: 진행도가 오른 프레임에 득점음을 냅니다. 마지막 성공은 메인의 공통 클리어음이 맡습니다.
            if (defaultSfx && State == MiniGameState.Playing && Progress > progressBefore) PlaySfx(RetroSound.Score, 0.7f);
        }

        /// <summary>최초 시작과 결과 화면의 재시도에 공통 사용합니다. 실행 번호는 이전 결과 구분을 위해 증가합니다.</summary>
        public void StartGame()
        {
            EnsureInitialized();
            if (State == MiniGameState.Playing || State == MiniGameState.Paused) return;
            OnResetGame();
            RunId++;
            resultSent = false;
            ResultReason = string.Empty;
            FlushInput();
            SetState(MiniGameState.Playing);
        }

        // Tab 정지는 이 컨트롤러의 진행만 멈춥니다. 보드와 남은 이동 시간은 유지합니다.
        public void PauseGame()
        {
            if (State != MiniGameState.Playing) return;
            FlushInput();
            SetState(MiniGameState.Paused);
        }

        public void ResumeGame()
        {
            if (State != MiniGameState.Paused) return;
            FlushInput();
            SetState(MiniGameState.Playing);
        }

        /// <summary>외부에서 시작 대기로 돌릴 때 사용합니다. 즉시 플레이하려면 StartGame을 호출합니다.</summary>
        public void ResetGame()
        {
            initialized = true;
            StopAllCoroutines();
            CancelInvoke();
            OnResetGame();
            resultSent = false;
            ResultReason = string.Empty;
            FlushInput();
            SetState(MiniGameState.Ready);
        }

        /// <summary>전환/종료 전 로컬 자원을 정리합니다. 씬 언로드와 메인 진행 처리는 호출자가 담당합니다.</summary>
        public void StopGame()
        {
            StopAllCoroutines();
            CancelInvoke();
            OnStopGame();
            FlushInput();
            SetState(MiniGameState.Stopped);
        }

        // 성공·실패를 즉시 멈추고 실행당 한 번 알립니다. 메인은 성공을 클리어 집계, 실패를 목숨 차감에 연결합니다.
        protected void Finish(MiniGameOutcome outcome, string reason)
        {
            if (State != MiniGameState.Playing || resultSent) return;
            resultSent = true;
            // 기본 소리: 게임별 실패음이 없는 미니게임은 실패 순간 공통 오답음을 냅니다.
            if (UseDefaultSfx && outcome == MiniGameOutcome.Failure) PlaySfx(RetroSound.Wrong);
            ResultReason = reason;
            // 구독자가 초기화/씬 전환을 해도 이번 실행의 결과가 유지되도록 통지 전에 값을 확정합니다.
            var result = new MiniGameResult(GameId, RunId, outcome, Progress, Target, reason);
            var completed = Completed;
            FlushInput();
            SetState(outcome == MiniGameOutcome.Success ? MiniGameState.Succeeded : MiniGameState.Failed);
            completed?.Invoke(result);
        }

        private void SetState(MiniGameState state)
        {
            // 단독 실행의 Tab 정지에도 남은 효과음이 함께 멈추게 합니다. MainGame에서는 SoundManager도 MiniGame 그룹을 멈춥니다.
            // 시작 대기·정리 상태로 돌아가면 이전 실행의 소리를 끊습니다. 성공·실패 상태는 방금 낸 결과음을 유지합니다.
            if (sfxSource != null)
            {
                if (state == MiniGameState.Paused) sfxSource.Pause();
                else if (State == MiniGameState.Paused && state == MiniGameState.Playing) sfxSource.UnPause();
                else if (state == MiniGameState.Ready || state == MiniGameState.Stopped) sfxSource.Stop();
            }
            State = state;
            StateChanged?.Invoke(state);
            NotifyChanged();
        }

        protected void NotifyChanged() { Changed?.Invoke(); }

        /// <summary>
        /// 게임 안 동작(먹기·점프·충돌 등)의 8bit 효과음을 한 번 냅니다. 소리는 RetroSfx가 합성하며 겹쳐 재생됩니다.
        /// 씬의 sfxSource에는 메인 쪽 도구가 MiniGame 그룹 분류를 붙여 두므로 MainGame의 Tab 정지·그룹 음량을 그대로 따릅니다.
        /// 공통 시작·클리어·실패 알림음은 여기서 내지 않습니다(메인 매니저 책임). 소스가 없으면 아무 일도 하지 않습니다.
        /// </summary>
        /// <param name="semitones">같은 소리를 반음 단위로 높이거나 낮춥니다(진행에 따라 올라가는 음 등). 0이면 기본 음높이입니다.</param>
        protected void PlaySfx(RetroSound sound, float volumeScale = 1f, int semitones = 0)
        {
            // 소스 유무와 관계없이 마지막 요청을 기록합니다. 테스트 어셈블리가 어떤 소리를 골랐는지 확인할 때만 사용합니다.
            LastSfx = sound;
            var source = EnsureSfxSource();
            if (source == null || !source.isActiveAndEnabled) return;
            source.PlayOneShot(RetroSfx.Get(sound, semitones), volumeScale);
        }

        internal RetroSound? LastSfx { get; private set; }

        // 씬에 소스를 배치하지 않은 미니게임도 소리를 낼 수 있게 처음 필요할 때 한 번 만듭니다(편집 모드 테스트에서는 만들지 않음).
        // 비활성 상태로 만들어 메인 쪽 연결(SfxSourceCreated)이 그룹을 정한 뒤 켜므로 잘못된 그룹으로 먼저 등록되지 않습니다.
        private AudioSource EnsureSfxSource()
        {
            if (sfxSource != null || !autoCreateSfxSource || !Application.isPlaying) return sfxSource;
            var child = new GameObject("MiniGameSfx");
            child.SetActive(false);
            child.transform.SetParent(transform, false);
            sfxSource = child.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;
            sfxSource.dopplerLevel = 0f;
            sfxSource.volume = 0.26f; // 씬 MiniGameSfx와 같은 기본 음량을 사용하며, BGM·클리어음은 별도 소스가 담당합니다.
            SfxSourceCreated?.Invoke(sfxSource);
            child.SetActive(true);
            return sfxSource;
        }

        private void FlushInput(bool readCurrentInput = true)
        {
            // 전환 중 누른 키는 놓을 때까지 차단하고 첫 틱을 건너뛰어, 재개 직후 입력/시간이 몰리지 않게 합니다.
            blockedButtons |= previousButtons | (readCurrentInput ? ReadButtons() : GameButtons.None);
            OnClearInput();
            skipNextTick = true;
        }

        protected virtual void OnEnable() { FlushInput(); }
        // 씬 언로드/비활성화 중에는 Input System 장치 버퍼가 이미 정리될 수 있어 현재 키를 다시 읽지 않습니다.
        // 재활성화 시 OnEnable이 그때 누른 키까지 차단합니다. Shift 숨김은 이제 이 콜백을 발생시키지 않습니다.
        protected virtual void OnDisable()
        {
            FlushInput(false);
            StopAllCoroutines();
            CancelInvoke();
        }
        protected virtual void OnDestroy()
        {
            OnStopGame();
            Completed = null;
            StateChanged = null;
            Changed = null;
        }
        protected virtual void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) PauseGame();
        }

        internal abstract void OnGameInput(GameButtons pressed);
        protected abstract void OnGameTick(float deltaTime);
        protected abstract void OnResetGame();
        protected abstract void OnStopGame();
        protected abstract void OnClearInput();
    }
}
