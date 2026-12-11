using System;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace GE.Art.Editor
{
    /// <summary>
    /// 열린 MainGame 씬에 게임오버 원인 화면(GameOverCauseScreen)을 배치하는 Editor 전용 도구(Tools > Art > Place Game Over Cause).
    /// 다시 실행하면 이 도구가 만든 MainGameEvents/GameOverCause와 GameOverOverlay/Game over cause만 지우고 새로 만듭니다. 저장은 하지 않습니다.
    ///
    /// 먼저 Place MainGame Feedback FX(실패 원인·요약 Text), Place Mother Jumpscare, Place Lives Depleted Scene, Place Drowsiness가 배치돼 있어야 합니다.
    /// - GameOverOverlay/Game over cause: 요약 Text를 복제한 원인 Text(실패 원인 아래, 요약 위). JumpscareView는 계속 마지막 자식입니다.
    /// - 실패 원인·요약 Text는 원인 줄이 들어갈 자리만큼 위치만 옮깁니다(Feedback FX 도구와 같은 값).
    /// - 목숨 소진·잠드는 장면의 Advance To Next Day를 꺼서 이 원인 화면을 거쳐 다음 일차로 넘어가게 합니다.
    /// 새 UI는 Text 하나뿐이며 Image는 만들지 않습니다.
    /// </summary>
    public static class GameOverCauseBuilder
    {
        // 발각 구간이 있는 엄마 등장만 등록합니다. 안전 연출(발소리·빈 옷장·빈 창문·의자)은 발각되지 않습니다.
        private static readonly (Type type, string text)[] Causes =
        {
            (typeof(MotherDoorVisitEvent), "방문을 열고 들어온 엄마에게 들켰다"),
            (typeof(MotherDoorRushEvent), "방문을 벌컥 열고 뛰어든 엄마에게 들켰다"),
            (typeof(MotherWindowPeekEvent), "창문으로 얼굴을 들이민 엄마에게 들켰다"),
            (typeof(MotherClosetVisitEvent), "옷장에서 나온 엄마에게 들켰다"),
            (typeof(MotherComputerVisitEvent), "모니터에서 기어 나온 엄마에게 들켰다"),
            (typeof(MotherCeilingVisitEvent), "천장을 기어 온 엄마에게 들켰다"),
        };

        [MenuItem("Tools/Art/Place Game Over Cause")]
        private static void PlaceFromMenu() => Debug.Log(Place());

        public static string Place()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.name != "MainGame") return "MainGame 씬을 활성 씬으로 연 뒤 실행하세요.";
            T Find<T>() where T : Object => Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);

            var manager = Find<MiniGameManager>();
            var director = Find<MainGameEventDirector>();
            GameObject events = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "MainGameEvents");
            var overlay = manager != null ? new SerializedObject(manager).FindProperty("gameOverOverlay").objectReferenceValue as GameObject : null;
            if (manager == null || director == null || events == null || overlay == null)
                return "매니저·Director·MainGameEvents·GameOverOverlay 중 찾지 못한 것이 있어 중단했습니다.";
            var reason = overlay.transform.Find("Game over reason") as RectTransform;
            var summary = overlay.transform.Find("Game over summary") as RectTransform;
            if (reason == null || summary == null) return "실패 원인·요약 Text가 없어 중단했습니다. Place MainGame Feedback FX를 먼저 실행하세요.";

            // 위에서부터 GAME OVER(y 100, 48) · 실패 원인(56, 34) · 원인 설명(14, 28) · 요약(-34, 36) 순서로 둡니다.
            // 가장 중요한 일차·클리어 수(요약)를 가장 크고 진하게, 실패 원인·원인 설명은 그 위에 조금 작게 둡니다.
            reason.anchoredPosition = new Vector2(0f, 56f);
            reason.sizeDelta = new Vector2(1000f, 46f);
            var reasonText = reason.GetComponent<TextMeshProUGUI>();
            reasonText.fontSize = 34;
            EditorUtility.SetDirty(reasonText);
            summary.anchoredPosition = new Vector2(0f, -34f);
            summary.sizeDelta = new Vector2(900f, 48f);
            var summaryText = summary.GetComponent<TextMeshProUGUI>();
            summaryText.fontSize = 36;
            summaryText.color = Color.white;
            EditorUtility.SetDirty(reason);
            EditorUtility.SetDirty(summary);
            EditorUtility.SetDirty(summaryText);

            var oldText = overlay.transform.Find("Game over cause");
            if (oldText != null) Object.DestroyImmediate(oldText.gameObject);
            var causeGo = Object.Instantiate(summary.gameObject, overlay.transform);
            causeGo.name = "Game over cause";
            foreach (var extra in causeGo.GetComponents<MonoBehaviour>().Where(c => !(c is TMP_Text)).ToArray()) Object.DestroyImmediate(extra);
            causeGo.transform.SetSiblingIndex(summary.GetSiblingIndex());
            var cause = causeGo.GetComponent<TextMeshProUGUI>();
            cause.text = "";
            cause.fontSize = 28;
            cause.color = new Color(1f, 1f, 1f, 0.92f);
            cause.raycastTarget = false;
            var causeRect = (RectTransform)causeGo.transform;
            causeRect.anchoredPosition = new Vector2(0f, 14f);
            causeRect.sizeDelta = new Vector2(1100f, 36f);
            var view = overlay.transform.Find("JumpscareView");
            if (view != null) view.SetAsLastSibling();

            var old = events.transform.Find("GameOverCause");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("GameOverCause");
            root.transform.SetParent(events.transform, false);
            var screen = root.AddComponent<GameOverCauseScreen>();
            // 재설치한 원인 화면에서 매니저가 일차별 실패 문구를 받아갈 수 있도록 다시 연결합니다.
            var managerData = new SerializedObject(manager);
            managerData.FindProperty("gameOverCauseScreen").objectReferenceValue = screen;
            managerData.ApplyModifiedPropertiesWithoutUndo();
            var so = new SerializedObject(screen);
            so.FindProperty("miniGameManager").objectReferenceValue = manager;
            so.FindProperty("eventDirector").objectReferenceValue = director;
            so.FindProperty("dayTransition").objectReferenceValue = Find<MainGameDayTransition>();
            so.FindProperty("gameOverOverlay").objectReferenceValue = overlay;
            so.FindProperty("causeLabel").objectReferenceValue = cause;
            so.FindProperty("jumpscare").objectReferenceValue = Find<MotherJumpscare>();
            var lives = Find<MotherLivesDepletedScene>();
            var sleep = Find<FallAsleepScene>();
            so.FindProperty("livesDepletedScene").objectReferenceValue = lives;
            so.FindProperty("fallAsleepScene").objectReferenceValue = sleep;
            var list = so.FindProperty("eventCauses");
            list.ClearArray();
            int registered = 0;
            foreach (var (type, text) in Causes)
            {
                var target = Object.FindFirstObjectByType(type, FindObjectsInactive.Include) as MainGameEventBase;
                if (target == null) continue;
                list.InsertArrayElementAtIndex(registered);
                var element = list.GetArrayElementAtIndex(registered);
                element.FindPropertyRelative("mainEvent").objectReferenceValue = target;
                element.FindPropertyRelative("text").stringValue = text;
                registered++;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            // 두 연출은 끝나는 즉시 재시작하지 않고 원인 화면을 거칩니다.
            foreach (var cutscene in new MonoBehaviour[] { lives, sleep })
            {
                if (cutscene == null) continue;
                var cutsceneSo = new SerializedObject(cutscene);
                cutsceneSo.FindProperty("advanceToNextDay").boolValue = false;
                cutsceneSo.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorSceneManager.MarkSceneDirty(scene);
            return $"게임오버 원인 화면 배치 완료(엄마 등장 문구 {registered}개). 확인 후 씬을 저장하세요.";
        }
    }
}
