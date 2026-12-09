using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GE.Art.Editor
{
    /// <summary>
    /// 열린 MainGame 씬에 엄마 발각 점프스케어(MotherJumpscare)를 배치하는 Editor 전용 도구
    /// (Tools > Art > Place Mother Jumpscare).
    ///
    /// - MainGameEvents/MotherJumpscare: 컴포넌트, 2D AudioSource, 전용 카메라(JumpscareCamera, 평소 꺼짐),
    ///   얼굴 조명(JumpscareFaceLight, 평소 꺼짐), 전용 엄마 모델(JumpscareMother, 평소 비활성).
    ///   카메라는 Main Camera의 URP 카메라 설정과 레트로 화면 설정을 복사해 같은 화면 느낌을 냅니다.
    /// - GameOverOverlay의 마지막 자식 JumpscareView(RawImage, 클릭 안 받음, 평소 비활성): 연출 화면이 Retry 위를 덮습니다.
    ///   매니저 코드와 게임오버 오버레이의 기존 자식·참조는 바꾸지 않습니다.
    /// 다시 실행하면 이 도구가 만든 두 오브젝트만 지우고 새로 만듭니다. 저장은 하지 않으므로 결과를 확인한 뒤 씬을 저장합니다.
    /// </summary>
    public static class MotherJumpscareBuilder
    {
        private const string RootName = "MotherJumpscare";
        private const string ViewName = "JumpscareView";
        private const string MotherPrefabPath = "Assets/_Art/Prefabs/MotherRealistic.prefab";

        [MenuItem("Tools/Art/Place Mother Jumpscare")]
        private static void PlaceFromMenu() => Debug.Log(Place());

        public static string Place()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != "MainGame") return "MainGame 씬을 활성 씬으로 연 뒤 실행하세요.";

            GameObject events = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "MainGameEvents");
            Camera mainCamera = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(c => c.gameObject.scene == scene && c.CompareTag("MainCamera"));
            MiniGameManager manager = Object.FindFirstObjectByType<MiniGameManager>(FindObjectsInactive.Include);
            var overlay = manager != null ? new SerializedObject(manager).FindProperty("gameOverOverlay").objectReferenceValue as GameObject : null;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MotherPrefabPath);
            if (events == null || mainCamera == null || manager == null || overlay == null || prefab == null)
                return "MainGameEvents·Main Camera·MiniGameManager·gameOverOverlay·엄마 프리팹 중 찾지 못한 것이 있어 중단했습니다.";

            Transform old = events.transform.Find(RootName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Transform oldView = overlay.transform.Find(ViewName);
            if (oldView != null) Object.DestroyImmediate(oldView.gameObject);

            var root = new GameObject(RootName);
            root.transform.SetParent(events.transform, false);
            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;
            // 재생성해도 발각 연출의 전용 믹서 분류를 유지합니다.
            GameAudioSetup.ConfigureSource(audio, SoundBus.GameOver);

            // 전용 카메라: 평소 꺼 두고 연출 중에만 RenderTexture로 그립니다. AudioListener는 붙이지 않습니다.
            var cameraGo = new GameObject("JumpscareCamera", typeof(Camera));
            cameraGo.transform.SetParent(root.transform, false);
            var camera = cameraGo.GetComponent<Camera>();
            camera.CopyFrom(mainCamera);
            camera.targetTexture = null;
            camera.enabled = false;
            cameraGo.tag = "Untagged";
            PasteValues(mainCamera.GetComponent<UniversalAdditionalCameraData>(), cameraGo);
            PasteValues(mainCamera.GetComponent<GE.Rendering.RetroScreenCamera>(), cameraGo);

            // 얼굴을 아래에서 비추는 차가운 빛. 카메라의 자식이라 연출 카메라와 함께 움직입니다.
            var lightGo = new GameObject("JumpscareFaceLight", typeof(Light));
            lightGo.transform.SetParent(cameraGo.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, -0.22f, 0.08f);
            var light = lightGo.GetComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.72f, 0.82f, 1f);
            light.intensity = 3f;
            light.range = 1.6f;
            light.shadows = LightShadows.None;
            light.enabled = false;

            // 공용 배우와 별개인 연출 전용 모델. 프리팹 연결을 유지하고 평소에는 비활성으로 둡니다.
            var mother = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            mother.name = "JumpscareMother";
            mother.transform.SetParent(root.transform, false);
            mother.SetActive(false);

            // 연출 화면: Retry 위를 덮도록 게임오버 오버레이의 마지막 자식으로 둡니다. 클릭은 아래 Retry로 그대로 전달됩니다.
            var viewGo = new GameObject(ViewName, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            viewGo.transform.SetParent(overlay.transform, false);
            viewGo.transform.SetAsLastSibling();
            var rect = (RectTransform)viewGo.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var view = viewGo.GetComponent<RawImage>();
            view.raycastTarget = false;
            viewGo.SetActive(false);

            var component = root.AddComponent<MotherJumpscare>();
            var so = new SerializedObject(component);
            so.FindProperty("miniGameManager").objectReferenceValue = manager;
            so.FindProperty("sourceCamera").objectReferenceValue = mainCamera;
            so.FindProperty("jumpscareCamera").objectReferenceValue = camera;
            so.FindProperty("view").objectReferenceValue = view;
            so.FindProperty("mother").objectReferenceValue = mother.GetComponent<Animator>();
            so.FindProperty("faceLight").objectReferenceValue = light;
            so.FindProperty("audioSource").objectReferenceValue = audio;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            return "점프스케어 배치 완료. 확인 후 씬을 저장하세요.";
        }

        // 컴포넌트 값을 대상 오브젝트의 같은 컴포넌트에 붙여 넣습니다. 없으면 새로 붙입니다.
        private static void PasteValues(Component source, GameObject target)
        {
            if (source == null) return;
            Component existing = target.GetComponent(source.GetType());
            UnityEditorInternal.ComponentUtility.CopyComponent(source);
            if (existing != null) UnityEditorInternal.ComponentUtility.PasteComponentValues(existing);
            else UnityEditorInternal.ComponentUtility.PasteComponentAsNew(target);
        }
    }
}
