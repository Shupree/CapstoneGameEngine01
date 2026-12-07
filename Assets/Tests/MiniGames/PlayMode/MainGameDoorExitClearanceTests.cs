using System;
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace GE.MiniGames.PlayModeTests
{
    // 실제 애니메이션의 스킨 메시가 문 회전 반경 밖에 있는지 검사해, 웨이포인트 참조만 맞고 몸은 겹치는 회귀를 잡습니다.
    [Category("MainGameEventIntegration")]
    public sealed class MainGameDoorExitClearanceTests
    {
        private MonoBehaviour manager, director;
        private AudioClip shortClip;
        private float originalTimeScale;
        private bool originalBackground;
        private object originalDifficulty;
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;

        [SetUp]
        public void RememberSettings()
        {
            originalTimeScale = Time.timeScale;
            originalBackground = Application.runInBackground;
            originalDifficulty = TypeOf("MainGameDifficultySession").GetProperty("Selected").GetValue(null);
            Time.timeScale = 1f;
            Application.runInBackground = true;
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
            yield return null;
            if (shortClip != null) Object.Destroy(shortClip);
            TypeOf("MainGameDifficultySession").GetMethod("Select").Invoke(null, new[] { originalDifficulty });
            Time.timeScale = originalTimeScale;
            Application.runInBackground = originalBackground;
        }

        [UnityTest] public IEnumerator Closet_Normal_WaitsClearOfOpeningDoor() => VerifyExit("MotherClosetVisitEvent", "Normal");
        [UnityTest] public IEnumerator Computer_Normal_WaitsClearOfOpeningDoor() => VerifyExit("MotherComputerVisitEvent", "Normal");
        [UnityTest] public IEnumerator Closet_Hard_WaitsClearOfOpeningDoor() => VerifyExit("MotherClosetVisitEvent", "Hard");
        [UnityTest] public IEnumerator Computer_Hard_WaitsClearOfOpeningDoor() => VerifyExit("MotherComputerVisitEvent", "Hard");

        private IEnumerator VerifyExit(string eventType, string difficulty)
        {
            var selected = Enum.Parse(TypeOf("MainGameDifficulty"), difficulty);
            TypeOf("MainGameDifficultySession").GetMethod("Select").Invoke(null, new[] { selected });
            yield return SceneManager.LoadSceneAsync("MainGame", LoadSceneMode.Single);
            yield return null;
            manager = Find("MiniGameManager");
            director = Find("MainGameEventDirector");
            yield return WaitFor(() => !Property<bool>(manager, "IsTransitioning"));
            // 실제 경로·문·1.5배 모델은 유지하고 입력과 경고 대기만 분리해 퇴장 구간을 재현합니다.
            manager.enabled = false;
            Field<MiniGameController>(manager, "currentMiniGameController").KeyboardInputEnabled = false;
            Set(manager, "isMiniGameHidden", true);
            Call(director, "StopEvents");
            var visit = Find(eventType);
            var mother = Field<MonoBehaviour>(visit, "mother");
            var door = Field<MonoBehaviour>(visit, "exitDoor");
            var model = Field<Transform>(mother, "actorRoot");
            Set(mother, "moveSpeed", 6f);
            Set(visit, "watchSeconds", 0.05f);
            if (eventType == "MotherClosetVisitEvent")
            {
                shortClip = AudioClip.Create("Exit clearance warning", 2205, 1, 44100, false);
                Set(visit, "closetClip", shortClip);
                Set(visit, "quietSoundInterval", 0.05f);
                Set(visit, "revealDelay", 0.05f);
            }
            else
            {
                Set(visit, "noiseSeconds", 0.05f);
                Set(visit, "crawlSeconds", 0.1f);
                Set(visit, "standSeconds", 0.1f);
            }
            Assert.That((bool)Call(director, "TryRunEventForDevelopment", visit), Is.True);
            yield return WaitFor(() => Property<object>(visit, "Phase").ToString() == "OpeningExit");
            var approach = Field<Transform[]>(visit, "approachExitPath");
            var wait = approach[approach.Length - 1];
            var exit = Field<Transform[]>(visit, "exitPath");
            Assert.That(wait.name, Is.EqualTo("ExitDoorWait"));
            Assert.That(exit[0].name, Is.EqualTo("InsideDoor"));
            Assert.That(Vector3.Distance(wait.position, exit[0].position), Is.GreaterThanOrEqualTo(0.79f));
            Assert.That(Property<object>(director, "AppliedDifficulty").ToString(), Is.EqualTo(difficulty));
            var hinge = Field<Transform>(door, "hinge");
            if (hinge == null) hinge = door.transform;
            float minimumMargin = float.PositiveInfinity;
            bool sawMovingDoor = false, captured = false;
            var baked = new Mesh();
            try
            {
                // 매 프레임 실제 스킨 정점을 굽습니다. 문 전체 회전 반경보다 바깥이면 어느 개방 각도에서도 겹치지 않습니다.
                while (Property<object>(visit, "Phase").ToString() == "OpeningExit")
                {
                    Assert.That(Vector3.Distance(model.position, wait.position), Is.LessThan(0.001f));
                    Assert.That(Property<bool>(mother, "IsMoving"), Is.False);
                    float radius = DoorRadius(hinge);
                    float nearest = NearestBodyRadius(model, hinge.position, baked);
                    minimumMargin = Mathf.Min(minimumMargin, nearest - radius);
                    Assert.That(nearest - radius, Is.GreaterThan(0.1f), "문 회전 반경에 엄마의 실제 메시가 들어왔습니다.");
                    float openness = Property<float>(door, "Openness");
                    sawMovingDoor |= openness > 0.1f && openness < 0.9f;
                    if (!captured && openness > 0.45f)
                    {
                        CaptureInspection(eventType + "-" + difficulty + ".png", model.position, hinge.position);
                        captured = true;
                    }
                    yield return null;
                }
            }
            finally { Object.Destroy(baked); }
            Assert.That(sawMovingDoor, Is.True, "문 열림 애니메이션이 실제 진행되어야 합니다.");
            Assert.That(Property<object>(visit, "Phase").ToString(), Is.EqualTo("Exiting"));
            while (Property<object>(visit, "Phase").ToString() == "Exiting")
            {
                Assert.That(Property<bool>(door, "IsOpen"), Is.True);
                yield return null;
            }
            yield return WaitFor(() => !Property<bool>(visit, "IsRunning"));
            Assert.That(model.gameObject.activeSelf, Is.False);
            Assert.That(Property<bool>(door, "IsClosed"), Is.True);
            Assert.That(Property<bool>(manager, "IsGameOver"), Is.False);
            Debug.Log($"[Exit clearance] {eventType}/{difficulty}: minimum sweep margin {minimumMargin:F3}m");
        }

        private static float DoorRadius(Transform hinge)
        {
            float radius = 0f;
            foreach (var filter in hinge.GetComponentsInChildren<MeshFilter>(true))
            {
                // 원본 모델의 Read/Write 설정을 바꾸지 않고 메시 경계 상자의 보수적인 회전 반경을 사용합니다.
                var bounds = filter.sharedMesh.bounds;
                for (int x = -1; x <= 1; x += 2)
                    for (int y = -1; y <= 1; y += 2)
                        for (int z = -1; z <= 1; z += 2)
                        {
                            var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3(x, y, z));
                            radius = Mathf.Max(radius, HorizontalDistance(filter.transform.TransformPoint(corner), hinge.position));
                        }
            }
            Assert.That(radius, Is.GreaterThan(1f));
            return radius;
        }

        private static float NearestBodyRadius(Transform model, Vector3 hinge, Mesh baked)
        {
            float nearest = float.PositiveInfinity;
            foreach (var renderer in model.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                renderer.BakeMesh(baked);
                foreach (var vertex in baked.vertices)
                    nearest = Mathf.Min(nearest, HorizontalDistance(renderer.transform.TransformPoint(vertex), hinge));
            }
            Assert.That(float.IsInfinity(nearest), Is.False);
            return nearest;
        }

        // 검사용 카메라는 렌더링 직후 폐기합니다. 저장되는 씬·UI와 실제 플레이 카메라의 시선은 변경하지 않습니다.
        private static void CaptureInspection(string name, Vector3 mother, Vector3 hinge)
        {
            var go = new GameObject("Exit door inspection camera");
            var camera = go.AddComponent<Camera>();
            camera.enabled = false;
            camera.transform.position = new Vector3(0.1f, 2.8f, 0.2f);
            camera.transform.LookAt((mother + hinge) * 0.5f + Vector3.up);
            camera.fieldOfView = 55f;
            var target = new RenderTexture(960, 720, 24);
            var previous = RenderTexture.active;
            var texture = new Texture2D(960, 720, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, 960, 720), 0, 0);
                texture.Apply();
                string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/ExitDoor-20261207"));
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, name), texture.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                camera.targetTexture = null;
                target.Release();
                Object.Destroy(target);
                Object.Destroy(texture);
                Object.Destroy(go);
            }
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        private static Type TypeOf(string name) => Type.GetType(name + ", Assembly-CSharp", true);
        private static MonoBehaviour Find(string name) => Object.FindFirstObjectByType(TypeOf(name)) as MonoBehaviour;
        private static T Field<T>(object target, string name) => (T)target.GetType().GetField(name, PrivateInstance).GetValue(target);
        private static T Property<T>(object target, string name) => (T)target.GetType().GetProperty(name).GetValue(target);
        private static object Call(object target, string name, params object[] args) => target.GetType().GetMethod(name).Invoke(target, args);
        private static void Set(object target, string name, object value) => target.GetType().GetField(name, PrivateInstance).SetValue(target, value);
        private static IEnumerator WaitFor(Func<bool> condition)
        {
            float deadline = Time.realtimeSinceStartup + 25f;
            while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(condition(), Is.True, "퇴장 이벤트 대기 시간이 초과되었습니다.");
        }
    }
}
