using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GE.MiniGames.PlayModeTests
{
    // 실제 MainGame을 로드해 믹서 이관 후의 재생 시계·Tab 범위·Retry 수명을 검증합니다.
    // 메인 스크립트의 어셈블리 경계를 바꾸지 않도록 기존 통합 테스트처럼 리플렉션으로 연결합니다.
    public sealed class GameAudioIntegrationTests
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private MonoBehaviour audio, manager, director;
        private readonly List<Object> temporary = new List<Object>();
        private readonly Dictionary<string, float?> preferences = new Dictionary<string, float?>();
        private float timeScale, master;
        private bool background;
#if UNITY_EDITOR
        private bool editorMuted;
#endif
        private static Type TypeOf(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static object Bus(string name) => Enum.Parse(TypeOf("SoundBus"), name);
        private static object Id(string name) => Enum.Parse(TypeOf("SoundId"), name);
        private static MonoBehaviour Find(string name) => Object.FindFirstObjectByType(TypeOf(name)) as MonoBehaviour;
        private static object Call(object target, string method, params object[] args) => target.GetType().GetMethod(method).Invoke(target, args);
        private static T Property<T>(object target, string name) => (T)target.GetType().GetProperty(name).GetValue(target);
        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Fields).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, Fields).SetValue(target, value);
        private static void PrivateCall(object target, string name, params object[] args) => target.GetType().GetMethod(name, Fields).Invoke(target, args);

        [UnitySetUp]
        public IEnumerator LoadHost()
        {
            timeScale = Time.timeScale; master = AudioListener.volume; background = Application.runInBackground;
            Application.runInBackground = true; Time.timeScale = 1f;
#if UNITY_EDITOR
            // Editor 전체 음소거는 믹서가 정상이어도 최종 PCM을 0으로 만듭니다. 측정 중만 해제하고 원래 값을 복원합니다.
            editorMuted = UnityEditor.EditorUtility.audioMasterMute;
            UnityEditor.EditorUtility.audioMasterMute = false;
#endif
            // 테스트 중 변경한 저장 설정은 종료 시 복원해 개발자의 기존 음량을 보존합니다.
            foreach (string key in new[] { "Settings.MasterVolume", "Settings.Audio.MainEvent", "Settings.Audio.Heartbeat", "Settings.Audio.MiniGame", "Settings.Audio.UI", "Settings.Audio.GameOver" })
                preferences[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetFloat(key) : (float?)null;
            yield return SceneManager.LoadSceneAsync("MainGame", LoadSceneMode.Single);
            yield return null;
            audio = Find("SoundManager"); manager = Find("MiniGameManager"); director = Find("MainGameEventDirector");
            Assert.That(audio, Is.Not.Null);
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            Call(director, "StopEvents");
            // 실제 키보드·포커스 변화는 별도 입력 테스트가 담당하며, 여기서는 오디오 상태만 고정합니다.
            manager.enabled = false;
            foreach (string name in Enum.GetNames(TypeOf("SoundBus"))) Call(audio, "SetCategoryVolume", Bus(name), 1f, false);
            Call(audio, "SetMasterVolume", 1f, false);
            Call(audio, "SetMiniGamePaused", false);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (director != null) Call(director, "StopEvents");
            foreach (var item in temporary) if (item != null) Object.Destroy(item);
            temporary.Clear();
            if (manager != null)
            {
                Call(manager, "CloseMiniGameImmediately");
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
                Object.Destroy(manager.gameObject);
            }
            var menu = Find("MenuManager"); if (menu != null) Object.Destroy(menu.gameObject);
            SceneManager.SetActiveScene(SceneManager.CreateScene("Audio integration cleanup"));
            var main = SceneManager.GetSceneByName("MainGame");
            if (main.IsValid() && main.isLoaded) yield return SceneManager.UnloadSceneAsync(main);
            // 믹서와 사용자 저장 설정을 모두 되돌려 다음 테스트·에디터 실행에 영향이 없게 합니다.
            if (audio != null)
            {
                Call(audio, "SetMiniGamePaused", false);
                foreach (string name in Enum.GetNames(TypeOf("SoundBus"))) Call(audio, "SetCategoryVolume", Bus(name), 1f, false);
                Call(audio, "SetMasterVolume", master, false);
            }
            foreach (var item in preferences)
                if (item.Value.HasValue) PlayerPrefs.SetFloat(item.Key, item.Value.Value); else PlayerPrefs.DeleteKey(item.Key);
            preferences.Clear(); PlayerPrefs.Save();
            Time.timeScale = timeScale; Application.runInBackground = background;
#if UNITY_EDITOR
            UnityEditor.EditorUtility.audioMasterMute = editorMuted;
#endif
            yield return null;
        }

        [UnityTest]
        public IEnumerator AuthoredSourcesAndCatalog_PreserveDefaultClipsAndLocalOverrides()
        {
            var sources = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            // 방문 개폐음·클리어·BGM 전용 소스를 분리하고 미니게임 두 소스만 Tab 정지를 따릅니다.
            Assert.That(sources.Length, Is.EqualTo(16));
            Assert.That(sources.Count(s => s.outputAudioMixerGroup?.name == "MainEvent"), Is.EqualTo(10));
            Assert.That(sources.Count(s => s.outputAudioMixerGroup?.name == "Heartbeat"), Is.EqualTo(1));
            Assert.That(sources.Count(s => s.outputAudioMixerGroup?.name == "GameOver"), Is.EqualTo(3));
            Assert.That(sources.Count(s => s.outputAudioMixerGroup?.name == "MiniGame"), Is.EqualTo(2));
            Assert.That(sources.All(s => s.GetComponent(TypeOf("SoundSource")) != null), Is.True);
            Assert.That(Property<int>(audio, "RegisteredSourceCount"), Is.EqualTo(16));
            var original = (ScriptableObject)Property<object>(audio, "Library");
            var library = Object.Instantiate(original); temporary.Add(library);
            Assert.That(((IList)library.GetType().GetField("sounds").GetValue(library)).Count, Is.EqualTo(19));
            var resolve = library.GetType().GetMethod("ResolveClip");
            var defaultClip = (AudioClip)resolve.Invoke(library, new[] { Id("Footsteps"), null });
            Assert.That(defaultClip.name, Is.EqualTo("Step_Walk"));
            var replacement = AudioClip.Create("Catalog replacement test", 4410, 1, 44100, false); temporary.Add(replacement);
            var custom = AudioClip.Create("Local override test", 4410, 1, 44100, false); temporary.Add(custom);
            var entry = ((IEnumerable)library.GetType().GetField("sounds").GetValue(library)).Cast<object>().First(e => e.GetType().GetField("id").GetValue(e).Equals(Id("Footsteps")));
            entry.GetType().GetField("clip").SetValue(entry, replacement);
            Assert.That(resolve.Invoke(library, new object[] { Id("Footsteps"), defaultClip }), Is.SameAs(replacement));
            Assert.That(resolve.Invoke(library, new object[] { Id("Footsteps"), custom }), Is.SameAs(custom));
            Assert.That(resolve.Invoke(library, new object[] { Id("JumpscareScream"), null }), Is.Null, "기존 합성 비명 경로를 보존합니다.");
            yield return null;
        }

        // 실제 18개 씬에서 준비 상태의 침묵과 Inspector 배정에 따른 곡 선택·출력을 확인합니다.
        [UnityTest]
        public IEnumerator Bgm_All18AssignmentsStartOnlyWhenPlaying()
        {
            var bgm = Find("MiniGameBgmController"); var source = Property<AudioSource>(bgm, "Source");
            var entries = Field<IList>(bgm, "assignments");
            Assert.That(entries.Count, Is.EqualTo(18));
            Assert.That(Field<float>(bgm, "volume"), Is.EqualTo(0.08f));
            OutputRms();
            foreach (string scene in Field<List<string>>(manager, "miniGameSceneNames").ToArray())
            {
                MainGameTestScenes.Load(manager, scene);
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
                Assert.That(source.isPlaying, Is.False, scene + ": R 시작 대기에는 BGM을 재생하지 않습니다.");
                var game = Field<MiniGameController>(manager, "currentMiniGameController");
                // 짧은 타이밍 게임의 모델 진행과 무관하게 실제 공통 상태 전환·오디오만 검사합니다.
                game.KeyboardInputEnabled = false; game.enabled = false; game.StartGame();
                var entry = entries.Cast<object>().Single(e => (string)e.GetType().GetField("sceneName").GetValue(e) == scene);
                string track = entry.GetType().GetField("track").GetValue(entry).ToString();
                string expected = track == "Bgm02" ? "Minigame_Bgm02" : "Minigame_Bgm_" + track;
                Assert.That(new[] { "Playful", "Tension", "Bgm02" }, Does.Contain(track));
                Assert.That(source.clip.name, Is.EqualTo(expected));
                Assert.That(source.loop, Is.True);
                Assert.That(source.outputAudioMixerGroup.name, Is.EqualTo("MiniGame"));
                // Source별 분석 버퍼는 최초 요청 이후 갱신됩니다. 한 프레임이나 음표 사이의 무음만 보고 누락으로 판정하지 않습니다.
                var samples = new float[1024]; source.GetOutputData(samples, 0);
                float peak = 0f; float until = Time.realtimeSinceStartup + 0.6f;
                while (Time.realtimeSinceStartup < until)
                {
                    yield return null;
                    source.GetOutputData(samples, 0);
                    peak = Mathf.Max(peak, Mathf.Sqrt(samples.Sum(x => x * x) / samples.Length));
                }
                Assert.That(source.isPlaying, Is.True);
                Assert.That(source.timeSamples, Is.GreaterThan(0));
                Assert.That(peak, Is.GreaterThan(0.000001f), scene + ": 실제 BGM 소스 출력");
                game.StopGame();
                Assert.That(source.isPlaying, Is.False);
            }
        }

        [UnityTest]
        public IEnumerator Bgm_ShiftKeepsPlaying_TabResumesPosition_AndResultsStopIt()
        {
            MainGameTestScenes.Load(manager, "MiniGame01");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            var game = Field<MiniGameController>(manager, "currentMiniGameController");
            var source = Property<AudioSource>(Find("MiniGameBgmController"), "Source");
            game.enabled = false; game.StartGame();
            yield return new WaitForSecondsRealtime(0.15f);
            int beforeHide = source.timeSamples;
            PrivateCall(manager, "SetMiniGameHidden", true);
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(source.timeSamples, Is.GreaterThan(beforeHide), "Shift는 화면만 숨기고 진행 중인 BGM은 유지합니다.");
            game.PauseGame(); int paused = source.timeSamples;
            // 기존 효과음 소스는 미니게임 그룹 정지와 독립적으로 계속 재생되어야 합니다.
            var effect = Find("MotherDoorVisitEvent").GetComponent<AudioSource>();
            effect.clip = (AudioClip)Call(Property<object>(audio, "Library"), "ResolveClip", Id("Footsteps"), null);
            effect.Play();
            yield return new WaitForSecondsRealtime(0.12f);
            Assert.That(source.isPlaying, Is.False); Assert.That(source.timeSamples, Is.EqualTo(paused));
            Assert.That(effect.isPlaying, Is.True); effect.Stop();
            PrivateCall(manager, "SetMiniGameHidden", false);
            Assert.That(source.isPlaying, Is.False);
            game.ResumeGame();
            Assert.That(source.isPlaying, Is.True);
            Assert.That(source.timeSamples, Is.GreaterThanOrEqualTo(paused), "Tab 재개 시 곡을 처음부터 다시 틀지 않습니다.");
            typeof(MiniGameController).GetMethod("Finish", Fields).Invoke(game, new object[] { MiniGameOutcome.Failure, "BGM TEST" });
            Assert.That(source.isPlaying, Is.False); Assert.That(source.clip, Is.Null);
            Assert.That(Property<int>(manager, "CurrentLives"), Is.EqualTo(2));
            game.StartGame();
            Assert.That(source.isPlaying, Is.True);
            FinishForAudioTest(game);
            Assert.That(source.isPlaying, Is.False);
            Assert.That(Field<AudioSource>(manager, "miniGameClearSource").isPlaying, Is.True);
            yield return WaitFor(() => Property<int>(manager, "CurrentClearedCount") == 1 && !Property<bool>(manager, "IsTransitioning"));
        }

        [UnityTest]
        public IEnumerator Bgm_InspectorVolumeAndEventDuckingNeverChangeWarningVolume()
        {
            MainGameTestScenes.Load(manager, "MiniGame01");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            var game = Field<MiniGameController>(manager, "currentMiniGameController");
            var bgm = Find("MiniGameBgmController"); var source = Property<AudioSource>(bgm, "Source");
            game.enabled = false; game.StartGame(); Set(bgm, "volume", 0.1f);
            var assignment = Field<object>(bgm, "activeAssignment");
            assignment.GetType().GetField("volumeMultiplier").SetValue(assignment, 0.5f);
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(source.volume, Is.EqualTo(0.05f).Within(0.001f));
            var visit = Find("MotherFootstepsOnlyEvent"); var effect = visit.GetComponent<AudioSource>(); float effectVolume = effect.volume;
            Assert.That(Call(director, "TryRunEventForDevelopment", visit), Is.True);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(source.volume, Is.EqualTo(0.0125f).Within(0.001f));
            Assert.That(effect.isPlaying, Is.True);
            Assert.That(effect.volume, Is.EqualTo(effectVolume), "BGM을 낮추며 경고음 크기는 바꾸지 않습니다.");
            Call(director, "StopEvents");
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(source.volume, Is.EqualTo(0.05f).Within(0.001f));
            Set(bgm, "volume", 0f); yield return null;
            Assert.That(source.volume, Is.Zero); Assert.That(source.isPlaying, Is.True);
        }

        [UnityTest]
        public IEnumerator Bgm_DeveloperReplacement_GameOver_AndRetryLeaveNoOldSource()
        {
            MainGameTestScenes.Load(manager, "MiniGame01");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            var game = Field<MiniGameController>(manager, "currentMiniGameController");
            var source = Property<AudioSource>(Find("MiniGameBgmController"), "Source");
            game.enabled = false; game.StartGame();
            manager.enabled = true;
            Assert.That(Call(manager, "TryLoadMiniGameForDevelopment", "MiniGame02"), Is.True);
            manager.enabled = false;
            Assert.That(source.isPlaying, Is.False);
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            game = Field<MiniGameController>(manager, "currentMiniGameController");
            Assert.That(game.State, Is.EqualTo(MiniGameState.Ready));
            game.enabled = false; game.StartGame(); Assert.That(source.clip.name, Is.EqualTo("Minigame_Bgm02"));
            Call(manager, "TriggerGameOver", Enum.Parse(TypeOf("EGameOverReason"), "CaughtByMother"));
            Assert.That(source.isPlaying, Is.False); Assert.That(source.clip, Is.Null);
            var old = manager; Call(manager, "RestartMainGame");
            yield return WaitFor(() => Find("MiniGameManager") != null && Find("MiniGameManager") != old);
            manager = Find("MiniGameManager");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            manager.enabled = false; director = Find("MainGameEventDirector"); Call(director, "StopEvents");
            Assert.That(Object.FindObjectsByType(TypeOf("MiniGameBgmController"), FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Property<AudioSource>(Find("MiniGameBgmController"), "Source").isPlaying, Is.False);
            Assert.That(Property<int>(audio, "RegisteredSourceCount"), Is.EqualTo(16));
        }

        // 모든 실제 미니게임 씬의 공통 성공 콜백을 사용해 PASS·진행도·전체 종료까지 함께 검증합니다.
        [UnityTest]
        public IEnumerator ClearAudio_AllMiniGamesKeepPassUntilPlaybackEnds_IncludingFinalClear()
        {
            var scenes = new List<string>(Field<List<string>>(manager, "miniGameSceneNames"));
            var source = Field<AudioSource>(manager, "miniGameClearSource");
            Assert.That(scenes.Count, Is.EqualTo(18));
            Assert.That(source.outputAudioMixerGroup.name, Is.EqualTo("MiniGame"));
            OutputRms();
            bool stereo = AudioSettings.speakerMode != AudioSpeakerMode.Mono;
            if (stereo) OutputRms(1);
            var report = new List<string> { "scene\tpeakRms\tsourcePeakRms\tplaybackSeconds\tmaster\tgroup\tpaused\tvirtual\tmutedDuringPlayback" };
            var silentScenes = new List<string>();
            var sourceSamples = new float[1024];
            for (int i = 0; i < scenes.Count; i++)
            {
                MainGameTestScenes.Load(manager, scenes[i]);
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
                var game = Field<MiniGameController>(manager, "currentMiniGameController");
                Assert.That(game.GameId, Is.EqualTo(scenes[i]));
                game.KeyboardInputEnabled = false;
                game.StartGame();
                double playbackStarted = AudioSettings.dspTime;
                FinishForAudioTest(game);
                Assert.That(source.clip.name, Is.EqualTo("Clear_8bit"));
                Assert.That(source.isPlaying, Is.True);
                Assert.That(game.KeyboardInputEnabled, Is.False);
                Assert.That(Property<int>(manager, "CurrentClearedCount"), Is.EqualTo(i));
                // 직접 중복 호출도 재생 대기를 건너뛰지 않아야 합니다.
                Call(manager, "OnMiniGameCleared");
                yield return new WaitForSecondsRealtime(0.2f);
                Assert.That(source.isPlaying, Is.True);
                float peak = 0f;
                float sourcePeak = 0f;
                bool mutedDuringPlayback = false;
                var artwork = game.GetComponent<MiniGameArtworkUI>();
                Assert.That(artwork, Is.Not.Null);
                artwork.Refresh();
                Assert.That(Field<TMPro.TMP_Text>(artwork, "reason").text, Is.EqualTo($"CLEAR {i + 1} / 18"));
                while (source.isPlaying)
                {
#if UNITY_EDITOR
                    mutedDuringPlayback |= UnityEditor.EditorUtility.audioMasterMute;
#endif
                    // 출력 분석 버퍼의 갱신 시점과 한 프레임의 무음에 의존하지 않고 재생 구간 전체를 측정합니다.
                    peak = Mathf.Max(peak, OutputRms());
                    if (stereo) peak = Mathf.Max(peak, OutputRms(1));
                    source.GetOutputData(sourceSamples, 0);
                    sourcePeak = Mathf.Max(sourcePeak, Mathf.Sqrt(sourceSamples.Sum(sample => sample * sample) / sourceSamples.Length));
                    Assert.That(Field<MiniGameController>(manager, "currentMiniGameController"), Is.SameAs(game));
                    Assert.That(game.State, Is.EqualTo(MiniGameState.Succeeded));
                    Assert.That(Property<int>(manager, "CurrentClearedCount"), Is.EqualTo(i));
                    Assert.That(Property<bool>(manager, "IsGameFinished"), Is.False);
                    yield return null;
                }
                report.Add($"{scenes[i]}\t{peak}\t{sourcePeak}\t{AudioSettings.dspTime - playbackStarted}\t{AudioListener.volume}\t{Call(audio, "GetCategoryVolume", Bus("MiniGame"))}\t{Property<bool>(audio, "IsMiniGamePaused")}\t{source.isVirtual}\t{mutedDuringPlayback}");
                System.IO.Directory.CreateDirectory("Temp/ClearAudio-20261210");
                System.IO.File.WriteAllLines("Temp/ClearAudio-20261210/clear-output.tsv", report);
                if (peak <= 0.00001f) silentScenes.Add(scenes[i]);
                yield return WaitFor(() => Property<int>(manager, "CurrentClearedCount") == i + 1 && !Property<bool>(manager, "IsTransitioning"));
            }
            Assert.That(Property<bool>(manager, "IsGameFinished"), Is.True);
            Assert.That(Property<bool>(manager, "IsMiniGameActive"), Is.False);
            Assert.That(silentScenes, Is.Empty, "실제 클리어음 출력이 없는 씬");
        }

        [UnityTest]
        public IEnumerator ClearAudio_PitchAndMuteKeepFullPlaybackDuration_AtZeroTimeScale()
        {
            MainGameTestScenes.Load(manager, "MiniGame01");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            var game = Field<MiniGameController>(manager, "currentMiniGameController");
            var source = Field<AudioSource>(manager, "miniGameClearSource");
            source.pitch = 0.5f;
            Call(audio, "SetCategoryVolume", Bus("MiniGame"), 0f, false);
            game.StartGame(); FinishForAudioTest(game);
            Time.timeScale = 0f;
            // Shift에 해당하는 숨김은 성공음이나 재생 완료 대기를 멈추지 않습니다.
            PrivateCall(manager, "SetMiniGameHidden", true);
            // 기존 고정 대기 2.4초를 넘어도 감속한 음원이 끝나기 전에는 진행을 확정하지 않습니다.
            yield return new WaitForSecondsRealtime(2.45f);
            Assert.That(source.isPlaying, Is.True);
            Assert.That(Field<MiniGameController>(manager, "currentMiniGameController"), Is.SameAs(game));
            Assert.That(Property<int>(manager, "CurrentClearedCount"), Is.Zero);
            PrivateCall(manager, "SetMiniGameHidden", false);
            yield return WaitFor(() => Property<int>(manager, "CurrentClearedCount") == 1);
            Time.timeScale = 1f;
        }

        [UnityTest]
        public IEnumerator ClearAudio_DeveloperReplacementCancelsOldSoundAndPendingClear()
        {
            MainGameTestScenes.Load(manager, "MiniGame01");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            var game = Field<MiniGameController>(manager, "currentMiniGameController");
            var source = Field<AudioSource>(manager, "miniGameClearSource");
            game.StartGame(); FinishForAudioTest(game);
            manager.enabled = true;
            Assert.That(Call(manager, "TryLoadMiniGameForDevelopment", "MiniGame02"), Is.True);
            manager.enabled = false;
            Assert.That(source.isPlaying, Is.False);
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(Field<MiniGameController>(manager, "currentMiniGameController").GameId, Is.EqualTo("MiniGame02"));
            Assert.That(Property<int>(manager, "CurrentClearedCount"), Is.Zero);
            Assert.That(Property<int>(manager, "CurrentLives"), Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator ClearAudio_GameOverCancelsSoundAndNeverAdvances()
        {
            MainGameTestScenes.Load(manager, "MiniGame01");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            var game = Field<MiniGameController>(manager, "currentMiniGameController");
            var source = Field<AudioSource>(manager, "miniGameClearSource");
            game.StartGame(); FinishForAudioTest(game);
            Assert.That(source.isPlaying, Is.True);
            Call(manager, "TriggerGameOver", Enum.Parse(TypeOf("EGameOverReason"), "CaughtByMother"));
            Assert.That(source.isPlaying, Is.False);
            yield return new WaitForSecondsRealtime(1.5f);
            Assert.That(Property<int>(manager, "CurrentClearedCount"), Is.Zero);
            Assert.That(Property<bool>(manager, "IsGameOver"), Is.True);
        }

        // 개별 게임의 목표 구현을 우회하되 실제 공통 성공 통지·UI 상태·매니저 연결은 그대로 사용합니다.
        private static void FinishForAudioTest(MiniGameController game) =>
            typeof(MiniGameController).GetMethod("Finish", Fields).Invoke(game, new object[] { MiniGameOutcome.Success, "AUDIO TEST" });

        [UnityTest]
        public IEnumerator MixerVolume_ChangesGainWithoutChangingSourceVolumeOrMasterContract()
        {
            var source = Find("MotherDoorVisitEvent").GetComponent<AudioSource>(); float volume = source.volume;
            var library = Property<object>(audio, "Library");
            var mixer = (AudioMixer)library.GetType().GetField("mixer").GetValue(library);
            var binding = Call(library, "FindGroup", Bus("MainEvent"));
            string parameter = (string)binding.GetType().GetField("volumeParameter").GetValue(binding);
            Call(audio, "SetCategoryVolume", Bus("MainEvent"), 0.5f, true);
            Assert.That(mixer.GetFloat(parameter, out float db), Is.True);
            Assert.That(db, Is.EqualTo(-6.0206f).Within(0.001f));
            Assert.That(source.volume, Is.EqualTo(volume));
            Assert.That(PlayerPrefs.GetFloat("Settings.Audio.MainEvent"), Is.EqualTo(0.5f));
            Call(audio, "SetMasterVolume", 0.37f, true);
            Assert.That(AudioListener.volume, Is.EqualTo(0.37f));
            Assert.That(PlayerPrefs.GetFloat("Settings.MasterVolume"), Is.EqualTo(0.37f));
            Call(audio, "SetMasterVolume", 0f, false);
            Assert.That(AudioListener.volume, Is.Zero, "기존 전체 음량 0은 완전한 무음입니다.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator MixerOutput_DefaultGainMatchesBypass_AndEachBusControlsItsActualSignal()
        {
            // isPlaying만으로 무음을 놓치지 않도록 실제 Listener PCM을 측정합니다. 낮은 음량의 일정한 시험 신호만 사용합니다.
            var clip = AudioClip.Create("Mixer signal audit", 48000, 1, 48000, false);
            var samples = new float[48000];
            for (int i = 0; i < samples.Length; i++) samples[i] = 0.1f * Mathf.Sin(2f * Mathf.PI * 1000f * i / 48000f);
            clip.SetData(samples, 0); temporary.Add(clip);
            var go = new GameObject("Mixer output audit"); temporary.Add(go);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false; source.loop = true; source.spatialBlend = 0f; source.volume = 0.1f; source.clip = clip;
            var library = Property<object>(audio, "Library");
            var report = new List<string> { "bus\tbypassRms\tfullRms\thalfRms\tmutedRms\trestoredRms" };
            // 최종 출력의 분석 버퍼를 먼저 요청해 최초 요청 직후의 빈 버퍼를 측정값으로 사용하지 않습니다.
            OutputRms();
            System.IO.Directory.CreateDirectory("Temp/AudioAudit-20261210");
            foreach (string name in Enum.GetNames(TypeOf("SoundBus")))
            {
                var binding = Call(library, "FindGroup", Bus(name));
                var group = (AudioMixerGroup)binding.GetType().GetField("group").GetValue(binding);
                source.outputAudioMixerGroup = null; source.Play();
                yield return new WaitForSecondsRealtime(0.25f);
                float bypass = OutputRms();
                source.outputAudioMixerGroup = group;
                yield return new WaitForSecondsRealtime(0.25f);
                float full = OutputRms();
                // 그룹 이름과 노출 파라미터가 잘못 짝지어져도 실제 신호의 절반 감쇠 검사에서 발견됩니다.
                Call(audio, "SetCategoryVolume", Bus(name), 0.5f, false);
                yield return new WaitForSecondsRealtime(0.25f);
                float half = OutputRms();
                Call(audio, "SetCategoryVolume", Bus(name), 0f, false);
                yield return new WaitForSecondsRealtime(0.25f);
                float muted = OutputRms();
                Call(audio, "SetCategoryVolume", Bus(name), 1f, false);
                yield return new WaitForSecondsRealtime(0.25f);
                float restored = OutputRms();
                report.Add(string.Join("\t", name, bypass, full, half, muted, restored));
                System.IO.File.WriteAllLines("Temp/AudioAudit-20261210/mixer-output.tsv", report);
                Assert.That(bypass, Is.GreaterThan(0.00001f), name + ": 실제 출력 신호가 필요합니다.");
                Assert.That(full / bypass, Is.EqualTo(1f).Within(0.05f), name + ": 기본 믹서는 원래 출력 크기를 유지해야 합니다.");
                Assert.That(half / full, Is.EqualTo(0.5f).Within(0.03f), name + ": 해당 그룹의 신호만 절반 크기로 줄어야 합니다.");
                Assert.That(muted / full, Is.LessThan(0.002f), name + ": 그룹 무음이 실제 출력에 적용되어야 합니다.");
                Assert.That(restored / full, Is.EqualTo(1f).Within(0.05f), name + ": 무음 해제 후 정상 출력이 돌아와야 합니다.");
                source.Stop();
            }
            // 측정값은 임시 폴더에만 기록하고 씬·음원 에셋·사용자 저장 음량을 바꾸지 않습니다.
            System.IO.Directory.CreateDirectory("Temp/AudioAudit-20261210");
            System.IO.File.WriteAllLines("Temp/AudioAudit-20261210/mixer-output.tsv", report);
        }

        [UnityTest]
        public IEnumerator EveryAuthoredEvent_EmitsItsWarningThroughTheRealListener()
        {
            // 공유 클립이 연결돼 있어도 잘못된 소스·3D 배치·그룹 무음으로 빠질 수 있어 실제 10종 경고를 각각 측정합니다.
            string[] eventTypes = { "MotherDoorVisitEvent", "MotherDoorRushEvent", "MotherWindowPeekEvent", "MotherClosetVisitEvent",
                "MotherComputerVisitEvent", "MotherCeilingVisitEvent", "MotherFootstepsOnlyEvent", "MotherClosetScareEvent",
                "MotherComputerScareEvent", "MotherWindowScareEvent" };
            bool stereo = AudioSettings.speakerMode != AudioSpeakerMode.Mono;
            OutputRms(); if (stereo) OutputRms(1);
            var report = new List<string> { "event\tsource\tpeakRms" };
            System.IO.Directory.CreateDirectory("Temp/AudioAudit-20261210");
            foreach (string eventType in eventTypes)
            {
                var behaviour = Find(eventType);
                var source = (AudioSource)behaviour.GetType().GetFields(Fields).Single(f => f.FieldType == typeof(AudioSource)).GetValue(behaviour);
                // 이전 경고의 출력 버퍼가 다음 경고를 정상으로 오인하게 하지 않도록 완전히 비운 뒤 시작합니다.
                yield return new WaitForSecondsRealtime(0.2f);
                Assert.That(Call(behaviour, "TryBegin"), Is.True, eventType + ": 저장된 이벤트 연결이 유효해야 합니다.");
                float peak = 0f;
                try
                {
                    float until = Time.realtimeSinceStartup + 0.75f;
                    while (Time.realtimeSinceStartup < until)
                    {
                        peak = Mathf.Max(peak, OutputRms());
                        if (stereo) peak = Mathf.Max(peak, OutputRms(1));
                        yield return null;
                    }
                }
                finally { Call(behaviour, "Cancel"); }
                report.Add(string.Join("\t", eventType, source.name, peak));
                System.IO.File.WriteAllLines("Temp/AudioAudit-20261210/event-warning-output.tsv", report);
                Assert.That(peak, Is.GreaterThan(0.00001f), eventType + ": 실제 경고음 출력이 누락되어서는 안 됩니다.");
                Assert.That(source.isPlaying, Is.False, eventType + ": 취소한 경고음이 남아서는 안 됩니다.");
            }
        }

        private static float OutputRms(int channel = 0)
        {
            // 스피커를 듣는 대신 Unity의 최종 출력 버퍼를 수치로 비교합니다.
            var data = new float[4096];
            AudioListener.GetOutputData(data, channel);
            double energy = 0d;
            foreach (float value in data) energy += value * value;
            return (float)Math.Sqrt(energy / data.Length);
        }

        [UnityTest]
        public IEnumerator MiniGamePause_LeavesWorldHeartbeatAndGameOverPlaying_AndResumesOnlyOwnedPause()
        {
            var clip = AudioClip.Create("Audio pause clock test", 44100, 1, 44100, false); temporary.Add(clip);
            var sources = new Dictionary<string, AudioSource>();
            foreach (string bus in Enum.GetNames(TypeOf("SoundBus")))
            {
                var go = new GameObject("Audio test " + bus); temporary.Add(go);
                var source = go.AddComponent<AudioSource>(); source.playOnAwake = false; source.loop = true; source.clip = clip;
                var owner = go.AddComponent(TypeOf("SoundSource")); Call(owner, "SetCategory", Bus(bus)); source.Play(); sources.Add(bus, source);
            }
            yield return new WaitForSecondsRealtime(0.1f);
            Call(audio, "SetMiniGamePaused", true);
            Assert.That(sources["MiniGame"].isPlaying, Is.False);
            foreach (var pair in sources.Where(p => p.Key != "MiniGame")) Assert.That(pair.Value.isPlaying, Is.True, pair.Key);
            int sample = sources["MiniGame"].timeSamples;
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(sources["MiniGame"].timeSamples, Is.EqualTo(sample));
            Call(audio, "SetMiniGamePaused", false);
            Assert.That(sources["MiniGame"].isPlaying, Is.True);
            sources["MiniGame"].Pause();
            Call(audio, "SetMiniGamePaused", true); Call(audio, "SetMiniGamePaused", false);
            Assert.That(sources["MiniGame"].isPlaying, Is.False, "소유자가 직접 정지한 소리는 임의로 재개하지 않습니다.");
            foreach (var pair in sources) Object.Destroy(pair.Value.gameObject);
            yield return null;
            Assert.That(Property<int>(audio, "RegisteredSourceCount"), Is.EqualTo(16));
        }

        [UnityTest]
        public IEnumerator MutedEvent_StillWaitsForClipEndAndRestoresRetreatVolume()
        {
            var footsteps = Find("MotherFootstepsOnlyEvent");
            var source = Field<AudioSource>(footsteps, "footstepsSource"); float volume = source.volume;
            var clip = AudioClip.Create("Muted footsteps timing test", 13230, 1, 44100, false); temporary.Add(clip);
            Set(footsteps, "footstepsClip", clip); Set(footsteps, "turnaroundDelay", 0.05f);
            Call(audio, "SetCategoryVolume", Bus("MainEvent"), 0f, false);
            Assert.That(Call(footsteps, "TryBegin"), Is.True);
            Assert.That(source.isPlaying, Is.True);
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(source.isPlaying, Is.True, "그룹 무음은 이벤트가 기다리는 재생 시계를 멈추지 않습니다.");
            yield return WaitFor(() => Property<object>(footsteps, "Phase").ToString() == "Retreating");
            yield return WaitFor(() => !Property<bool>(footsteps, "IsRunning"));
            Assert.That(source.volume, Is.EqualTo(volume));
            Assert.That(Property<bool>(footsteps, "IsDetectionActive"), Is.False);
        }

        [UnityTest]
        public IEnumerator Heartbeat_PreservesSafeMultiplierAndContinuousPlaybackAcrossDangerChange()
        {
            var heartbeat = Find("MainGameHeartbeat"); heartbeat.enabled = false;
            var source = heartbeat.GetComponent<AudioSource>(); float volume = source.volume;
            PrivateCall(heartbeat, "PlayHeartbeat", false);
            Assert.That(source.clip.name, Is.EqualTo("Heartbeat_Fast")); Assert.That(source.loop, Is.True);
            Assert.That(source.volume, Is.EqualTo(volume * 0.5625f).Within(0.0001f));
            yield return new WaitForSecondsRealtime(0.15f);
            int sample = source.timeSamples;
            PrivateCall(heartbeat, "PlayHeartbeat", true);
            Assert.That(source.timeSamples, Is.GreaterThanOrEqualTo(sample));
            Assert.That(source.volume, Is.EqualTo(volume));
            Call(audio, "SetCategoryVolume", Bus("Heartbeat"), 0.5f, false);
            Assert.That(source.volume, Is.EqualTo(volume), "그룹 음량은 안전·위험 배율의 기준값을 덮어쓰지 않습니다.");
            Assert.That(source.isPlaying, Is.True);
        }

        [UnityTest]
        public IEnumerator GameOverAndRetry_KeepAudioPlayingAtZeroTimeScale_AndKeepOneManager()
        {
            var original = audio;
            Call(audio, "SetMasterVolume", 0.37f, true);
            Call(audio, "SetCategoryVolume", Bus("Heartbeat"), 0.6f, true);
            // 직접 공개 Retry API를 호출하므로 실제 키 입력으로 연출이 건너뛰어지지 않게 매니저 Update는 멈춥니다.
            Call(manager, "TriggerGameOver", Enum.Parse(TypeOf("EGameOverReason"), "CaughtByMother"));
            Assert.That(Time.timeScale, Is.Zero);
            var jumpscare = Find("MotherJumpscare");
            var source = Field<AudioSource>(jumpscare, "audioSource");
            Assert.That(Property<bool>(jumpscare, "IsPlaying"), Is.True, "발각 연출이 시작되어야 합니다.");
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.That(source.isPlaying, Is.True,
                "게임오버 소리 재생: phase=" + Field<object>(jumpscare, "phase") +
                ", phaseTime=" + Field<float>(jumpscare, "phaseTime") + ", clip=" + source.clip + ", active=" + source.gameObject.activeInHierarchy);
            Assert.That(source.outputAudioMixerGroup.name, Is.EqualTo("GameOver"));
            Assert.That(source.clip.name, Is.EqualTo("MotherJumpscareScream"), "비어 있는 직렬화 클립은 기존 합성 비명으로 대체합니다.");
            yield return WaitFor(() => source.clip != null && source.clip.name == "MotherJumpscareStatic", "합성 잡음 재생");
            Assert.That(source.isPlaying, Is.True);
            Call(manager, "RestartMainGame");
            yield return WaitFor(() => Find("MiniGameManager") != manager, "Retry 매니저 교체");
            manager = Find("MiniGameManager"); director = Find("MainGameEventDirector");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"), "Retry 일차 전환 완료");
            Assert.That(Find("SoundManager"), Is.SameAs(original));
            Assert.That(Object.FindObjectsByType(TypeOf("SoundManager"), FindObjectsInactive.Include, FindObjectsSortMode.None).Length, Is.EqualTo(1));
            Assert.That(Property<int>(audio, "RegisteredSourceCount"), Is.EqualTo(16));
            Assert.That(AudioListener.volume, Is.EqualTo(0.37f));
            Assert.That(Call(audio, "GetCategoryVolume", Bus("Heartbeat")), Is.EqualTo(0.6f));
        }

        [UnityTest]
        public IEnumerator LobbyVolumeAndStart_KeepExistingSettingsKeyAndOneAudioManager()
        {
            var original = audio;
            // 로비에서 시작하는 실제 흐름도 검사하되 이전 MainGame 매니저는 정상 언로드 경로로 정리합니다.
            Call(manager, "CloseMiniGameImmediately");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            Object.Destroy(manager.gameObject);
            yield return null;
            manager = null; director = null;
            var menu = Find("MenuManager"); if (menu != null) Object.Destroy(menu.gameObject);
            yield return SceneManager.LoadSceneAsync("Lobby", LoadSceneMode.Single);
            yield return null;
            var title = Find("TitleScreen");
            Assert.That(title, Is.Not.Null);
            Assert.That(Field<UnityEngine.UI.Slider>(title, "masterVolumeSlider").value, Is.EqualTo(1f));
            Call(title, "SetMasterVolume", 0.42f);
            Assert.That(AudioListener.volume, Is.EqualTo(0.42f));
            Assert.That(PlayerPrefs.GetFloat("Settings.MasterVolume"), Is.EqualTo(0.42f));
            Call(title, "StartGame"); Call(title, "StartSelectedDifficulty");
            yield return WaitFor(() => Find("MiniGameManager") != null, "로비에서 MainGame 진입");
            manager = Find("MiniGameManager"); director = Find("MainGameEventDirector");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            Assert.That(Find("SoundManager"), Is.SameAs(original));
            Assert.That(AudioListener.volume, Is.EqualTo(0.42f));
            Assert.That(Property<int>(audio, "RegisteredSourceCount"), Is.EqualTo(16));
        }

        [UnityTest]
        public IEnumerator LivesDepleted_UsesAllOriginalSynthesizedEffectsAndFootstepsAtZeroTimeScale()
        {
            var sequence = Find("MotherLivesDepletedScene");
            var room = Field<AudioSource>(sequence, "roomAudio");
            var door = Field<AudioSource>(sequence, "doorAudio");
            // 전용 연출을 끝까지 실행해 합성 세 종류와 공유 발소리가 각각 원래 경로로 재생되는지 확인합니다.
            Call(manager, "TriggerGameOver", Enum.Parse(TypeOf("EGameOverReason"), "LivesDepleted"));
            Assert.That(Time.timeScale, Is.Zero);
            yield return WaitFor(() => room.clip != null && room.clip.name == "LivesDepletedSlam", "내리치기 합성음");
            Assert.That(room.isPlaying, Is.True);
            yield return WaitFor(() => door.clip != null && door.clip.name == "Step_Walk", "목숨 소진 발소리");
            Assert.That(door.isPlaying, Is.True);
            yield return WaitFor(() => door.clip != null && door.clip.name == "LivesDepletedDoorBang", "문 충격 합성음");
            Assert.That(door.isPlaying, Is.True);
            yield return WaitFor(() => room.clip != null && room.clip.name == "LivesDepletedSwitch", "스위치 합성음");
            Assert.That(room.isPlaying, Is.True);
            Assert.That(room.outputAudioMixerGroup.name, Is.EqualTo("GameOver"));
            Assert.That(door.outputAudioMixerGroup.name, Is.EqualTo("GameOver"));
        }

        [UnityTest]
        public IEnumerator DoorCues_AllFiveVisitsUseCorrectClipsAndIndividualVolumes()
        {
            var sound = Find("DoorMovementAudio"); var door = Find("DoorController");
            var source = sound.GetComponent<AudioSource>();
            var entries = Field<IList>(sound, "events");
            Assert.That(entries.Count, Is.EqualTo(5));
            Set(sound, "volume", 0.6f);
            foreach (object entry in entries)
            {
                var behaviour = (MonoBehaviour)entry.GetType().GetField("eventBehaviour").GetValue(entry);
                var opening = entry.GetType().GetField("opening").GetValue(entry);
                var closing = entry.GetType().GetField("closing").GetValue(entry);
                opening.GetType().GetField("volume").SetValue(opening, 0.5f);
                closing.GetType().GetField("volume").SetValue(closing, 0.25f);
                PrepareFastDoorVisit(behaviour, door);
                int opened = 0, closed = 0;
                Action<bool> observer = isOpening =>
                {
                    Assert.That(source.clip?.name, Is.EqualTo(isOpening ? "Door_Open" : "Door_Close"), behaviour.GetType().Name);
                    Assert.That(source.volume, Is.EqualTo(isOpening ? 0.3f : 0.15f).Within(0.0001f));
                    if (isOpening) opened++; else closed++;
                };
                door.GetType().GetEvent("MovementStarted").AddEventHandler(door, observer);
                try
                {
                    Assert.That(Call(behaviour, "TryBegin"), Is.True);
                    yield return WaitFor(() => !Property<bool>(behaviour, "IsRunning"), behaviour.GetType().Name + " 개폐음");
                    Assert.That(opened, Is.EqualTo(1)); Assert.That(closed, Is.EqualTo(1));
                    Assert.That(source.clip.name, Is.EqualTo("Door_Close"));
                    Assert.That(source.isPlaying, Is.True, "정상 닫힘 뒤 효과음의 잔향을 중간에 자르지 않습니다.");
                    Assert.That(source.outputAudioMixerGroup.name, Is.EqualTo("MainEvent"));
                }
                finally
                {
                    door.GetType().GetEvent("MovementStarted").RemoveEventHandler(door, observer);
                    Call(behaviour, "Cancel"); Call(door, "SetOpenImmediate", false);
                }
            }
        }

        [UnityTest]
        public IEnumerator DoorCues_StartAndFinishAnchorsRespectSeparateDelays()
        {
            var sound = Find("DoorMovementAudio"); var door = Find("DoorController"); var visit = Find("MotherDoorVisitEvent");
            PrepareFastDoorVisit(visit, door); Set(visit, "afterFootstepsDelay", 10f);
            Set(door, "openDuration", 0.2f); Set(door, "closeDuration", 0.2f);
            var source = sound.GetComponent<AudioSource>();
            object entry = Field<IList>(sound, "events")[0];
            var open = entry.GetType().GetField("opening").GetValue(entry);
            var close = entry.GetType().GetField("closing").GetValue(entry);
            open.GetType().GetField("delaySeconds").SetValue(open, 0.12f);
            close.GetType().GetField("moment").SetValue(close, Enum.ToObject(close.GetType().GetField("moment").FieldType, 1));
            close.GetType().GetField("delaySeconds").SetValue(close, 0.12f);
            Assert.That(Call(visit, "TryBegin"), Is.True);
            try
            {
                float started = Time.realtimeSinceStartup; Call(door, "Open");
                yield return new WaitForSecondsRealtime(0.04f);
                Assert.That(source.timeSamples, Is.Zero, "시작 기준의 지연 전에는 재생 위치가 진행되면 안 됩니다.");
                yield return WaitFor(() => source.timeSamples > 0, "열림 시작 기준 지연");
                Assert.That(Time.realtimeSinceStartup - started, Is.InRange(0.1f, 0.35f));
                yield return WaitFor(() => Property<bool>(door, "IsOpen"));
                Call(door, "Close");
                yield return new WaitForSecondsRealtime(0.05f);
                Assert.That(source.clip, Is.Null, "완료 기준은 닫히는 도중에 예약하지 않습니다.");
                yield return WaitFor(() => Property<bool>(door, "IsClosed"));
                float finished = Time.realtimeSinceStartup;
                yield return new WaitForSecondsRealtime(0.04f);
                Assert.That(source.timeSamples, Is.Zero);
                yield return WaitFor(() => source.timeSamples > 0, "닫힘 완료 기준 지연");
                Assert.That(Time.realtimeSinceStartup - finished, Is.InRange(0.1f, 0.35f));
                Assert.That(source.clip.name, Is.EqualTo("Door_Close"));
            }
            finally { Call(visit, "Cancel"); }
        }

        [UnityTest]
        public IEnumerator DoorCues_CancelPendingAndGameOverAfterCompletionLeaveNoLateSound()
        {
            var sound = Find("DoorMovementAudio"); var door = Find("DoorController"); var visit = Find("MotherDoorVisitEvent");
            PrepareFastDoorVisit(visit, door); Set(visit, "afterFootstepsDelay", 10f);
            var source = sound.GetComponent<AudioSource>();
            object entry = Field<IList>(sound, "events")[0];
            var opening = entry.GetType().GetField("opening").GetValue(entry);
            opening.GetType().GetField("delaySeconds").SetValue(opening, 0.3f);
            Assert.That(Call(visit, "TryBegin"), Is.True); Call(door, "Open"); Call(visit, "Cancel");
            yield return new WaitForSecondsRealtime(0.45f);
            Assert.That(source.clip, Is.Null); Assert.That(source.isPlaying, Is.False);
            // 이벤트가 끝난 뒤의 닫힘 잔향도 전체 게임오버가 즉시 정리하는지 검사합니다.
            opening.GetType().GetField("delaySeconds").SetValue(opening, 0f);
            Set(visit, "afterFootstepsDelay", 0.01f);
            Assert.That(Call(visit, "TryBegin"), Is.True);
            yield return WaitFor(() => !Property<bool>(visit, "IsRunning"));
            Assert.That(source.isPlaying, Is.True);
            Call(manager, "TriggerGameOver", Enum.Parse(TypeOf("EGameOverReason"), "CaughtByMother"));
            Assert.That(source.clip, Is.Null); Assert.That(source.isPlaying, Is.False);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.That(source.isPlaying, Is.False);
        }

        [UnityTest]
        public IEnumerator DoorCues_UnlistedComputerScareAndSilentResetsDoNotPlay()
        {
            var sound = Find("DoorMovementAudio"); var door = Find("DoorController"); var scare = Find("MotherComputerScareEvent");
            var source = sound.GetComponent<AudioSource>(); Set(scare, "noiseSeconds", 3f);
            Assert.That(Call(scare, "TryBegin"), Is.True); Call(door, "Open");
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(source.clip, Is.Null); Assert.That(source.isPlaying, Is.False);
            Assert.That(Field<AudioSource>(scare, "computerSource").isPlaying, Is.True, "기존 모니터 잡음은 계속 재생합니다.");
            Call(door, "SetOpenImmediate", false); Call(scare, "Cancel");
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(source.isPlaying, Is.False);
        }

        // 저장된 동작·경로는 그대로 사용하고 테스트 실행의 경고·관찰·이동 시간만 줄여 다섯 실제 퇴장을 검사합니다.
        private void PrepareFastDoorVisit(MonoBehaviour behaviour, MonoBehaviour door)
        {
            Call(director, "StopEvents");
            Set(manager, "isMiniGameHidden", true);
            Set(door, "openDuration", 0.06f); Set(door, "closeDuration", 0.06f);
            Set(Find("MotherActorController"), "moveSpeed", 100f);
            var clip = AudioClip.Create("Door sequence short warning", 4410, 1, 44100, false); temporary.Add(clip);
            foreach (string name in new[] { "footstepsClip", "closetClip" })
            {
                var field = behaviour.GetType().GetField(name, Fields); if (field != null) field.SetValue(behaviour, clip);
            }
            foreach (string name in new[] { "afterFootstepsDelay", "beforeRushDelay", "quietSoundInterval", "revealDelay", "noiseSeconds", "crawlSeconds", "standSeconds", "growSeconds", "descendSeconds" })
            {
                var field = behaviour.GetType().GetField(name, Fields); if (field != null) field.SetValue(behaviour, 0.02f);
            }
            foreach (string name in new[] { "rushMoveSpeed", "exitMoveSpeed" })
            {
                var field = behaviour.GetType().GetField(name, Fields); if (field != null) field.SetValue(behaviour, 100f);
            }
            var watch = behaviour.GetType().GetField("watchSeconds", Fields);
            watch.SetValue(behaviour, watch.FieldType == typeof(Vector2) ? (object)Vector2.zero : 0f);
        }

        private static IEnumerator WaitFor(Func<bool> condition, string stage = "상태 전환")
        {
            float limit = Time.realtimeSinceStartup + 20f;
            while (!condition()) { Assert.That(Time.realtimeSinceStartup, Is.LessThan(limit), "오디오 통합 시간 초과: " + stage); yield return null; }
        }
    }
}
