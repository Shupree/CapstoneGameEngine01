using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GE.Art.Editor
{
    /// <summary>
    /// 열린 MainGame 씬에 목숨 소진 게임오버 연출(MotherLivesDepletedScene)을 배치하는 Editor 전용 도구
    /// (Tools > Art > Place Lives Depleted Scene). 다시 실행하면 이 도구가 만든 MainGameEvents/LivesDepletedScene만 지우고 새로 만듭니다. 저장은 하지 않습니다.
    ///
    /// 먼저 Tools > Art > Place Mother Jumpscare(연출 카메라·JumpscareView·연출 엄마)와
    /// Tools > Art > Place MainGame Feedback FX(충격 Volume·문틈 불빛)가 배치돼 있어야 합니다. 이 도구는 그 오브젝트를 참조만 합니다.
    /// - DoorwaySpot: 일반 방문 경로의 Doorway와 OutsideDoor 사이 복도 쪽 바닥(좌우는 문틀 중심). 앞(파란 축)이 방 안을 향합니다.
    /// - HallwayGlow: 엄마 뒤 0.35m 복도의 Unlit 사각형(M_DoorGapGlow, 평소 꺼짐). 문이 열리면 켜져 역광 실루엣을 만듭니다.
    /// - RoomLight: 맵 천장등(Light_Ceiling*) 바로 아래의 Point Light(평소 꺼짐, 그림자 없음).
    /// - DoorAudio: 문간의 3D AudioSource(일반 방문 발소리 소스의 3D 설정을 복사), RoomAudio: 2D AudioSource.
    /// 새 UI·Image는 만들지 않습니다.
    /// </summary>
    public static class LivesDepletedSceneBuilder
    {
        [MenuItem("Tools/Art/Place Lives Depleted Scene")]
        private static void PlaceFromMenu() => Debug.Log(Place());

        public static string Place()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != "MainGame") return "MainGame 씬을 활성 씬으로 연 뒤 실행하세요.";

            var manager = Object.FindFirstObjectByType<MiniGameManager>(FindObjectsInactive.Include);
            var jumpscare = Object.FindFirstObjectByType<MotherJumpscare>(FindObjectsInactive.Include);
            var visit = Object.FindFirstObjectByType<MotherDoorVisitEvent>(FindObjectsInactive.Include);
            var hallway = Object.FindFirstObjectByType<HallwayDoorLight>(FindObjectsInactive.Include);
            GameObject events = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "MainGameEvents");
            if (manager == null || jumpscare == null || visit == null || hallway == null || events == null)
                return "매니저·MotherJumpscare·일반 문 방문·문틈 불빛·MainGameEvents 중 찾지 못한 것이 있어 중단했습니다. 점프스케어·피드백 도구를 먼저 실행하세요.";

            var jumpscareSo = new SerializedObject(jumpscare);
            var sourceCamera = jumpscareSo.FindProperty("sourceCamera").objectReferenceValue as Camera;
            var sceneCamera = jumpscareSo.FindProperty("jumpscareCamera").objectReferenceValue as Camera;
            var view = jumpscareSo.FindProperty("view").objectReferenceValue;
            var mother = jumpscareSo.FindProperty("mother").objectReferenceValue;
            var impactVolume = jumpscareSo.FindProperty("impactVolume").objectReferenceValue as Volume;
            var visitSo = new SerializedObject(visit);
            var door = visitSo.FindProperty("door").objectReferenceValue as DoorController;
            var footstepsSource = visitSo.FindProperty("footstepsSource").objectReferenceValue as AudioSource;
            var footstepsClip = visitSo.FindProperty("footstepsClip").objectReferenceValue as AudioClip;
            if (sourceCamera == null || sceneCamera == null || view == null || mother == null || door == null)
                return "점프스케어의 카메라·화면·엄마 모델 또는 방문 참조가 비어 있어 중단했습니다.";

            var old = events.transform.Find("LivesDepletedScene");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("LivesDepletedScene");
            root.transform.SetParent(events.transform, false);

            // 엄마는 일반 방문 경로의 문간(Doorway)과 복도(OutsideDoor) 사이 복도 쪽(75%)에 세웁니다. 방 안쪽으로 여는 문짝과 겹치지 않습니다.
            // 경로가 없으면 문짝 경계의 복도 쪽 면 바깥 0.35m를 씁니다. 방 안쪽은 카메라가 있는 쪽입니다.
            Vector3 camera = sourceCamera.transform.position;
            var outside = visitSo.FindProperty("outsidePoint").objectReferenceValue as Transform;
            var entry = visitSo.FindProperty("entryPath");
            var doorway = entry.arraySize > 0 ? entry.GetArrayElementAtIndex(0).objectReferenceValue as Transform : null;
            var renderers = door.GetComponentsInChildren<Renderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            Vector3 spotPosition, inward;
            if (outside != null && doorway != null)
            {
                spotPosition = Vector3.Lerp(doorway.position, outside.position, 0.75f);
                inward = Vector3.ProjectOnPlane(doorway.position - outside.position, Vector3.up).normalized;
            }
            else
            {
                bool thinZ = bounds.size.z < bounds.size.x;
                float inside = thinZ ? Mathf.Sign(camera.z - bounds.center.z) : Mathf.Sign(camera.x - bounds.center.x);
                inward = thinZ ? new Vector3(0f, 0f, inside) : new Vector3(inside, 0f, 0f);
                Vector3 hallwayFace = bounds.center - inward * (thinZ ? bounds.extents.z : bounds.extents.x);
                spotPosition = new Vector3(hallwayFace.x, bounds.min.y, hallwayFace.z) - inward * 0.35f;
            }
            // 문 방문 경로는 문짝을 피해 한쪽으로 치우쳐 있으므로, 좌우 위치만 문짝 경계의 가운데(문틀 중심)로 맞춥니다.
            spotPosition += Lateral(bounds.center - spotPosition, inward);
            if (Physics.Raycast(spotPosition + Vector3.up * 1f, Vector3.down, out var floorHit, 3f)) spotPosition.y = floorHit.point.y;
            var spot = new GameObject("DoorwaySpot").transform;
            spot.SetParent(root.transform, false);
            spot.SetPositionAndRotation(spotPosition, Quaternion.LookRotation(inward, Vector3.up));

            // 천장 불: 맵의 천장등(Light_Ceiling*) 바로 아래 0.25m. 없으면 카메라 위 천장 아래에 둡니다. 그림자는 쓰지 않습니다.
            var lamp = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(r => r.name.StartsWith("Light_Ceiling") && r.gameObject.scene == scene);
            Vector3 lightPosition;
            if (lamp != null) lightPosition = lamp.bounds.center + Vector3.down * (lamp.bounds.extents.y + 0.25f);
            else
            {
                float ceilingY = Physics.Raycast(camera, Vector3.up, out var ceilingHit, 10f) ? ceilingHit.point.y : camera.y + 1.6f;
                lightPosition = new Vector3(camera.x, ceilingY - 0.25f, camera.z);
            }
            // 복도 배경판: 엄마 뒤 0.35m에 방 쪽을 향한 Unlit 사각형. 문틀 밖은 벽에 가려 문간만 밝게 보입니다.
            // 더 멀리 두면 복도 벽에 가려 문간 일부가 검게 남습니다.
            var glow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glow.name = "HallwayGlow";
            Object.DestroyImmediate(glow.GetComponent<Collider>());
            glow.transform.SetParent(root.transform, false);
            glow.transform.SetPositionAndRotation(spotPosition - inward * 0.35f + Vector3.up * 1.4f, Quaternion.LookRotation(-inward, Vector3.up));
            glow.transform.localScale = new Vector3(2.4f, 2.8f, 1f);
            var glowRenderer = glow.GetComponent<MeshRenderer>();
            glowRenderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Art/Materials/Room/M_DoorGapGlow.mat");
            glowRenderer.shadowCastingMode = ShadowCastingMode.Off;
            glowRenderer.receiveShadows = false;
            glowRenderer.enabled = false;

            var lightGo = new GameObject("RoomLight", typeof(Light));
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.position = lightPosition;
            var light = lightGo.GetComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.95f, 0.85f);
            light.range = 9f;
            light.intensity = 4f;
            light.shadows = LightShadows.None;
            light.enabled = false;

            var doorAudioGo = new GameObject("DoorAudio", typeof(AudioSource));
            doorAudioGo.transform.SetParent(root.transform, false);
            doorAudioGo.transform.position = spotPosition + Vector3.up * 1.2f;
            var doorAudio = doorAudioGo.GetComponent<AudioSource>();
            doorAudio.playOnAwake = false;
            doorAudio.ignoreListenerPause = true;
            if (footstepsSource != null)
            {
                doorAudio.spatialBlend = footstepsSource.spatialBlend;
                doorAudio.rolloffMode = footstepsSource.rolloffMode;
                doorAudio.minDistance = footstepsSource.minDistance;
                doorAudio.maxDistance = footstepsSource.maxDistance;
                doorAudio.outputAudioMixerGroup = footstepsSource.outputAudioMixerGroup;
            }
            var roomAudio = root.AddComponent<AudioSource>();
            roomAudio.playOnAwake = false;
            roomAudio.ignoreListenerPause = true;
            roomAudio.spatialBlend = 0f;
            if (footstepsSource != null) roomAudio.outputAudioMixerGroup = footstepsSource.outputAudioMixerGroup;
            // 복사한 메인 이벤트 그룹을 게임오버 문맥의 전용 출력으로 바꿉니다. 재생 설정은 그대로 둡니다.
            GameAudioSetup.ConfigureSource(doorAudio, SoundBus.GameOver);
            GameAudioSetup.ConfigureSource(roomAudio, SoundBus.GameOver);

            var cutscene = root.AddComponent<MotherLivesDepletedScene>();
            var so = new SerializedObject(cutscene);
            so.FindProperty("miniGameManager").objectReferenceValue = manager;
            so.FindProperty("sourceCamera").objectReferenceValue = sourceCamera;
            so.FindProperty("sceneCamera").objectReferenceValue = sceneCamera;
            so.FindProperty("view").objectReferenceValue = view;
            so.FindProperty("mother").objectReferenceValue = mother;
            so.FindProperty("doorwaySpot").objectReferenceValue = spot;
            so.FindProperty("door").objectReferenceValue = door;
            so.FindProperty("hallwayLight").objectReferenceValue = hallway;
            so.FindProperty("roomLight").objectReferenceValue = light;
            so.FindProperty("hallwayGlow").objectReferenceValue = glowRenderer;
            so.FindProperty("impactVolume").objectReferenceValue = impactVolume;
            so.FindProperty("doorAudio").objectReferenceValue = doorAudio;
            so.FindProperty("roomAudio").objectReferenceValue = roomAudio;
            so.FindProperty("footstepsClip").objectReferenceValue = footstepsClip;
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(scene);
            return $"목숨 소진 연출 배치 완료(문간 {spotPosition}, 천장 불 {lightPosition}). 확인 후 씬을 저장하세요.";
        }

        // 수평면에서 inward와 수직인(문틀 좌우) 성분만 남깁니다.
        private static Vector3 Lateral(Vector3 delta, Vector3 inward)
        {
            delta.y = 0f;
            return delta - Vector3.Dot(delta, inward) * inward;
        }
    }
}
