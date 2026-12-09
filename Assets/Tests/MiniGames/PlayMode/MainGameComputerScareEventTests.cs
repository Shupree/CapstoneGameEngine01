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
    // 실제 모니터·의자·Director로 무발각, 지정 시간의 소리 유지, 부드러운 왕복과 취소 복원을 확인합니다.
    [Category("MainGameEventIntegration")]
    public sealed class MainGameComputerScareEventTests
    {
        private MonoBehaviour manager, director, scare, door;
        private AudioSource source;
        private AudioClip testClip, originalClip;
        private Renderer monitor;
        private Material[] originalMaterials;
        private Transform chair, destination, model;
        private Vector3 originalChairPosition, originalChairScale;
        private Quaternion originalChairRotation;
        private float originalTimeScale;
        private bool originalRunInBackground, originalLoop;
        private int lives;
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
            scare = Find("MotherComputerScareEvent");
            Assert.That(scare, Is.Not.Null);
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            // 게임기가 보이는 상태에서 직접 무발각을 검증하고 미니게임의 입력·실패는 분리합니다.
            manager.enabled = false;
            Field<MiniGameController>(manager, "currentMiniGameController").KeyboardInputEnabled = false;
            Set(manager, "isMiniGameHidden", false);
            Call(director, "StopEvents");
            MainGameTestEvents.UseOnly(director, scare);
            source = Field<AudioSource>(scare, "computerSource");
            originalClip = source.clip;
            originalLoop = source.loop;
            monitor = Field<Renderer>(scare, "monitorRenderer");
            originalMaterials = monitor.sharedMaterials;
            chair = Field<Transform>(scare, "chair");
            destination = Field<Transform>(scare, "chairMovedPosition");
            originalChairPosition = chair.localPosition;
            originalChairRotation = chair.localRotation;
            originalChairScale = chair.localScale;
            model = Field<Transform>(Find("MotherActorController"), "actorRoot");
            door = Find("DoorController");
            lives = Property<int>(manager, "CurrentLives");
            testClip = AudioClip.Create("Computer scare verification", 2205, 1, 44100, false);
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
            SceneManager.SetActiveScene(SceneManager.CreateScene("Computer scare cleanup"));
            var scene = SceneManager.GetSceneByName("MainGame");
            if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            if (testClip != null) Object.Destroy(testClip);
            Time.timeScale = originalTimeScale;
            Application.runInBackground = originalRunInBackground;
            yield return null;
        }

        [UnityTest]
        public IEnumerator WarningLoopsForConfiguredDuration_ThenChairSlidesAndReturnsWithoutDetection()
        {
            var visit = Find("MotherComputerVisitEvent");
            Assert.That(Field<AudioClip>(scare, "computerClip"), Is.SameAs(Field<AudioClip>(visit, "computerClip")));
            Assert.That(Field<Material>(scare, "warningScreenMaterial"), Is.SameAs(Field<Material>(visit, "warningScreenMaterial")));
            // 저장된 사용자 대기 시간의 특정 기본값을 강제하지 않습니다. 아래에서 테스트용 0.15초의 실제 적용을 검사합니다.
            Assert.That(Field<float>(scare, "chairHoldSeconds"), Is.GreaterThanOrEqualTo(0f));
            Assert.That(chair.name, Is.EqualTo("Office Chair"), "바퀴를 포함한 의자 루트 전체가 움직여야 합니다.");
            Set(scare, "computerClip", testClip);
            Set(scare, "noiseSeconds", 0.25f);
            Set(scare, "moveOutSeconds", 0.25f);
            Set(scare, "chairHoldSeconds", 0.15f);
            Set(scare, "returnSeconds", 0.25f);
            destination.position = chair.position + new Vector3(0.3f, 0f, 0.2f);
            StartScare();
            int slot = Field<int>(scare, "screenMaterialSlot");
            Assert.That(monitor.sharedMaterials[slot], Is.SameAs(Field<Material>(visit, "warningScreenMaterial")));
            Assert.That(monitor.sharedMaterials[0], Is.SameAs(originalMaterials[0]));
            Assert.That(source.isPlaying && source.loop, Is.True);
            float started = Time.time;
            yield return new WaitForSeconds(0.12f);
            AssertSafe();
            Assert.That(source.isPlaying, Is.True, "짧은 클립이 끝나도 설정한 경고 시간까지 반복해야 합니다.");
            Assert.That(chair.localPosition, Is.EqualTo(originalChairPosition));
            yield return WaitSafe(() => Phase == "MovingOut");
            Assert.That(Time.time - started, Is.EqualTo(0.25f).Within(0.1f));
            CollectionAssert.AreEqual(originalMaterials, monitor.sharedMaterials);
            Assert.That(source.isPlaying, Is.False);
            yield return new WaitForSeconds(0.08f);
            Assert.That(Vector3.Distance(chair.localPosition, originalChairPosition), Is.GreaterThan(0.001f));
            Assert.That(Vector3.Distance(chair.position, destination.position), Is.GreaterThan(0.001f));
            yield return WaitSafe(() => Phase == "Holding");
            Assert.That(Vector3.Distance(chair.position, destination.position), Is.LessThan(0.001f));
            float arrivedAt = Time.time;
            yield return WaitSafe(() => Phase == "Returning");
            Assert.That(Time.time - arrivedAt, Is.EqualTo(0.15f).Within(0.1f));
            yield return WaitSafe(() => !Property<bool>(scare, "IsRunning"));
            yield return null;
            AssertClean();
            Assert.That(Property<object>(director, "State").ToString(), Is.EqualTo("Waiting"));
        }

        [UnityTest]
        public IEnumerator CancelDuringEveryPhase_RestoresMonitorSoundAndWholeChairWithoutDrift()
        {
            Set(scare, "computerClip", testClip);
            Set(scare, "noiseSeconds", 0.1f);
            Set(scare, "moveOutSeconds", 0.15f);
            Set(scare, "chairHoldSeconds", 0.1f);
            Set(scare, "returnSeconds", 0.15f);
            foreach (var phase in new[] { "Warning", "MovingOut", "Holding", "Returning" })
            {
                StartScare();
                yield return WaitSafe(() => Phase == phase);
                // 이동 구간은 실제로 의자가 움직인 후 취소하여 위치가 덜 복원되는 회귀를 잡습니다.
                if (phase == "MovingOut" || phase == "Returning") yield return new WaitForSeconds(0.06f);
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
            Assert.That(condition(), Is.True, "컴퓨터 공포 연출의 상태 전환이 완료되지 않았습니다.");
            AssertSafe();
        }

        private void AssertSafe()
        {
            Assert.That(Property<bool>(scare, "IsDetectionActive"), Is.False);
            Assert.That(Property<bool>(director, "IsDetectionActive"), Is.False);
            Assert.That(Property<bool>(manager, "IsGameOver"), Is.False);
            Assert.That(Property<int>(manager, "CurrentLives"), Is.EqualTo(lives));
            Assert.That(model.gameObject.activeSelf, Is.False);
            Assert.That(Property<bool>(door, "IsClosed"), Is.True);
        }

        private void AssertClean()
        {
            AssertSafe();
            Assert.That(Phase, Is.EqualTo("Idle"));
            Assert.That(source.isPlaying, Is.False);
            Assert.That(source.loop, Is.EqualTo(originalLoop));
            Assert.That(source.clip, Is.SameAs(originalClip));
            CollectionAssert.AreEqual(originalMaterials, monitor.sharedMaterials);
            Assert.That(chair.localPosition, Is.EqualTo(originalChairPosition));
            Assert.That(Quaternion.Angle(chair.localRotation, originalChairRotation), Is.LessThan(0.001f));
            Assert.That(chair.localScale, Is.EqualTo(originalChairScale));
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
