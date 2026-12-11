using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GE.MiniGames.PlayModeTests
{
    // 실제 텍스트 버튼의 마우스 경로로 로비 클릭음·패널·난이도 선택과 씬 전환을 함께 검사합니다.
    public sealed class LobbyClickAudioTests
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        private MonoBehaviour title, audio;
        private AudioSource source;
        private Keyboard keyboard;
        private Mouse mouse;
        private readonly List<InputDevice> disabled = new List<InputDevice>();
        private bool background;
        private float timeScale, master, ui;
        private InputSettings.BackgroundBehavior focus;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode editorFocus;
#endif
        private static Type TypeOf(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static MonoBehaviour Find(string name) => Object.FindFirstObjectByType(TypeOf(name)) as MonoBehaviour;
        private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name).Invoke(target, args);
        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, Fields).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, Fields).SetValue(target, value);
        private static T Property<T>(object target, string name) => (T)target.GetType().GetProperty(name).GetValue(target);
        private static object UiBus => Enum.Parse(TypeOf("SoundBus"), "UI");

        [UnitySetUp]
        public IEnumerator LoadLobby()
        {
            // 테스트 장치만 사용하여 작업 중인 사용자의 실제 키·마우스가 시작·종료 버튼에 들어오지 않게 합니다.
            background = Application.runInBackground; timeScale = Time.timeScale; focus = InputSystem.settings.backgroundBehavior;
            Application.runInBackground = true; Time.timeScale = 1f;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            editorFocus = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            foreach (var device in InputSystem.devices.ToArray())
                if (device.enabled && (device is UnityEngine.InputSystem.Pointer || device is Keyboard)) { disabled.Add(device); InputSystem.DisableDevice(device); }
            keyboard = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>();
            yield return SceneManager.LoadSceneAsync("Lobby", LoadSceneMode.Single); yield return null;
            title = Find("TitleScreen"); audio = Find("SoundManager");
            Assert.That(title, Is.Not.Null);
            source = Field<AudioSource>(title, "buttonClickSource");
            Assert.That(source, Is.Not.Null);
            master = Property<float>(audio, "MasterVolume"); ui = (float)Call(audio, "GetCategoryVolume", UiBus);
            Call(audio, "SetMasterVolume", 1f, false); Call(audio, "SetCategoryVolume", UiBus, 1f, false);
            // 최종 오디오 분석 버퍼의 최초 요청은 준비용이며 초기 무음 상태를 따로 확인합니다.
            AudioListener.GetOutputData(new float[4096], 0);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            var director = Find("MainGameEventDirector"); if (director != null) Call(director, "StopEvents");
            var manager = Find("MiniGameManager");
            if (manager != null)
            {
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
                Call(manager, "CloseMiniGameImmediately");
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning")); Object.Destroy(manager.gameObject);
            }
            var menu = Find("MenuManager"); if (menu != null) Object.Destroy(menu.gameObject);
            var scenes = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToArray();
            SceneManager.SetActiveScene(SceneManager.CreateScene("Lobby click cleanup"));
            foreach (var scene in scenes) if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            if (audio != null) { Call(audio, "SetMasterVolume", master, false); Call(audio, "SetCategoryVolume", UiBus, ui, false); }
            if (mouse != null && mouse.added) InputSystem.RemoveDevice(mouse);
            if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
            foreach (var device in disabled) if (device.added) InputSystem.EnableDevice(device);
            disabled.Clear(); InputSystem.settings.backgroundBehavior = focus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = editorFocus;
#endif
            Application.runInBackground = background; Time.timeScale = timeScale; yield return null;
        }

        [UnityTest]
        public IEnumerator Settings_SquareSlidersPreviewBrightnessAndRestoreItInMainGame()
        {
            // 실제 로비의 저장값을 보존하고, 원본 조명 복원과 씬 전환 후 적용을 함께 검증합니다.
            const string key = "Settings.Brightness";
            bool saved = PlayerPrefs.HasKey(key);
            float original = PlayerPrefs.GetFloat(key, 0.4f);
            try
            {
                yield return Click(Button("SettingsButton"));
                var slider = Field<UnityEngine.UI.Slider>(title, "brightnessSlider");
                var volume = Field<UnityEngine.UI.Slider>(title, "masterVolumeSlider");
                var label = Field<TMPro.TMP_Text>(title, "brightnessValue");
                var moon = Find("RoomBrightness").GetComponent<Light>();
                Assert.That(slider.value, Is.EqualTo(original).Within(0.001f));
                Assert.That(slider.isActiveAndEnabled && volume.isActiveAndEnabled, Is.True);
                foreach (var bar in new[] { volume, slider })
                {
                    Assert.That(bar.handleRect.rect.width, Is.EqualTo(bar.handleRect.rect.height).Within(0.01f));
                    foreach (var image in bar.GetComponentsInChildren<UnityEngine.UI.Image>())
                        Assert.That(image.sprite, Is.Null, image.name);
                }

                float volumeBefore = volume.value;
                // 조절 범위 양 끝과 중간에서 달빛 및 위·수평·아래 방향의 주변광을 기록해 실제 방과 대조합니다.
                var preview = new Dictionary<float, (float moon, Color sky, Color equator, Color ground)>();
                foreach (float level in new[] { 0f, 0.2f, 0.4f, 0.8f, 1f })
                {
                    slider.value = level;
                    Assert.That(moon.intensity, Is.EqualTo(2.56f * level / 0.4f).Within(0.001f));
                    preview[level] = (moon.intensity, RenderSettings.ambientSkyColor,
                        RenderSettings.ambientEquatorColor, RenderSettings.ambientGroundColor);
                }
                slider.value = 0.4f;
                Assert.That(label.text, Is.EqualTo("40%"));
                Assert.That(moon.intensity, Is.EqualTo(2.56f).Within(0.001f));
                Color sky = RenderSettings.ambientSkyColor;

                // 손잡이가 움직일 수 있는 영역의 80% 지점을 실제 포인터로 누릅니다.
                var track = (RectTransform)slider.handleRect.parent;
                var point = RectTransformUtility.WorldToScreenPoint(null, track.TransformPoint(
                    new Vector2(Mathf.Lerp(track.rect.xMin, track.rect.xMax, 0.8f), track.rect.center.y)));
                InputSystem.QueueStateEvent(mouse, new MouseState { position = point }); yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = point, buttons = 1 }); yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = point }); yield return null;
                Assert.That(label.text, Is.EqualTo("80%"));
                Assert.That(moon.intensity, Is.EqualTo(5.12f).Within(0.001f));
                Assert.That(RenderSettings.ambientSkyColor.b, Is.EqualTo(sky.b * 2f).Within(0.001f));
                Assert.That(volume.value, Is.EqualTo(volumeBefore));
                yield return Click(Button("CloseButton", "SettingsPanel"));
                Assert.That(PlayerPrefs.GetFloat(key), Is.EqualTo(0.8f).Within(0.001f));

                yield return SceneManager.LoadSceneAsync("MainGame", LoadSceneMode.Single);
                yield return null;
                var room = Find("RoomBrightness");
                var mainLight = room.GetComponent<Light>();
                Assert.That(mainLight.intensity, Is.EqualTo(5.12f).Within(0.001f));
                foreach (var entry in preview)
                {
                    Call(room, "Apply", entry.Key);
                    Assert.That(mainLight.intensity, Is.EqualTo(entry.Value.moon).Within(0.001f));
                    Assert.That(RenderSettings.ambientSkyColor, Is.EqualTo(entry.Value.sky));
                    Assert.That(RenderSettings.ambientEquatorColor, Is.EqualTo(entry.Value.equator));
                    Assert.That(RenderSettings.ambientGroundColor, Is.EqualTo(entry.Value.ground));
                }
            }
            finally
            {
                if (saved) PlayerPrefs.SetFloat(key, original);
                else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
        }

        [UnityTest]
        public IEnumerator InitialStateAndEscape_DoNotPlayClickSound()
        {
            Assert.That(source.outputAudioMixerGroup.name, Is.EqualTo("UI"));
            Assert.That(source.playOnAwake || source.loop, Is.False);
            Assert.That(source.spatialBlend, Is.Zero);
            Assert.That(source.isPlaying, Is.False);
            Call(title, "CloseAllPanels"); yield return null; Assert.That(source.isPlaying, Is.False);
            yield return Click(Button("SettingsButton")); yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(source.isPlaying, Is.False, "5.1초 파일의 뒤쪽 무음은 재생하지 않습니다.");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Escape)); yield return null; yield return null;
            Assert.That(Field<GameObject>(title, "settingsPanel").activeSelf, Is.False);
            Assert.That(source.isPlaying, Is.False, "Esc는 클릭이 아니므로 소리를 추가하지 않습니다.");
        }

        [UnityTest]
        public IEnumerator MenuArrowSettingsAndCreditsButtons_PlayAndKeepTheirNavigation()
        {
            yield return ClickAndAssert(Button("StartButton"));
            Assert.That(Field<GameObject>(title, "difficultySelector").activeSelf, Is.True);
            yield return ClickAndAssert(Button("DifficultyArrowButton"));
            Assert.That(Property<object>(title, "SelectedDifficulty").ToString(), Is.EqualTo("Hard"));
            yield return ClickAndAssert(Button("DifficultyArrowButton"));
            // 두 번째 오른쪽 클릭은 마지막 단계인 어려움으로 이동합니다.
            Assert.That(Property<object>(title, "SelectedDifficulty").ToString(), Is.EqualTo("Hardcore"));
            yield return ClickAndAssert(Button("SettingsButton"));
            Assert.That(Field<GameObject>(title, "settingsPanel").activeSelf, Is.True);
            yield return ClickAndAssert(Button("CloseButton", "SettingsPanel"));
            Assert.That(Field<GameObject>(title, "settingsPanel").activeSelf, Is.False);
            yield return ClickAndAssert(Button("CreditsButton"));
            Assert.That(Field<GameObject>(title, "creditsPanel").activeSelf, Is.True);
            yield return ClickAndAssert(Button("CloseButton", "CreditsPanel"));
            Assert.That(Field<GameObject>(title, "creditsPanel").activeSelf, Is.False);
        }

        [UnityTest] public IEnumerator NormalDifficultyButton_PlaysBeforeMainGameLoads() => StartDifficulty(false);
        [UnityTest] public IEnumerator HardDifficultyButton_PlaysBeforeMainGameLoads() => StartDifficulty(true);

        private IEnumerator StartDifficulty(bool hard)
        {
            yield return ClickAndAssert(Button("StartButton"));
            if (hard) yield return ClickAndAssert(Button("DifficultyArrowButton"));
            // 페이드를 0초로 줄여도 실제 클릭음 구간을 재생한 뒤 MainGame으로 전환하는지 확인합니다.
            Set(title, "startFadeSeconds", 0f);
            yield return ClickAndAssert(Button("DifficultyButton"));
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo("Lobby"));
            yield return WaitFor(() => Find("MiniGameManager") != null);
            var manager = Find("MiniGameManager"); yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            Assert.That(Property<object>(Find("MainGameEventDirector"), "AppliedDifficulty").ToString(), Is.EqualTo(hard ? "Hard" : "Normal"));
            Assert.That(Property<int>(audio, "RegisteredSourceCount"), Is.EqualTo(24), "MainGame 클리어·BGM 소스·방 환경음 4층·주인공 동작음 2개·화면 전환 소리 2개를 포함하며 로비 전용 소스는 남기지 않습니다.");
        }

        [UnityTest]
        public IEnumerator LobbyMusic_LoopsDroneOnMainEvent_AndFadesOutWithStartFade()
        {
            // 로비 배경음이 MainEvent 그룹 2D로 드론을 반복하고, 난이도 확정 뒤 시작 페이드에 맞춰 0이 된 다음 MainGame에서 남지 않는지 확인합니다.
            var music = Find("LobbyMusic");
            Assert.That(music, Is.Not.Null);
            var drone = Field<AudioSource>(music, "droneSource");
            var box = Field<AudioSource>(music, "musicBoxSource");
            foreach (var s in new[] { drone, box })
            {
                Assert.That(s.outputAudioMixerGroup.name, Is.EqualTo("MainEvent"));
                Assert.That(s.spatialBlend, Is.Zero);
            }
            Assert.That(drone.isPlaying && drone.loop, Is.True);
            Assert.That(drone.clip.name, Is.EqualTo("Lobby_DarkDrone"));
            Assert.That(box.loop, Is.False, "오르골은 간격을 두고 한 곡씩 반복합니다.");
            Assert.That(box.clip.name, Is.EqualTo("Lobby_MusicBox"));
            yield return WaitFor(() => Property<float>(music, "Level") >= 1f);
            yield return ClickAndAssert(Button("StartButton"));
            yield return ClickAndAssert(Button("DifficultyButton"));
            yield return WaitFor(() => music == null || Property<float>(music, "Level") <= 0f);
            yield return WaitFor(() => Find("MiniGameManager") != null);
            Assert.That(Find("LobbyMusic") == null, Is.True, "MainGame에는 로비 배경음이 남지 않습니다.");
        }

        [UnityTest]
        public IEnumerator LateFrameClick_KeepsItsFullRealtimePlaybackWindow()
        {
            // 처리 시간이 긴 프레임 끝의 클릭도 다음 프레임에서 즉시 잘리지 않아야 합니다.
            System.Threading.Thread.Sleep(300);
            Button("StartButton").onClick.Invoke();
            yield return null;
            Assert.That(source.isPlaying, Is.True);
            yield return new WaitForSecondsRealtime(0.08f);
            Assert.That(source.isPlaying, Is.True);
        }

        [UnityTest]
        public IEnumerator UiMute_StopsActualOutputWithoutBlockingButtonActions()
        {
            // 실제 출력에서 클릭음만 재기 위해 MainEvent 그룹의 로비 배경음(LobbyMusic)을 멈춥니다.
            var music = Find("LobbyMusic"); if (music != null) music.enabled = false;
            yield return ClickAndAssert(Button("SettingsButton"));
            yield return new WaitForSecondsRealtime(0.07f);
            Assert.That(OutputRms(), Is.GreaterThan(0.0001f), "실제 클릭음 출력이 있어야 합니다.");
            yield return ClickAndAssert(Button("CloseButton", "SettingsPanel"));
            Call(audio, "SetCategoryVolume", UiBus, 0f, false);
            yield return ClickAndAssert(Button("SettingsButton")); yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(Field<GameObject>(title, "settingsPanel").activeSelf, Is.True);
            Assert.That(OutputRms(), Is.LessThan(0.00001f), "UI 그룹 음량 0은 실제 출력에 적용되어야 합니다.");
        }

        private UnityEngine.UI.Button Button(string name, string parent = null) =>
            title.GetComponentsInChildren<UnityEngine.UI.Button>(true).Single(b => b.name == name && (parent == null || b.transform.parent.name == parent));

        private IEnumerator ClickAndAssert(UnityEngine.UI.Button button)
        {
            yield return Click(button);
            Assert.That(source.isPlaying, Is.True, button.name);
            Assert.That(source.clip.name, Is.EqualTo("Click_8bit"));
        }

        private IEnumerator Click(UnityEngine.UI.Button button)
        {
            Assert.That(button.isActiveAndEnabled && button.IsInteractable(), Is.True, button.name);
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform; var canvas = button.GetComponentInParent<Canvas>();
            var camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var point = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point }); yield return null; yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point, buttons = 1 }); yield return null; yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = point }); yield return null; yield return null;
        }

        private static float OutputRms()
        {
            var data = new float[4096]; AudioListener.GetOutputData(data, 0);
            return (float)Math.Sqrt(data.Select(v => (double)v * v).Average());
        }

        private static IEnumerator WaitFor(Func<bool> condition)
        {
            float limit = Time.realtimeSinceStartup + 20f;
            while (!condition()) { Assert.That(Time.realtimeSinceStartup, Is.LessThan(limit)); yield return null; }
        }
    }
}
