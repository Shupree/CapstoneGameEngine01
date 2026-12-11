using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace GE.Art.Editor
{
    /// <summary>
    /// 열린 MainGame 씬에 발각·게임오버·일차 전환의 시각 피드백을 배치하는 Editor 전용 도구
    /// (Tools > Art > Place MainGame Feedback FX). 다시 실행하면 이 도구가 만든 오브젝트만 지우고 새로 만듭니다. 저장은 하지 않습니다.
    ///
    /// - MotherJumpscare/JumpscareImpactVolume: 충돌 순간 색수차·왜곡(전역 Volume, 평소 가중치 0) → MotherJumpscare.impactVolume.
    /// - MainGameEvents/DetectionWarningVignette: 숨김 중 발각 구간의 붉은 가장자리(전역 Volume, 평소 가중치 0).
    /// - MainGameEvents/HallwayDoorLight: 발소리·문 열림 동안 방문 아래 틈의 띠와 바닥 불빛.
    /// - GameOverOverlay: 기존 "Game over reason"을 안내 문구용 둥근모(DungGeunMo SDF)·큰 글자로 바꾸고, 그 아래 요약 Text를 추가합니다.
    ///   원인 설명 줄은 Tools > Art > Place Game Over Cause가 둘 사이에 넣으므로, 이 도구를 다시 실행하면 그 도구도 다시 실행합니다.
    /// - DayTransitionCanvas/ClockText: 일차 문구 아래 시계 Text.
    /// 새 UI는 Text만 추가하고 Image는 만들지 않습니다.
    /// </summary>
    public static class MainGameFeedbackBuilder
    {
        private const string ImpactProfilePath = "Assets/_Art/Settings/JumpscareImpactProfile.asset";
        private const string WarningProfilePath = "Assets/_Art/Settings/DetectionWarningProfile.asset";
        private const string GapMaterialPath = "Assets/_Art/Materials/Room/M_DoorGapGlow.mat";
        // 검은 화면의 실패 원인·시계는 안내 문구라 둥근모를 씁니다(없는 기호는 대체 폰트인 갈무리가 그림).
        private const string KoreanFontPath = DungGeunMoFontApplier.FontPath;

        [MenuItem("Tools/Art/Place MainGame Feedback FX")]
        private static void PlaceFromMenu() => Debug.Log(Place());

        public static string Place()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != "MainGame") return "MainGame 씬을 활성 씬으로 연 뒤 실행하세요.";

            var manager = Object.FindFirstObjectByType<MiniGameManager>(FindObjectsInactive.Include);
            var director = Object.FindFirstObjectByType<MainGameEventDirector>(FindObjectsInactive.Include);
            var jumpscare = Object.FindFirstObjectByType<MotherJumpscare>(FindObjectsInactive.Include);
            GameObject events = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "MainGameEvents");
            var overlay = manager != null ? new SerializedObject(manager).FindProperty("gameOverOverlay").objectReferenceValue as GameObject : null;
            var dayCanvas = Object.FindObjectsByType<MainGameDayTransition>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(KoreanFontPath);
            if (manager == null || director == null || jumpscare == null || events == null || overlay == null || dayCanvas == null || font == null)
                return "매니저·Director·MotherJumpscare·MainGameEvents·게임오버 오버레이·일차 화면·Galmuri 글꼴 중 찾지 못한 것이 있어 중단했습니다.";

            string log = "";
            log += PlaceImpactVolume(jumpscare);
            log += PlaceWarningVignette(events, manager, director);
            log += PlaceHallwayLight(events);
            log += PlaceGameOverTexts(overlay, manager, font);
            log += PlaceClock(dayCanvas, font);
            EditorSceneManager.MarkSceneDirty(scene);
            return log + "배치 완료. 확인 후 씬을 저장하세요.";
        }

        private static string PlaceImpactVolume(MotherJumpscare jumpscare)
        {
            var profile = LoadOrCreateProfile(ImpactProfilePath);
            var aberration = GetOrAdd<ChromaticAberration>(profile);
            aberration.intensity.Override(1f);
            var distortion = GetOrAdd<LensDistortion>(profile);
            distortion.intensity.Override(-0.35f);
            distortion.scale.Override(1.05f);
            EditorUtility.SetDirty(profile);

            var volume = RecreateChild(jumpscare.transform, "JumpscareImpactVolume").AddComponent<Volume>();
            ConfigureVolume(volume, profile, 50f);
            var so = new SerializedObject(jumpscare);
            so.FindProperty("impactVolume").objectReferenceValue = volume;
            so.ApplyModifiedPropertiesWithoutUndo();
            return "충돌 Volume; ";
        }

        private static string PlaceWarningVignette(GameObject events, MiniGameManager manager, MainGameEventDirector director)
        {
            var profile = LoadOrCreateProfile(WarningProfilePath);
            var vignette = GetOrAdd<Vignette>(profile);
            vignette.color.Override(new Color(0.6f, 0f, 0f));
            vignette.intensity.Override(0.5f);
            vignette.smoothness.Override(0.85f);
            EditorUtility.SetDirty(profile);

            var go = RecreateChild(events.transform, "DetectionWarningVignette");
            var volume = go.AddComponent<Volume>();
            ConfigureVolume(volume, profile, 40f);
            var warning = go.AddComponent<DetectionWarningVignette>();
            var so = new SerializedObject(warning);
            so.FindProperty("miniGameManager").objectReferenceValue = manager;
            so.FindProperty("eventDirector").objectReferenceValue = director;
            so.FindProperty("volume").objectReferenceValue = volume;
            so.ApplyModifiedPropertiesWithoutUndo();
            return "발각 경고 Volume; ";
        }

        private static string PlaceHallwayLight(GameObject events)
        {
            // 발소리는 방문·돌진·발소리만·천장 이벤트의 footstepsSource, 문은 일반 방문의 door를 씁니다.
            var sources = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(b => b is MainGameEventBase)
                .Select(b => new SerializedObject(b).FindProperty("footstepsSource")?.objectReferenceValue as AudioSource)
                .Where(a => a != null).Distinct().ToArray();
            var visit = Object.FindFirstObjectByType<MotherDoorVisitEvent>(FindObjectsInactive.Include);
            var door = visit != null ? new SerializedObject(visit).FindProperty("door").objectReferenceValue as DoorController : null;
            if (door == null) return "방문을 찾지 못해 문틈 불빛은 건너뜀; ";

            // 문짝 경계의 방 안쪽 아래 모서리에 띠를 놓습니다. 방 안쪽은 Main Camera가 있는 쪽입니다.
            var renderers = door.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            Vector3 camera = Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            bool thinZ = bounds.size.z < bounds.size.x;
            float inside = thinZ ? Mathf.Sign(camera.z - bounds.center.z) : Mathf.Sign(camera.x - bounds.center.x);
            Vector3 face = bounds.center + (thinZ ? new Vector3(0f, 0f, inside * bounds.extents.z) : new Vector3(inside * bounds.extents.x, 0f, 0f));
            float floorY = Physics.Raycast(new Vector3(face.x, bounds.max.y * 0.5f, face.z) + (thinZ ? Vector3.forward : Vector3.right) * inside * 0.15f,
                Vector3.down, out var hit, 5f) ? hit.point.y : bounds.min.y;
            float width = (thinZ ? bounds.size.x : bounds.size.z) - 0.08f;

            var root = RecreateChild(events.transform, "HallwayDoorLight");
            var strip = GameObject.CreatePrimitive(PrimitiveType.Quad);
            strip.name = "DoorGapStrip";
            Object.DestroyImmediate(strip.GetComponent<Collider>());
            strip.transform.SetParent(root.transform, false);
            Vector3 inward = thinZ ? new Vector3(0f, 0f, inside) : new Vector3(inside, 0f, 0f);
            strip.transform.position = new Vector3(face.x, floorY + 0.003f, face.z) + inward * 0.03f;
            strip.transform.rotation = Quaternion.LookRotation(Vector3.down, thinZ ? Vector3.forward : Vector3.right);
            strip.transform.localScale = new Vector3(width, 0.06f, 1f);
            var stripRenderer = strip.GetComponent<MeshRenderer>();
            stripRenderer.sharedMaterial = LoadOrCreateGapMaterial();
            stripRenderer.shadowCastingMode = ShadowCastingMode.Off;
            stripRenderer.receiveShadows = false;

            var lightGo = new GameObject("DoorSpillLight", typeof(Light));
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.position = new Vector3(face.x, floorY + 0.08f, face.z) + inward * 0.2f;
            var light = lightGo.GetComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.8f, 0.55f);
            light.range = 1.6f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            light.enabled = false;

            var cue = root.AddComponent<HallwayDoorLight>();
            var so = new SerializedObject(cue);
            var array = so.FindProperty("footstepSources");
            array.arraySize = sources.Length;
            for (int i = 0; i < sources.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = sources[i];
            so.FindProperty("door").objectReferenceValue = door;
            so.FindProperty("spillLight").objectReferenceValue = light;
            so.FindProperty("gapStrip").objectReferenceValue = stripRenderer;
            so.ApplyModifiedPropertiesWithoutUndo();
            stripRenderer.enabled = false;
            return $"문틈 불빛(발소리 {sources.Length}개); ";
        }

        private static string PlaceGameOverTexts(GameObject overlay, MiniGameManager manager, TMP_FontAsset font)
        {
            var reason = overlay.transform.Find("Game over reason")?.GetComponent<TextMeshProUGUI>();
            if (reason == null) return "Game over reason Text가 없어 게임오버 문구는 건너뜀; ";
            // 실패 원인 문구는 MainGameArtworkHUD가 채웁니다. 한글 글꼴과 크기·위치만 바꿉니다.
            reason.font = font;
            // 배치·크기는 Place Game Over Cause와 같게 둡니다(가장 중요한 일차·클리어 수 요약을 가장 크게).
            reason.fontSize = 34;
            // 아래 원인 설명 줄(Place Game Over Cause, y 14)이 들어갈 자리를 남깁니다.
            ((RectTransform)reason.transform).anchoredPosition = new Vector2(0f, 56f);
            ((RectTransform)reason.transform).sizeDelta = new Vector2(1000f, 46f);
            EditorUtility.SetDirty(reason);

            var old = overlay.transform.Find("Game over summary");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var summaryGo = Object.Instantiate(reason.gameObject, overlay.transform);
            summaryGo.name = "Game over summary";
            // JumpscareView가 마지막 자식으로 남아 모든 문구를 덮도록 순서를 지킵니다.
            summaryGo.transform.SetSiblingIndex(reason.transform.GetSiblingIndex() + 1);
            var summary = summaryGo.GetComponent<TextMeshProUGUI>();
            summary.text = "";
            summary.fontSize = 36;
            summary.color = Color.white;
            summary.raycastTarget = false;
            var rect = (RectTransform)summaryGo.transform;
            rect.anchoredPosition = new Vector2(0f, -34f);
            rect.sizeDelta = new Vector2(900f, 48f);
            var component = summaryGo.AddComponent<GameOverSummary>();
            var so = new SerializedObject(component);
            so.FindProperty("manager").objectReferenceValue = manager;
            so.FindProperty("label").objectReferenceValue = summary;
            so.ApplyModifiedPropertiesWithoutUndo();
            return "게임오버 원인·요약; ";
        }

        private static string PlaceClock(MainGameDayTransition transition, TMP_FontAsset font)
        {
            var dayText = new SerializedObject(transition).FindProperty("dayText").objectReferenceValue as TextMeshProUGUI;
            if (dayText == null) return "일차 Text가 없어 시계는 건너뜀; ";
            var old = transition.transform.Find("ClockText");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var clockGo = Object.Instantiate(dayText.gameObject, transition.transform);
            clockGo.name = "ClockText";
            var clock = clockGo.GetComponent<TextMeshProUGUI>();
            clock.font = font;
            clock.text = "";
            clock.fontSize = 44;
            clock.color = new Color(1f, 1f, 1f, 0.65f);
            clock.raycastTarget = false;
            var rect = (RectTransform)clockGo.transform;
            // 일차 문구(크기 104) 아래에 겹치지 않게 둡니다.
            rect.anchoredPosition = dayText.rectTransform.anchoredPosition + new Vector2(0f, -125f);
            rect.sizeDelta = new Vector2(600f, 60f);
            var component = clockGo.AddComponent<DayTransitionClock>();
            var so = new SerializedObject(component);
            so.FindProperty("label").objectReferenceValue = clock;
            so.ApplyModifiedPropertiesWithoutUndo();
            return "일차 시계; ";
        }

        private static GameObject RecreateChild(Transform parent, string name)
        {
            var old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void ConfigureVolume(Volume volume, VolumeProfile profile, float priority)
        {
            volume.isGlobal = true;
            volume.priority = priority;
            volume.weight = 0f;
            volume.sharedProfile = profile;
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
            var component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        private static Material LoadOrCreateGapMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(GapMaterialPath);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "M_DoorGapGlow" };
            material.SetColor("_BaseColor", new Color(1f, 0.78f, 0.5f));
            AssetDatabase.CreateAsset(material, GapMaterialPath);
            return material;
        }
    }
}
