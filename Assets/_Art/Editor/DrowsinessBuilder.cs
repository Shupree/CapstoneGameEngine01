using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GE.Art.Editor
{
    /// <summary>
    /// 열린 MainGame 씬에 졸음 게이지(PlayerDrowsiness)와 잠드는 연출(FallAsleepScene)을 배치하는 Editor 전용 도구
    /// (Tools > Art > Place Drowsiness). 다시 실행하면 이 도구가 만든 MainGameEvents/Drowsiness·FallAsleepScene만 지우고 새로 만듭니다. 저장은 하지 않습니다.
    ///
    /// 먼저 Tools > Art > Place Mother Jumpscare(연출 카메라·JumpscareView)가 배치돼 있어야 합니다. 이 도구는 그 오브젝트를 참조만 합니다.
    /// - Drowsiness: 검은 Vignette 전역 Volume(DrowsinessProfile, 평소 가중치 0, 우선순위 30 = 발각 경고 40보다 아래) + PlayerDrowsiness.
    /// - FallAsleepScene: 잠듦 게임오버 연출. 기존 ScreenTransitionAudio가 있으면 스팅어 대기 대상으로 연결합니다.
    /// - Drowsiness/Blur: 졸음 블러·울렁거림 전역 Volume(DrowsinessBlurProfile: Depth of Field Gaussian + Lens Distortion, 우선순위 31).
    ///   Tools > Art > Place Drowsiness Blur로 이 자식만 다시 만들 수 있습니다(기존 Drowsiness·FallAsleepScene 참조 유지).
    /// Place Drowsiness를 다시 실행하면 FallAsleepScene이 새로 생기므로 Place Game Over Cause도 다시 실행해 원인 화면 연결을 복구합니다.
    /// 새 UI·Image·AudioSource는 만들지 않습니다.
    /// </summary>
    public static class DrowsinessBuilder
    {
        private const string ProfilePath = "Assets/_Art/Settings/DrowsinessProfile.asset";
        private const string BlurProfilePath = "Assets/_Art/Settings/DrowsinessBlurProfile.asset";
        private const string HeartMaterialPath = "Assets/_Art/Materials/UI/M_DrowsyBlurUI.mat";

        [MenuItem("Tools/Art/Place Drowsiness Blur")]
        private static void PlaceBlurFromMenu() => Debug.Log(PlaceBlur());

        /// <summary>기존 PlayerDrowsiness 아래에 블러·울렁거림 Volume을 (다시) 만들고 게임기 화면과 연결합니다. 저장하지 않습니다.</summary>
        public static string PlaceBlur()
        {
            Scene scene = SceneManager.GetActiveScene();
            var drowsiness = Object.FindFirstObjectByType<PlayerDrowsiness>(FindObjectsInactive.Include);
            var console = Object.FindFirstObjectByType<HandheldConsoleView>(FindObjectsInactive.Include);
            var screen = Object.FindFirstObjectByType<GE.Rendering.RetroScreenMiniGameApplier>(FindObjectsInactive.Include);
            if (scene.name != "MainGame" || drowsiness == null) return "MainGame을 열고 Place Drowsiness를 먼저 실행하세요.";

            // 값(블러·왜곡)은 PlayerDrowsiness가 실행 중 사본에 매 프레임 씁니다. 여기서는 덮어쓸 항목만 켜 둡니다.
            var profile = LoadOrCreateProfile(BlurProfilePath);
            // 방 블러는 레트로 패스의 가장자리 블러(Retro Screen blur)로 합니다. 예전 Depth of Field 항목은 지웁니다.
            if (profile.TryGet(out DepthOfField oldDof)) { profile.Remove<DepthOfField>(); Object.DestroyImmediate(oldDof, true); }
            // 블러 항목만 덮어씁니다. 틴트·곡률 등 다른 레트로 값까지 덮으면 이 Volume이 켜질 때 방 틴트가 풀립니다.
            var retro = GetOrAdd<GE.Rendering.RetroScreenVolume>(profile);
            foreach (var parameter in retro.parameters) parameter.overrideState = false;
            retro.blur.Override(0f);
            var lens = GetOrAdd<LensDistortion>(profile);
            foreach (var parameter in lens.parameters) parameter.overrideState = false;
            lens.intensity.Override(0f);
            lens.xMultiplier.Override(1f);
            lens.yMultiplier.Override(1f);
            EditorUtility.SetDirty(profile);

            var blurGo = Recreate(drowsiness.transform, "Blur");
            var volume = blurGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 31f;
            volume.weight = 0f;
            volume.sharedProfile = profile;
            var so = new SerializedObject(drowsiness);
            so.FindProperty("blurVolume").objectReferenceValue = volume;
            so.FindProperty("consoleView").objectReferenceValue = console;
            so.FindProperty("miniGameScreen").objectReferenceValue = screen;
            // 목숨 하트(MainGameArtworkHUD.hearts)는 읽기만 해서 연결합니다. 하트 코드·배치는 바꾸지 않습니다.
            var hud = Object.FindFirstObjectByType<MainGameArtworkHUD>(FindObjectsInactive.Include);
            var heartsProp = so.FindProperty("hearts");
            heartsProp.ClearArray();
            if (hud != null)
            {
                var source = new SerializedObject(hud).FindProperty("hearts");
                for (int i = 0; source != null && i < source.arraySize; i++)
                {
                    heartsProp.InsertArrayElementAtIndex(i);
                    heartsProp.GetArrayElementAtIndex(i).objectReferenceValue = source.GetArrayElementAtIndex(i).objectReferenceValue;
                }
            }
            so.FindProperty("heartMaterial").objectReferenceValue = LoadOrCreateHeartMaterial();
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            return "졸음 블러·울렁거림 배치 완료" + (screen == null ? "(미니게임 레트로 적용기가 없어 미니게임 화면 블러는 연결 안 됨)" : "") + ". 확인 후 씬을 저장하세요.";
        }

        [MenuItem("Tools/Art/Place Drowsiness")]
        private static void PlaceFromMenu() => Debug.Log(Place());

        public static string Place()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != "MainGame") return "MainGame 씬을 활성 씬으로 연 뒤 실행하세요.";

            var manager = Object.FindFirstObjectByType<MiniGameManager>(FindObjectsInactive.Include);
            var director = Object.FindFirstObjectByType<MainGameEventDirector>(FindObjectsInactive.Include);
            var jumpscare = Object.FindFirstObjectByType<MotherJumpscare>(FindObjectsInactive.Include);
            GameObject events = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "MainGameEvents");
            if (manager == null || director == null || jumpscare == null || events == null)
                return "매니저·Director·MotherJumpscare·MainGameEvents 중 찾지 못한 것이 있어 중단했습니다. 점프스케어 도구를 먼저 실행하세요.";

            var jumpscareSo = new SerializedObject(jumpscare);
            var sourceCamera = jumpscareSo.FindProperty("sourceCamera").objectReferenceValue as Camera;
            var sceneCamera = jumpscareSo.FindProperty("jumpscareCamera").objectReferenceValue as Camera;
            var view = jumpscareSo.FindProperty("view").objectReferenceValue;
            if (sourceCamera == null || sceneCamera == null || view == null)
                return "점프스케어의 카메라·화면 참조가 비어 있어 중단했습니다.";

            // 졸음 비네트: 검은 가장자리와 약간 빠진 채도. 세기는 PlayerDrowsiness가 Volume 가중치로만 조절합니다.
            var profile = LoadOrCreateProfile(ProfilePath);
            // 필요한 항목만 덮어씁니다(중심·대비·색 필터 등까지 덮으면 졸릴수록 방 색 보정이 기본값으로 풀립니다).
            var vignette = GetOrAdd<Vignette>(profile);
            foreach (var parameter in vignette.parameters) parameter.overrideState = false;
            vignette.color.Override(Color.black);
            vignette.intensity.Override(0.85f);
            vignette.smoothness.Override(0.75f);
            var color = GetOrAdd<ColorAdjustments>(profile);
            foreach (var parameter in color.parameters) parameter.overrideState = false;
            color.saturation.Override(-35f);
            color.postExposure.Override(-0.4f);
            EditorUtility.SetDirty(profile);

            var drowsinessGo = Recreate(events.transform, "Drowsiness");
            var volume = drowsinessGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 30f;
            volume.weight = 0f;
            volume.sharedProfile = profile;
            var drowsiness = drowsinessGo.AddComponent<PlayerDrowsiness>();
            var so = new SerializedObject(drowsiness);
            so.FindProperty("miniGameManager").objectReferenceValue = manager;
            so.FindProperty("eventDirector").objectReferenceValue = director;
            so.FindProperty("volume").objectReferenceValue = volume;
            so.ApplyModifiedPropertiesWithoutUndo();

            var sleep = Recreate(events.transform, "FallAsleepScene").AddComponent<FallAsleepScene>();
            var sleepSo = new SerializedObject(sleep);
            sleepSo.FindProperty("miniGameManager").objectReferenceValue = manager;
            sleepSo.FindProperty("sourceCamera").objectReferenceValue = sourceCamera;
            sleepSo.FindProperty("sceneCamera").objectReferenceValue = sceneCamera;
            sleepSo.FindProperty("view").objectReferenceValue = view;
            sleepSo.ApplyModifiedPropertiesWithoutUndo();

            // 잠드는 장면도 끝나면 바로 다음 일차로 넘어가므로, 연출 중 게임오버 스팅어가 먼저 나지 않게 대기 대상으로 등록합니다.
            string extra = "";
            var transition = Object.FindFirstObjectByType<ScreenTransitionAudio>(FindObjectsInactive.Include);
            if (transition != null)
            {
                var transitionSo = new SerializedObject(transition);
                transitionSo.FindProperty("fallAsleepScene").objectReferenceValue = sleep;
                transitionSo.ApplyModifiedPropertiesWithoutUndo();
                extra = " 화면 전환 소리에 연결함.";
            }

            extra += " " + PlaceBlur();
            EditorSceneManager.MarkSceneDirty(scene);
            return "졸음 게이지·잠드는 연출 배치 완료." + extra + " 확인 후 씬을 저장하세요.";
        }

        private static GameObject Recreate(Transform parent, string name)
        {
            var old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Material LoadOrCreateHeartMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(HeartMaterialPath);
            if (material != null) return material;
            var shader = Shader.Find("UI/GE/DrowsyBlur");
            if (shader == null) return null;
            if (!AssetDatabase.IsValidFolder("Assets/_Art/Materials/UI")) AssetDatabase.CreateFolder("Assets/_Art/Materials", "UI");
            material = new Material(shader) { name = "M_DrowsyBlurUI" };
            AssetDatabase.CreateAsset(material, HeartMaterialPath);
            return material;
        }

        private static VolumeProfile LoadOrCreateProfile(string path)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        // Volume 구성 요소는 프로필 에셋의 하위 에셋으로 저장해야 다시 열어도 유지됩니다.
        private static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T existing)) return existing;
            // 모든 항목을 덮어쓰지 않도록 false로 추가하고, 필요한 항목만 호출한 쪽에서 Override합니다.
            var component = profile.Add<T>(false);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }
    }
}
