using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GE.MiniGames.PlayModeTests
{
    // 저장된 옷장·오디오·Director로 네 번의 소리, 안전 구간, 취소 뒤 공유 자원 복원을 검증합니다.
    [Category("MainGameEventIntegration")]
    public sealed class MainGameClosetScareEventTests
    {
        private MonoBehaviour manager, director, scare, doors, exitDoor;
        private AudioSource source;
        private AudioClip testClip;
        private Transform model;
        private float volume, originalTimeScale;
        private int lives;
        private bool originalRunInBackground;
        private static readonly BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        [UnitySetUp]
        public IEnumerator LoadHost()
        {
            originalTimeScale = Time.timeScale;
            originalRunInBackground = Application.runInBackground;
            Application.runInBackground = true;
            Time.timeScale = 1f;
            yield return SceneManager.LoadSceneAsync("MainGame", LoadSceneMode.Single);
            yield return null;
            manager = Find("MiniGameManager");
            director = Find("MainGameEventDirector");
            scare = Find("MotherClosetScareEvent");
            Assert.That(scare, Is.Not.Null);
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            // 게임기를 보이는 상태로 고정하여 숨김 입력이 무발각 검증을 대신하지 못하게 합니다.
            manager.enabled = false;
            Field<MiniGameController>(manager, "currentMiniGameController").KeyboardInputEnabled = false;
            Set(manager, "isMiniGameHidden", false);
            Call(director, "StopEvents");
            MainGameTestEvents.UseOnly(director, scare);
            doors = Field<MonoBehaviour>(scare, "closetDoors");
            exitDoor = Find("DoorController");
            model = Field<Transform>(Find("MotherActorController"), "actorRoot");
            source = Field<AudioSource>(scare, "closetSource");
            volume = source.volume;
            lives = Property<int>(manager, "CurrentLives");
            testClip = AudioClip.Create("Closet scare verification", 4410, 1, 44100, false);
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (director != null) Call(director, "StopEvents");
            if (manager != null)
            {
                Call(manager, "CloseMiniGameImmediately");
                yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
                Object.Destroy(manager.gameObject);
            }
            var menu = Find("MenuManager");
            if (menu != null) Object.Destroy(menu.gameObject);
            SceneManager.SetActiveScene(SceneManager.CreateScene("Closet scare cleanup"));
            var scene = SceneManager.GetSceneByName("MainGame");
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            if (testClip != null) Object.Destroy(testClip);
            Time.timeScale = originalTimeScale;
            Application.runInBackground = originalRunInBackground;
            yield return null;
        }

        [UnityTest]
        public IEnumerator FourSoundsAndInspectorDelays_StaySafeWithGameVisible_AndWaitForFinalAudio()
        {
            var visit = Find("MotherClosetVisitEvent");
            Assert.That(Field<AudioClip>(scare, "closetClip"), Is.SameAs(Field<AudioClip>(visit, "closetClip")));
            Assert.That(Field<float>(scare, "quietSoundInterval"), Is.EqualTo(Field<float>(visit, "quietSoundInterval")));
            Assert.That(Field<float>(scare, "openHoldSeconds"), Is.EqualTo(1f));
            Assert.That(Field<float>(scare, "afterCloseDelay"), Is.EqualTo(0.5f));
            Assert.That(source.spatialBlend, Is.EqualTo(1f));
            Set(scare, "closetClip", testClip);
            Set(scare, "quietSoundInterval", 0.12f);
            Set(scare, "beforeOpenDelay", 0.14f);
            Set(scare, "openHoldSeconds", 0.16f);
            Set(scare, "afterCloseDelay", 0.18f);
            Set(doors, "openSeconds", 0.05f);
            Set(doors, "closeSeconds", 0.05f);
            StartScare();
            AssertSound(0.75f);
            yield return WaitSafe(() => Phase == "BetweenQuietSounds");
            float at = Time.time;
            yield return WaitSafe(() => Phase == "SecondQuietSound");
            Assert.That(Time.time - at, Is.EqualTo(0.12f).Within(0.1f));
            AssertSound(0.75f);
            yield return WaitSafe(() => Phase == "BeforeOpening");
            at = Time.time;
            yield return WaitSafe(() => Phase == "Opening");
            Assert.That(Time.time - at, Is.EqualTo(0.14f).Within(0.1f));
            AssertSound(1f);
            yield return WaitSafe(() => Phase == "Open");
            Assert.That(Property<bool>(doors, "IsOpen"), Is.True);
            at = Time.time;
            yield return WaitSafe(() => Phase == "Closing");
            Assert.That(Time.time - at, Is.EqualTo(0.16f).Within(0.1f));
            yield return WaitSafe(() => Phase == "AfterClosing");
            Assert.That(Property<bool>(doors, "IsClosed"), Is.True);
            at = Time.time;
            yield return WaitSafe(() => Phase == "FinalSound");
            Assert.That(Time.time - at, Is.EqualTo(0.18f).Within(0.1f));
            AssertSound(1f);
            Assert.That(Property<object>(director, "State").ToString(), Is.EqualTo("Running"));
            yield return WaitSafe(() => !Property<bool>(scare, "IsRunning"));
            yield return null;
            AssertClean();
            Assert.That(Property<object>(director, "State").ToString(), Is.EqualTo("Waiting"));
            Assert.That(Property<float>(director, "SecondsUntilNextEvent"), Is.GreaterThan(0f));
        }

        [UnityTest]
        public IEnumerator CancelInEveryPhase_ClosesSharedDoors_RestoresVolume_AndStopsDelayedSounds()
        {
            Set(scare, "closetClip", testClip);
            Set(scare, "quietSoundInterval", 0.1f);
            Set(scare, "beforeOpenDelay", 0.1f);
            Set(scare, "openHoldSeconds", 0.1f);
            Set(scare, "afterCloseDelay", 0.1f);
            Set(doors, "openSeconds", 0.1f);
            Set(doors, "closeSeconds", 0.1f);
            // 소리·문 이동·대기 구간 모두에서 취소하여 취소된 코루틴의 재생 잔여 작업을 검사합니다.
            foreach (var phase in new[] { "FirstQuietSound", "BetweenQuietSounds", "SecondQuietSound", "BeforeOpening", "Opening", "Open", "Closing", "AfterClosing", "FinalSound" })
            {
                StartScare();
                yield return WaitSafe(() => Phase == phase);
                Call(director, "StopEvents");
                AssertClean();
                yield return new WaitForSeconds(0.2f);
                AssertClean();
            }
        }

        private IEnumerator WaitSafe(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 8f;
            while (!condition() && Time.realtimeSinceStartup < deadline)
            {
                AssertSafe();
                yield return null;
            }
            Assert.That(condition(), Is.True, "빈 옷장 이벤트의 상태 전환이 완료되지 않았습니다.");
            AssertSafe();
        }

        private void AssertSafe()
        {
            Assert.That(Property<bool>(scare, "IsDetectionActive"), Is.False);
            Assert.That(Property<bool>(director, "IsDetectionActive"), Is.False);
            Assert.That(Property<bool>(manager, "IsGameOver"), Is.False);
            Assert.That(Property<int>(manager, "CurrentLives"), Is.EqualTo(lives));
            Assert.That(model.gameObject.activeSelf, Is.False);
            Assert.That(Property<bool>(exitDoor, "IsClosed"), Is.True);
        }

        private void AssertSound(float multiplier)
        {
            Assert.That(source.isPlaying, Is.True);
            Assert.That(source.volume, Is.EqualTo(volume * multiplier).Within(0.001f));
        }

        private void AssertClean()
        {
            AssertSafe();
            Assert.That(Phase, Is.EqualTo("Idle"));
            Assert.That(source.isPlaying, Is.False);
            Assert.That(source.volume, Is.EqualTo(volume).Within(0.001f));
            Assert.That(Property<bool>(doors, "IsClosed"), Is.True);
        }

        private void StartScare() => Assert.That((bool)Call(director, "TryRunNextEventImmediately"), Is.True);
        private string Phase => Property<object>(scare, "Phase").ToString();
        private static MonoBehaviour Find(string name) => Object.FindFirstObjectByType(Type.GetType(name + ", Assembly-CSharp", true)) as MonoBehaviour;
        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, PrivateInstance).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, PrivateInstance).SetValue(target, value);
        private static T Property<T>(object target, string name) => (T)target.GetType().GetProperty(name).GetValue(target);
        private static object Call(object target, string name) => target.GetType().GetMethod(name).Invoke(target, null);
        private static IEnumerator WaitFor(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 20f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, "미니게임 씬 전환이 완료되지 않았습니다.");
        }
    }
}
